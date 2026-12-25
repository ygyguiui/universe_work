# API 契约与联调说明（v1.2.0 / 提示词 v1.3）

> 对应 PRD v1.1 §13.1（W1 冻结，之后只加字段）、§10.4 C-1~C-4。
> 单一真源：`server/app/models.py`；交互式文档：启动后打开 `http://127.0.0.1:8000/docs`。
> Mock 模式：`server/.env` 设 `MOCK_MODE=true`（不接模型、0 ms 返回 `source=mock`），W1 起即可让客户端联调。

## 1. 通用约定

| 项 | 值 |
|---|---|
| Base URL | `http://127.0.0.1:8000` |
| 路径前缀 | `/api/v1` |
| Content-Type | `application/json; charset=utf-8` |
| 校验失败 | HTTP `422`，`{"ok": false, "error": "validation_error", "detail": [...]}` |
| 服务异常 | HTTP `500`，`{"ok": false, "error": "internal_error", "detail": "..."}` |
| `source` 取值 | `ai`（真模型）/ `cache`（命中缓存）/ `fallback`（兜底话术）/ `mock`（Mock 模式） |
| 降级语义 | 任何 AI 失败都返回 200 + 可用文案 + `fallback: true`，**不让客户端弹错误框** |

## 2. 端点一览

| # | 方法 | 路径 | 用途 | 超时预算 |
|---|---|---|---|---|
| 1 | POST | `/api/v1/assistant/ask` | 自由提问（带 stepIndex / 已装零件 / 最近错误） | 客户端 3 s；服务端 15 s |
| 2 | POST | `/api/v1/assistant/explain` | 错误解释增强 / 步骤原理 | 客户端 3 s；服务端 15 s |
| 3 | POST | `/api/v1/session/finish` | 结算评语（总评 + 1~2 条建议） | 服务端 45 s |
| 4 | GET | `/api/v1/health` | 健康检查 + 模型状态 | 1 s |
| — | GET | `/` | 元信息（版本、docs、health、mockMode） | — |

### 2.1 `POST /api/v1/assistant/ask`

```json
// Request
{
  "sessionId": "s_20261201_1530",
  "stepIndex": 4,
  "question": "内存条插哪两个槽",
  "context": {"installedParts": ["case", "mb", "cpu", "cooler"], "lastError": null}
}
// Response
{
  "answer": "一般插第 2 和第 4 个槽，中间隔一个。两根内存隔开插才能跑双通道。",
  "source": "ai",
  "fallback": false,
  "latencyMs": 1420,
  "model": "qwen3:8b",
  "promptVersion": "v1.3"
}
```

### 2.2 `POST /api/v1/assistant/explain`

```json
// Request
{"sessionId": "s_20261201_1530", "stepIndex": 2, "errorType": "orientation", "partId": "cpu"}
// Response
{
  "explanation": "CPU 装反了。左下角那个小三角要和插槽上的三角对齐，对不上说明方向错了，别硬压。",
  "cause": "方向反",
  "source": "ai",
  "fallback": false,
  "latencyMs": 980,
  "model": "qwen3:8b",
  "promptVersion": "v1.3"
}
```

### 2.3 `POST /api/v1/session/finish`

```json
// Request
{
  "sessionId": "s_20261201_1530",
  "score": 82,
  "durationSec": 486,
  "errors": [{"stepIndex": 2, "errorType": "orientation"}, {"stepIndex": 4, "errorType": "not_fully_inserted"}]
}
// Response
{
  "comment": "整体很稳，8 步都自己装完了。两次卡壳都在「对准」上……",
  "tips": ["插内存时两端同时下压，听到两声咔哒才算到底"],
  "source": "ai",
  "fallback": false,
  "latencyMs": 573,
  "model": "qwen3:8b",
  "promptVersion": "v1.3"
}
```

### 2.4 `GET /api/v1/health`

```json
{
  "status": "ok",
  "model": "qwen3:8b",
  "ollamaReachable": true,
  "modelAvailable": true,
  "warmedUp": true,
  "avgLatencyMs": 1380,
  "queueDepth": 0,
  "mockMode": false,
  "promptVersion": "v1.3"
}
```

