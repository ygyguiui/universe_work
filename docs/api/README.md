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

## 8. 已知契约差异（需 A / C 现场拍板）

- **仓库 `docs/PRD-VR装机模拟.md` v2.1** 冻结的 8 步顺序（`stepIndex` 1–8）为：
  1 主板预装 CPU · 2 内存 · 3 M.2 · 4 散热器 · 5 主板入箱 · 6 电源 · 7 显卡 · 8 POST。
- **本次提供的 PRD v1.1（PICO）§4.2** 的顺序为：
  1 主板入箱 · 2 CPU · 3 散热器 · 4 内存 · 5 M.2 · 6 显卡 · 7 电源+接线 · 8 POST。
- 知识库 `steps.json / errors.json / faq.json` 与 `fallback_zh.json` 目前按**仓库 v2.1（v2.0 物理顺序）**编写，TC-30 7/7 通过；两份 PRD 的映射关系见仓库 PRD §5.2.2 末列。
- 未确认 A 的 `StepDefinition` 采用哪一套之前，**不擅自重编号**（铁律 7：改编号须三处同步 + TC-30 + A 会签）。现场联调第一件事：打开 A 的状态机确认 `stepIndex` 语义，若按 PRD v1.1，则按映射 `{5→1, 1→2, 4→3, 2→4, 3→5, 7→6, 6→7, 8→8}` 同步重排知识库并重导兜底话术。
