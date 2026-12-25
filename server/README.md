# BuildIt VR 本地 AI 助教 · 后端交付包（角色 C）

VR 装机模拟器的「AI 助教」服务端。默认 **Mock 模式**，不装 Ollama、不下载模型也能一条命令跑起来；接上本地模型后自动切换成真实推理，超时或掉线再退回 Mock / 兜底话术。

- 技术栈：Python 3.10+ / FastAPI / httpx / pydantic-settings / Ollama（可选）
- 端口：`127.0.0.1:8000`
- 提示词版本：`v1.2`（与 PRD、评测报告一致）
- 知识库规模：8 个装机步骤、33 条错误规则、11 条高频 FAQ

---

## 1. 30 秒启动（不需要 Ollama）

```bash
cd server
python -m venv .venv
.venv\Scripts\activate          # Windows；macOS/Linux 用 source .venv/bin/activate
pip install -r requirements.txt
python -m uvicorn app.main:app --host 127.0.0.1 --port 8000
```

或直接双击 `run.bat`（Windows）/ `bash run.sh`。

验证：

```bash
curl http://127.0.0.1:8000/api/v1/health
# {"status":"ok","model":"mock","mockMode":true,"promptVersion":"v1.2",...}
```

接口文档：<http://127.0.0.1:8000/docs>

## Docker 启动（环境配置交付物）

不用在本机装 Python 或依赖，一条命令起服务。前提：已安装并打开 Docker Desktop。

```bash
# 首次拿到仓库：clone 后切到 c/server 分支
git clone https://github.com/ygyguiui/universe_work.git
cd universe_work
git checkout c/server
# 已经在仓库里的组员：git pull origin c/server

cd server
docker compose up --build
```

另开一个终端验证：

```bash
curl http://127.0.0.1:8000/
# {"name":"BuildIt VR Assistant API","version":"1.2.0",...}
```

停止服务：`docker compose down`。改了代码后重新构建：`docker compose up --build`。

要点：
- `Dockerfile` / `.dockerignore` / `docker-compose.yml` 这三个文件就是环境配置的交付物，已在 commit `723ade9` 推送到 `c/server` 分支，pull 下来就能用。
- 容器只跑后端（FastAPI，8000 端口）；4.9GB 的 Ollama 模型**不进镜像**，容器通过 `host.docker.internal:11434` 访问宿主机上的模型服务。模型服务由负责模型的同学提供，没起也能启动，会自动走兜底话术，不会崩。
- 想明确用 Mock 模式（不连模型）：把 `.env.example` 复制为 `.env`，保持 `MOCK_MODE=true`，再启动。
- Windows 上若构建报 `docker-credential-desktop` 找不到，把 Docker 安装目录（如 `E:\tools\docker\resources\bin`）加进用户 PATH；拉基础镜像报 `Bad Gateway` 时，在 Docker Desktop 设置里配国内镜像加速器。
- Linux 宿主机需要 `docker-compose.yml` 里的 `extra_hosts: host.docker.internal:host-gateway`；Docker Desktop 已内置，无需改。

## 2. 接入真实本地模型（可选）

```bash
ollama pull qwen2.5:7b-instruct
ollama serve
```

复制 `.env.example` 为 `.env`，把 `MOCK_MODE` 改成 `false`：

```ini
MOCK_MODE=false
OLLAMA_MODEL=qwen2.5:7b-instruct
OLLAMA_TIMEOUT_ASK=3.0
```

重启服务后 `/api/v1/health` 应显示 `"mockMode":false`、`"ollamaReachable":true`、`"modelAvailable":true`、`"warmedUp":true`。启动时会自动做一次预热，避免第一句提问等 10 秒。

## 3. API 契约（4 个端点，字段不可随意改名）

| 方法 | 路径 | 用途 |
|---|---|---|
| POST | `/api/v1/assistant/ask` | 玩家提问，带当前步骤上下文 |
| POST | `/api/v1/assistant/explain` | 规则判定失败后，解释「为什么错」 |
| POST | `/api/v1/session/finish` | 结算，返回评语 + 最多 2 条建议 |
| GET | `/api/v1/health` | 健康检查、模型状态、平均延迟、队列深度 |

所有响应都带 `source`（`ai` / `cache` / `fallback` / `mock`）、`fallback`、`latencyMs`、`model`、`promptVersion`，Unity 侧据此决定要不要显示「离线兜底」标记。

### ask 示例

```bash
curl -X POST http://127.0.0.1:8000/api/v1/assistant/ask \
  -H "Content-Type: application/json" \
  -d '{"sessionId":"s_001","stepIndex":2,"question":"内存插哪两个槽",
       "context":{"installedParts":["case","mb","cpu"],"lastError":null}}'
```

```json
{
  "answer": "优先插 A2/B2，中间隔一个槽，才能跑双通道。",
  "source": "mock",
  "fallback": false,
  "latencyMs": 0,
  "model": "mock",
  "promptVersion": "v1.2"
}
```