> 响应比 PRD §13.1 多 3 个字段（`modelAvailable` / `mockMode` / `promptVersion`），属于契约允许的"只加字段"。

## 3. 字段校验（Pydantic v2）

| 字段 | 约束 | 越界结果 |
|---|---|---|
| `sessionId` | 1–64 字符，必填 | 422 |
| `stepIndex` | `ge=1, le=8` | 422（TC-30 断言 0 与 9 都被拒） |
| `question` | 1–500 字符 | 422 |
| `errorType` / `partId` | 1–64 字符，必填 | 422 |
| `score` | 0–100 | 422 |
| `durationSec` | ≥ 0 | 422 |
| `context` | 可省略，默认 `{installedParts: [], lastError: null}` | — |

## 4. 稳定性设计（答辩要讲）

| 机制 | 实现 | 参数 |
|---|---|---|
| LRU + TTL 缓存 | `app/services/cache.py`，key = `sha1(stepIndex|question|errorType)` | 200 条 / 600 s；命中 `source=cache`、0 ms |
| 单飞 + 串行闸门 | `app/services/ai.py` 信号量，最多 1 个在途 LLM 请求，其余排队 | `/health.queueDepth` 可观测；连点不并发 |
| 超时 | `httpx` 连接 2 s / 读 15 s（ask、explain）· 45 s（finish） | 客户端 3 s 预算由 Unity 控制 |
| 重试 | 仅连接类错误重试 1 次（0.2 s 退避）；超时不重试 | `OllamaClient.chat` |
| 兜底话术 | 知识库同名条目 → `fallback: true` | 客户端离线话术单一数据源 `Resources/Fallback/fallback_zh.json` |
| 危险断言拦截 | `app/services/guard.py` 后置过滤（如"插反不会烧主板"） | 命中即降级为知识库话术并标 `source=fallback` |
| 日志埋点 | `logs/requests.jsonl` | 每请求一行：端点 / 耗时 / source / fallback |
| 预热 | 启动 lifespan 异步 warmup + `tools/warmup.py` | `keep_alive=30m`，`think=false`，`num_predict=256`，`temp=0.3` |

## 5. curl 联调 30 秒

```bash
# 健康检查
curl -s http://127.0.0.1:8000/api/v1/health

# 提问
curl -s -X POST http://127.0.0.1:8000/api/v1/assistant/ask \
  -H "Content-Type: application/json" \
  -d '{"sessionId":"s_demo","stepIndex":4,"question":"内存插哪个槽"}'

# 错误解释
curl -s -X POST http://127.0.0.1:8000/api/v1/assistant/explain \
  -H "Content-Type: application/json" \
  -d '{"sessionId":"s_demo","stepIndex":2,"errorType":"orientation","partId":"cpu"}'

# 结算
curl -s -X POST http://127.0.0.1:8000/api/v1/session/finish \
  -H "Content-Type: application/json" \
  -d '{"sessionId":"s_demo","score":82,"durationSec":486,"errors":[]}'
```

## 6. Mock 模式（W1 起即可联调）

- `MOCK_MODE=true`（`app/config.py` 默认值，也是新 clone 零依赖启动的默认状态）：不访问 Ollama，按步骤返回确定性话术，`source=mock`，`latencyMs≈0`；
- `server/.env` 里当前是本机验证配置 `MOCK_MODE=false`（走真实 `qwen3:8b`）；
- 演示现场模型不可用时：改 `.env` 一行 `MOCK_MODE=true` 重启，30 秒内恢复，无需重打包客户端。

## 7. 客户端接入（Scripts/Net）

- `ServerConfig.baseUrl` 默认 `http://127.0.0.1:8000`，设置页可改（FR-42，不需重打包）；
- `AIChatClient`：UnityWebRequest + 3 s 超时 + 1.5 s 去重 + 失败切 `Resources/Fallback/fallback_zh.json`；
- `AssistantPanel.SetStep(stepIndex)` 由 A 的 8 步状态机驱动（见 `docs/AI助教面板-联调说明.md`）。
- 账号：`AuthClient`（注册/登录/登出）+ `AuthSession`（`PlayerPrefs` 存 token）+ `AuthPanel`（登录面板，菜单 `BuildItVR → 创建账号登录面板` 生成）；登录后 `AIChatClient` 自动在请求头带 `Authorization: Bearer <token>`，401 时提示登录而不重试。详见 `docs/客户端登录说明.md`。

