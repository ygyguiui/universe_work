# 需求追溯矩阵（C 线：后端 / AI / 集成发布）

> 对应 PRD v1.1 §6.3、§9、§10.4、§11、§13。维护：C；更新 2026-12-18。
> 状态口径：`✅ 已实现并验证`｜`🟡 已实现未实测`｜`⛔ 未实现`｜`⏸ 阻塞（依赖硬件/他人）`

## 1. 功能需求 → 模块 → 测试用例

| FR | 需求 | 优先级 | 实现位置 | 验证用例 | 状态 |
|---|---|---|---|---|---|
| FR-30 | 唤起助教（面板浮在左手侧） | P0 | `Scripts/Assistant/AssistantPanel.cs` + `AssistantPanelBuilder.cs` | TC-CLI-01 | 🟡 代码就绪未 Play |
| FR-31 | 快捷提问（4 个随步骤动态生成） | P0 | `AssistantPanel.cs`（快捷按钮区） | TC-CLI-01 | 🟡 |
| FR-32 | 自由提问（输入框） | P0 | `AssistantPanel.cs`（InputField） | TC-CLI-01/02 | 🟡 |
| FR-33 | 上下文对话（stepIndex / 已装 / 最近错误） | P0 | `app/models.py: AskRequest.context`、`app/services/prompt.py` | TC-API-05、TC-API-07 | ✅ |
| FR-34 | 回答呈现：气泡 + 打字机 + ≤60 字 | P0 | `AssistantPanel.cs`（typewriter）、提示词约束 + `test_acceptance.py::test_ask_answer_is_at_most_60_chars` | TC-API-06、TC-CLI-02 | ✅ 后端 / 🟡 客户端 |
| FR-35 | 思考态（思考中动效，超时提示） | P0 | `AssistantPanel.cs`（`thinkingText`、省略号动画） | TC-CLI-02 | 🟡 |
| FR-36 | 错误解释增强（本地先出，AI 追加） | P0 | `AIChatClient` + `/assistant/explain` + `app/services/prompt.py` | TC-API-08/09/10、TC-OLLAMA-01 | ✅ 后端 / 🟡 客户端 |
| FR-37 | 结算评语（加载态 + 兜底） | P0 | `/session/finish` + `app/services/ai.py:finish` | TC-API-13/14/15、TC-OLLAMA-01 | ✅ |
| FR-38 | 降级与离线（3 s 超时、重试 1 次、离线话术、角标） | P0 | `AIChatClient.cs`、`fallback.py`、`tools/drill_offline.py` | TC-DEG-01/02/03、TC-CLI-03 | ✅ 后端 / 🟡 客户端 |
| FR-39 | 语音提问（P1） | P1 | 未实现（PRD 允许砍） | — | ⛔ 本期不做 |
| FR-40 | 流式输出（P1） | P1 | 未实现（非流式 + 打字机替代） | — | ⛔ 本期不做 |
| FR-41 | 多轮追问（P2） | P2 | 未实现 | — | ⛔ 本期不做 |
| FR-42 | 服务器地址配置（无需重打包） | P0 | `Scripts/Net/ServerConfig.cs`（`baseUrl` 可改） | TC-AND-05 | ✅（代码审查） |

## 2. 设计原则 → 验证

| PRD 原则 | 落实点 | 验证 |
|---|---|---|
| §1.3-1 对错由规则决定，AI 只讲解 | 后端不做任何对错判定，只接收客户端传来的 `errorType/partId` 生成解释 | 全端点无判定逻辑；`app/services/ai.py` 仅调用提示词 |
| §1.3-2 渐进增强，AI 挂了也能玩完 | 每端点失败均返回 200 + 兜底文案 + `fallback:true`；客户端本地话术同源 | TC-DEG-01/02/03、TC-KB-04 |
| §1.3-3 数据不出局域网 | `APP_HOST=127.0.0.1`（config 默认）；Ollama 仅回环 11434；无云端调用 | `app/config.py`、`.env.example` |
| §5.2 为什么要有中间层 | 鉴权/提示词不外泄/缓存限流/换模型不重打包 | 见本仓 `app/` 分层；`docs/api/README.md §4` |

## 3. 交付物 → 证据