校验规则：`stepIndex` 必须在 1–8，`question` 1–500 字，`sessionId` 必填；不合法返回 422 且 `error` 为 `validation_error`。

## 4. 一次提问的完整链路

```
Unity → /ask
  ├─ 缓存命中（TTL 600s，LRU 200 条）      → source=cache，~0ms
  ├─ Mock 模式                              → 规则路由，source=mock
  └─ 真实模式
       ├─ 检索知识库（同步骤 + 标签/字重叠，取 Top2）
       ├─ 组装提示词（步骤目标 + 参考条目 + 60 字约束）
       ├─ 单飞信号量（同一时刻只跑一个生成）
       ├─ Ollama /api/chat（3s 超时，失败重试 1 次）
       ├─ 文本清洗（去 Markdown、截断）
       └─ 任意异常 → 兜底话术，source=fallback
```

Mock 模式内部也不是纯随机模板，而是按意图路由：**选购建议 → 拒答**；**非装机问题 → 拒答**；**故障类提问 → 错误知识库**；**其他 → 同步骤 FAQ → 步骤要点**。

## 5. 目录结构

```
server/
├─ app/
│  ├─ main.py              # 应用入口、异常处理、CORS、生命周期
│  ├─ config.py            # 环境变量与默认值
│  ├─ models.py            # 请求/响应契约
│  ├─ routers/             # assistant / session / health
│  ├─ services/
│  │  ├─ ai.py             # 编排：缓存、单飞、降级、日志
│  │  ├─ ollama.py         # /api/chat 客户端、预热、健康检查
│  │  ├─ knowledge.py      # 规则检索（步骤/标签/字重叠）
│  │  ├─ prompt.py         # 提示词模板与文本清洗
│  │  ├─ fallback.py       # Mock 与兜底话术
│  │  ├─ cache.py          # TTL + LRU
│  │  └─ jsonl_logger.py   # 逐请求 JSONL 日志
│  └─ knowledge/           # steps.json / errors.json / faq.json
├─ tools/                  # warmup.py / eval.py / eval_questions.json
├─ tests/                  # 19 个 pytest 用例
├─ eval_report.md          # 24 题评测报告（含人工评分表）
└─ logs/requests.jsonl     # 运行日志，一行一次请求
```

## 6. 测试与评测

```bash
python -m pytest -q                     # 19 passed
python tools/eval.py --out eval_report.md   # 需先启动服务
```

当前结果：**24/24（Mock 模式）**，覆盖 8 个步骤题、8 个故障题、5 个 FAQ、3 个越界题。

这个数字要如实说明：Mock 是规则引擎，评测关键词也来自同一套知识库，属于「自己考自己」，只能证明路由没写崩、没有答非所问，**不能证明回答质量**。真实质量要看 `eval_report.md` 里的人工评分表（准确性/可用性/简洁性），答辩前至少两人独立打分。

## 7. 配置项

| 变量 | 默认 | 说明 |
|---|---|---|
| `MOCK_MODE` | `true` | `false` 才调用 Ollama |
| `OLLAMA_BASE_URL` | `http://127.0.0.1:11434` | Ollama 地址 |
| `OLLAMA_MODEL` | `qwen2.5:7b-instruct` | 模型名，必须与 `ollama list` 一致 |
| `OLLAMA_TIMEOUT_ASK` | `3.0` | ask/explain 超时（秒） |
| `OLLAMA_TIMEOUT_FINISH` | `8.0` | 结算超时（秒） |
| `CACHE_TTL_SEC` | `600` | 缓存有效期 |
| `CACHE_MAX` | `200` | 缓存条目上限 |
| `PROMPT_VERSION` | `v1.2` | 写进响应和日志，便于 A/B |

## 8. 已知限制（主动交代，别等老师问）

1. 检索是字符级规则，不理解语义；同义改写（「内存条」vs「内存」）靠标签覆盖，未覆盖就会掉到步骤要点。
2. 3 秒超时对 7B 模型偏紧，低配机器上首句或长回答可能走兜底；调大 `OLLAMA_TIMEOUT_ASK` 会牺牲响应速度，这是产品取舍。
3. 缓存 key 含步骤、问题、已装零件、错误类型，但**不含**电压/温度等状态，跨局复用理论上可能答得不合当前画面。
4. 单进程内存缓存与单飞信号量，多实例部署需要换 Redis 和分布式锁。
5. 日志里记录了问题原文，正式上线要做脱敏和留存周期管理。

## 9. 答辩可讲的三件事

1. **为什么不用向量库**：知识条目不到 60 条，向量检索带来的部署重量大于收益；规则检索可解释、可复现、能在答辩现场逐条演示命中过程。
2. **降级不是兜底代码，是产品设计**：网络、模型、显存任何一环挂了，玩家看到的仍然是「可用的提示」，只是标记变了。`source` 字段让测试能区分「AI 答的」和「兜底答的」。
3. **指标怎么定义**：p95 延迟、兜底率、越界拒答率、人工三项评分，都在 `eval_report.md` 里，不是一句「感觉挺快」。