## 8. 已知契约差异（需 A / C 现场拍板）

- **仓库 `docs/PRD-VR装机模拟.md` v2.1** 冻结的 8 步顺序（`stepIndex` 1–8）为：
  1 主板预装 CPU · 2 内存 · 3 M.2 · 4 散热器 · 5 主板入箱 · 6 电源 · 7 显卡 · 8 POST。
- **本次提供的 PRD v1.1（PICO）§4.2** 的顺序为：
  1 主板入箱 · 2 CPU · 3 散热器 · 4 内存 · 5 M.2 · 6 显卡 · 7 电源+接线 · 8 POST。
- 知识库 `steps.json / errors.json / faq.json` 与 `fallback_zh.json` 目前按**仓库 v2.1（v2.0 物理顺序）**编写，TC-30 7/7 通过；两份 PRD 的映射关系见仓库 PRD §5.2.2 末列。
- 未确认 A 的 `StepDefinition` 采用哪一套之前，**不擅自重编号**（铁律 7：改编号须三处同步 + TC-30 + A 会签）。现场联调第一件事：打开 A 的状态机确认 `stepIndex` 语义，若按 PRD v1.1，则按映射 `{5→1, 1→2, 4→3, 2→4, 3→5, 7→6, 6→7, 8→8}` 同步重排知识库并重导兜底话术。

## 9. 账号与数据持久化（2026-12-19 新增，向后兼容）

> 需求：每台设备登录后都有自己的账号，问答 / 解释 / 结算记录全部落库；多台设备共用一套数据。
> 方案：**一台主机跑后端 + SQLite（`server/data/app.db`）**，其他设备走局域网 HTTP；数据文件只在主机上。详见 `docs/账号与数据存储说明.md`。

### 9.1 新增端点

| 方法 | 路径 | 说明 | 鉴权 |
|---|---|---|---|
| POST | `/api/v1/auth/register` | 注册：`username`（3–32 位字母/数字/下划线）、`password`（≥6 位）、`displayName` 可选；返回 `userId/username/displayName/token/expiresAt` | 无 |
| POST | `/api/v1/auth/login` | 登录换令牌；用户名不区分大小写；错误返回 401 `invalid_credentials` | 无 |
| POST | `/api/v1/auth/logout` | 注销当前令牌（幂等） | Bearer |
| GET | `/api/v1/auth/me` | 当前账号 + 统计 `stats{askCount, explainCount, finishCount, bestScore, lastScore, lastActiveAt}` | Bearer |
| GET | `/api/v1/me/records` | 我的记录，参数 `limit`（1–200，默认 50）、`offset`、`type=ask|explain|finish`；按时间倒序 | Bearer |

```bash
# 注册并拿到 token
TOKEN=$(curl -s -X POST http://127.0.0.1:8000/api/v1/auth/register \
  -H "Content-Type: application/json" \
  -d '{"username":"student01","password":"secret123","displayName":"同学A"}' | python -c "import sys,json;print(json.load(sys.stdin)['token'])")

# 带令牌提问（记录会记到该账号名下）
curl -s -X POST http://127.0.0.1:8000/api/v1/assistant/ask \
  -H "Content-Type: application/json" -H "Authorization: Bearer $TOKEN" \
  -d '{"sessionId":"s_demo","stepIndex":1,"question":"铜柱怎么对齐"}'

# 查我的记录与统计
curl -s http://127.0.0.1:8000/api/v1/me/records -H "Authorization: Bearer $TOKEN"
curl -s http://127.0.0.1:8000/api/v1/auth/me -H "Authorization: Bearer $TOKEN"
```

### 9.2 对原 4 个端点的影响（零破坏）