| PRD §10.4 交付物 | 产物 | 证据 | 状态 |
|---|---|---|---|
| C-1 Mock Server + 冻结契约 | `MOCK_MODE=true`（默认）；`app/models.py`；`docs/api/README.md` | TC-API-01/04、TC-API-05（source=mock） | ✅ |
| C-2 FastAPI + 4 端点 + Pydantic + OpenAPI | `app/main.py`、`app/routers/*`、`/docs` | TC-API-02/03、37 pytest | ✅ |
| C-3 Ollama 接入（httpx/超时/重试/keep_alive/预热） | `app/services/ollama.py`、`tools/warmup.py` | TC-OLLAMA-01/02/03 | ✅ |
| C-4 提示词 + 知识库 38+ 条 + 检索 + LRU | `app/services/{prompt,knowledge,cache,guard}.py`、`app/knowledge/*.json`（52 条） | TC-KB-01/02/03/04、TC-CACHE-01 | ✅ |
| C-5 `Scripts/Assistant/`（面板/打字机/离线角标等） | `AssistantPanel.cs`、`AssistantDebugUI.cs`、`AssistantPanelBuilder.cs` | TC-CLI-02（代码审查） | 🟡 未 Play |
| C-6 评测：20 题集 + eval.py + 结果表 | `tools/eval_questions.json`（24 题）、`tools/eval.py`、`eval_report.md` | TC-EVAL-01/02（22/24） | ✅ |
| C-7 构建发布：Android 配置 / 签名 / adb reverse | `scripts/build_apk.bat`、`scripts/adb_reverse.bat/.sh`、`client/Assets/Editor/BuildAndroid.cs`、`docs/打包与签名说明.md` | TC-AND-01/04、TC-AND-02 | 🟡 脚本齐备；APK ⏸ 缺 Android 模块 |
| C-8 测试：30+ 用例 + Bug 清单 + 断网演练 | `docs/test/TestCase.md`（42 条）、`docs/test/Issues.md`、`docs/test/断网演练-TC40.md`、`tools/drill_offline.py` | 本文件、TC40_result.json | ✅ |
| C-9 课程材料：视频 / PPT / 实验报告 | `答辩PPT-BuildIt-VR.pptx`、`实验报告-BuildIt-VR.docx`、`docs/演示脚本.md` | 文件本体 | ✅（视频为录屏脚本，需现场录屏） |

## 4. PRD §11 验收标准 → 状态

| 验收项 | 目标 | 现状 | 证据 |
|---|---|---|---|
| `run.bat` 一条命令起服务，`/health` 返回 `ollama:true` | P0 | ✅ 可用（`start-all.bat` 还自动拉 Ollama + 推理自检） | `server/start-all.bat`、2026-12-14 实测 |
| 问答 p95 ≤ 3 s（局域网 + 7B 模型） | P0 | ✅ 实测 0.46–0.90 s 热态（本机 `qwen3:8b`） | 测试报告 §2.1 |
| 20 题评测可用率 ≥ 85%，越界拒答 100% | P0 | ✅ 22/24 = 91.7%；越界拒答通过 | `server/eval_report.md` |
| `/docs` 打开 OpenAPI | P0 | ✅ 200 | TC-API-02 |
| 模型预热后首次回答 ≤ 5 s | P0 | ✅ 预热由 lifespan 异步完成，热态 <1 s | TC-OLLAMA-02 |
| 停后端全流程仍可完成 | P0 | ✅ 后端侧演练通过；⏸ 客户端 Play 未实测 | TC-DEG-01~03、TC-CLI-03 |
| 后端超时不弹错误框，只角标离线 | P0 | ✅ 设计+代码审查+超时演练 | `AIChatClient.cs`、TC-DEG-02 |
| 连点提问不并发 | P0 | ✅ 服务端单飞实测（queueDepth≤3）；客户端 1.5 s 去重静态审查 | TC-CACHE-02、TC-CLI-04 |
| APK 真机 72fps / 20 min / 冷启动 | P0 | ⏸ 缺 Android Build Support 模块与真机 | Issues D-16 |
| 5 名同学首次装机成功率 ≥ 80% | P0 | ⏸ 需真实用户与可玩场景 | 计划 W4 |

## 5. 未覆盖项与理由

- **前端视觉**：`Assistant_UI.prefab` 归 C 但需 B 出视觉稿后在 Unity 内搭建；当前以脚本生成面板替代（`AssistantPanelBuilder`）。
- **语音 / 流式 / 多轮**：PRD 标 P1/P2，按"P0 未全绿不碰 P1/P2"原则本期不做。
- **8 步 `stepIndex` 语义**：两份 PRD 的编号不同（见 `docs/api/README.md §8` 与 Issues D-15），以 A 的 `StepDefinition` 为准，未擅自重排。