- 请求与响应字段**不变**；`Authorization: Bearer <token>` 是**可选**的：带了就记到该账号名下，不带按匿名记录（`user_id=NULL`，不归属任何人）。
- `REQUIRE_AUTH=true` 时匿名调用 `/ask`、`/explain`、`/finish` 返回 401 `unauthorized`；默认 `false`，保持客户端冻结契约与现有 37 条测试不变。
- 落库失败只写日志、不阻断回答（持久化是增强，不是回答的前置条件）。

### 9.3 数据表（`server/data/app.db`）

`users`（用户名唯一、PBKDF2-HMAC-SHA256 加盐 12 万次哈希）、`auth_tokens`（不透明随机令牌，默认 30 天）、`ask_records`、`explain_records`、`finish_records`（均含 `user_id`、`session_id`、`source`、`fallback`、`latency_ms`、`created_at`）。WAL 模式 + 5 s busy_timeout，多设备并发读、单写不锁死。

### 9.4 多台设备接入（同一局域网）

1. 主机：运行 `server\start-lan.bat`（等价 `uvicorn --host 0.0.0.0 --port 8000`），窗口保持打开；
2. 主机查 IP：`ipconfig` 看 IPv4（如 `192.168.1.20`）；首次可能需放行防火墙：
   `netsh advfirewall firewall add rule name="BuildItVR 8000" dir=in action=allow protocol=TCP localport=8000`
3. 其他设备：浏览器/curl 先验 `http://192.168.1.20:8000/api/v1/health`；Unity 客户端把 `ServerConfig.baseUrl` 改成 `http://192.168.1.20:8000`；
4. 所有设备的账号与记录都写进主机那一个 `app.db`，备份/迁移只拷这一个文件（先停服务再拷，或 `sqlite3 app.db ".backup ..."`）。

## 10. 管理后台（2026-12-19 新增）

> 网页地址：`http://<主机IP>:8000/admin`，用 `.env` 里 `ADMIN_USERNAME` / `ADMIN_PASSWORD` 配置的管理员账号登录。完整说明见 `docs/管理后台说明.md`。

### 10.1 鉴权

- 与普通账号同一套 Bearer 令牌：`POST /api/v1/auth/login` 的响应新增 `isAdmin` 字段（注册、`/auth/me` 同样返回），为 `true` 才能调用 `/api/v1/admin/*`。
- 未带令牌 → 401 `unauthorized`；普通账号 → 403 `forbidden`。
- 启动时自动确保 `ADMIN_USERNAME` 对应的管理员存在；`.env` 未设 `ADMIN_PASSWORD` 时随机生成并写入 `server/data/ADMIN_PASSWORD.txt`。

### 10.2 端点

| 方法 | 路径 | 说明 |
|---|---|---|
| GET | `/admin` | 单文件管理后台页面（自包含、无外部依赖，不在 OpenAPI 中） |
| GET | `/api/v1/admin/overview` | 概览：用户数 / 记录数 / 今日 / 降级率 / 平均耗时 / 近 7 天 / 来源分布 / 最近注册 |
| GET | `/api/v1/admin/users?q=&limit=&offset=` | 用户列表，含问答/解释/结算计数、最高分、最近活跃 |
| PATCH | `/api/v1/admin/users/{userId}` | `{"disabled": true|false}` 停用/启用（停用即吊销全部令牌、登录 403）；`{"displayName": "..."}` 改昵称 |
| POST | `/api/v1/admin/users/{userId}/reset-password` | `{"newPassword": "..."}` 重置密码并吊销旧令牌 |
| DELETE | `/api/v1/admin/users/{userId}` | 删除账号（历史记录保留为匿名） |
| GET | `/api/v1/admin/records?type=&userId=&q=&limit=&offset=` | 全部账号 + 匿名记录，支持类型、用户、关键词筛选 |
| GET | `/api/v1/admin/records/export.csv?type=&userId=&q=` | 导出 CSV（UTF-8 BOM，≤5000 行，防公式注入） |

### 10.3 兼容性

- 原 4 个端点、账号端点字段均未改动；仅新增可选字段 `isAdmin` 与新路由。
- `users` 表新增 `is_admin`、`disabled` 两列；旧数据库首次连接时自动 `ALTER TABLE` 迁移，老账号成为普通用户。
- 管理员不能停用 / 删除自己（400 `cannot_disable_self` / `cannot_delete_self`）。
