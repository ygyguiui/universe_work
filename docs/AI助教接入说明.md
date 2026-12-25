# AI 助教接入说明（STARFORGE 客户端 × c/server 后端）

> 状态：已在 `D:/github-work/uw-main-690d74e`（`origin/main` `690d74e`，含螺丝批/Miibot 伙伴/VrRig 第三视角/静态合批的 zip 快照）完成接入并用真实 `qwen3:8b` 后端跑通；
> 主仓库仍在 `c/server`，尚未合并。后端代码未改动。上一版 `08c2be6` 的接入留在 `D:/github-work/uw-main-latest`。

## 一、玩法里能用到什么

| 位置 | 行为 | 对应 PRD |
|---|---|---|
| HUD 顶部中央状态胶囊 | `AI 助教 在线 · qwen3:8b` / `Mock 后端` / `降级 · 模型不可用` / `离线 · 本地提示模式`，每 20 秒探测一次 `/api/v1/health`，打开聊天时立即重探 | FR-38 |
| `T` 键 | 打开「问 AI 助教」面板（模态：暂停计时与第一人称输入、释放鼠标）；`Esc` 或关闭按钮返回。与新版 `C` 键（呼唤 Miibot 伙伴）并存 | FR-30 |
| 聊天面板 | 对话气泡、输入框（Enter 发送 / 发送按钮）、3 个随当前步骤变化的快捷问题；每条回答带来源标注（`AI 生成 · qwen3:8b · 1004 ms` / `缓存命中` / `离线备用文案` / `本地回退 · 后端未连接`） | FR-30..35 |
| 首次犯错 | `ReportBuildError` 记录新错的同时异步调用 `/api/v1/assistant/explain`；聊天关闭时在右下角弹出「AI 助教 // 错因解析」卡片 10 秒，聊天打开时直接进气泡；重复同类错误不再请求（FR-19） | FR-36 |
| POST 失败 | 首次记录时同样调用 Explain（`partId=post_check` 或 `cable_24p/8p`，`stepIndex=8/6`） | FR-11 / FR-36 |
| 结算面板 | 本地模板评语先显示，标签变为「正在请求 AI 评语…」；`/api/v1/session/finish` 返回后替换为 AI 评语 + 最多 3 条建议，标签写明来源 | FR-37 |
| 任何失败 | 网络超时 / 后端未启动 / 非 2xx 一律降级为本地文案，不阻塞、不弹错、不锁输入 | FR-38 |

## 二、改动文件

**新增**
- `client/Assets/Scripts/Net/ApiStepMap.cs` — 唯一知道「STARFORGE 步骤顺序 ↔ 后端知识库步骤编号」差异的地方；错误类型、`partId`、本地诊断文案也在这里。
- `client/Assets/Scripts/Net/AssistantService.cs` — 会话 id、健康探测、Ask / Explain / Finish 的请求构造与回退，全部回调带 generation 校验，F2 重开后旧请求结果直接丢弃。
- `client/Assets/Scripts/UI/GameUI.Assistant.cs` — 状态胶囊、聊天面板（含运行时 `InputField`、气泡自适应宽高、滚轮滚动、自动滚底）、错因卡片、快捷问题。
- `client/Assets/Tests/PlayMode/StarforgeAssistantTests.cs` — 4 条用例（映射、离线聊天回退、离线错因卡片、真实后端联调）。

**修改**
- `Net/ServerConfig.cs` — 超时改为 `Ask 20s / Explain 20s / Finish 50s / Health 3s`（略大于服务端 15s / 15s / 45s，保证服务端自己的降级文案先返回）；会话 id 加秒 `s_yyyyMMdd_HHmmss`；新增可选 `AuthToken`（`PlayerPrefs`，非空时附带 `Authorization: Bearer`）。
- `Net/AIChatClient.cs` — 带 Bearer（如已设置）、401/403 不重试；类注释改为指向 `AssistantService`。
- `Net/ApiContracts.cs` — `HealthResponse` 增 `modelAvailable/mockMode/promptVersion`，`FinishResponse` 增 `latencyMs/model`（只加字段，不改名不删字段）。
- `UI/GameUI.cs`、`GameUI.Steps.cs`、`GameUI.Animations.cs` — 构建助教 UI、更新输入/滚动、步骤变化时刷新聊天头与快捷问题、底部按键提示合并为 `… H 原理    C 小助手    T 问 AI    F2 重开`（新版原有的 `C 呼唤小助手` 保留）。
- `UI/GameUI.Result.cs` — 结算卡加高到 620，评语区可容纳 3 行并自适应字号；新增 `SetResultCommentPending / UpdateResultComment`。
- `Runtime/CyberForgeApp.cs` — `UiMode.Chat`、`T`/`Esc` 开合聊天、`OpenChat/CloseChat/SubmitAssistantQuestion`、`ReportBuildError` 与 POST 失败触发 Explain、`ShowBuildResult` 触发 Finish、F2 重开重置会话与聊天记录。**新版 690d74e 新增的螺丝批持握、`UpdateHoldInteraction`、Miibot、VrRig 逻辑全部保留**；聊天模态期间 `PlayerInputEnabled=false`，因此鼠标/VR 输入与按住交互都会自动停住。
- `Tests/PlayMode/StarforgeFlowTests.cs` — 仅修全流程测试本身：原测试在原始快照上就失败（见 §六），现在按真实玩法先做前置子动作（抬压杆 / 开卡扣）再装入、装入后做完固定子动作（拧螺丝 / 压下 / 锁卡扣）。

## 三、步骤编号映射（D-15）

后端知识库 `steps.json` 仍是旧 PRD 顺序，客户端 `BuildFlow` 是新顺序，两边都不改，统一在 `ApiStepMap.ToBackendStep` 转换：

| BuildFlow 步骤（0 基） | 标题 | 后端 `stepIndex` |
|---|---|---|
| 0 | 主板入箱 | 5 |
| 1 | 安装 CPU | 1 |
| 2 | 安装散热器 | 4 |
| 3 | 安装内存 ×2 | 2 |
| 4 | 安装 M.2 固态 | 3 |
| 5 | 安装显卡 | 7 |
| 6 | 安装电源 + 接线 | 6 |
| 7 | 开机自检 POST | 8 |

错误映射：`WrongOrder→wrong_order`、`WrongBay→wrong_slot`、`WrongOrientation→orientation`、`MissingOnPost→missing_part(post_check, step 8)`、`MissingCable→missing_part(cable_24p/cable_8p, step 6)`；`partId`：`mb/cpu/cooler/ram/ssd/gpu/psu`。

## 四、启动与联调

```bash
# 1) Ollama（模型目录不要用默认 C 盘）
OLLAMA_MODELS=D:/ollama_model D:/ollama_model/ollama.exe serve

# 2) 后端（server/.env 已设 MOCK_MODE=false、OLLAMA_MODEL=qwen3:8b）
cd D:/github-work/universe_work/server
E:/tools/Python/python.exe -m uvicorn app.main:app --host 127.0.0.1 --port 8000

# 3) Unity 打开 STARFORGE 工程并进 Main 场景，Play 后按 T
"/e/unity working/2022.3.62f3c1/Editor/Unity.exe" -projectPath "D:/github-work/uw-main-latest/client" -openfile "Assets/Scenes/Main.unity"
```

- 后端地址自动读 `ServerConfig.BaseUrl`（默认 `http://127.0.0.1:8000`，`PlayerPrefs` 键 `starforge.server.base_url`）。
- 只测界面不耗模型时可 `MOCK_MODE=true` 起后端，胶囊会显示 `在线 · Mock 后端`。
- 当前 `REQUIRE_AUTH` 默认 false，匿名即可问答；若改为强制登录，把登录拿到的 token 写入 `ServerConfig.AuthToken` 即可附带 Bearer。

## 五、测试结果（2026-12-24，新版 690d74e，Unity 2022.3.62f3c1 PlayMode，真实 qwen3:8b 后端在线）

`Logs/all-tests-live.xml`：**7/7 通过**（`Docs/TestResults-PlayMode-AIAssistant.xml` 留档）

| 用例 | 结果 | 说明 |
|---|---|---|
| `ApiStepMap_BridgesStarforgeOrderToBackendOrder` | Passed | 8 步映射 + 错误/零件映射 |
| `Chat_Offline_FallsBackToLocalCopy` | Passed | 指向死端口，聊天打开即弹本地提示，模态期间 `PlayerInputEnabled=false`、光标释放、Esc 恢复 |
| `Explain_Offline_ShowsInsightCardWithoutBlocking` | Passed | 错因卡片弹出、不影响移动、错因进入聊天记录 |
| `LiveBackend_AskExplainFinish_WhenServerReachable` | Passed | 真实后端：Ask `AI 生成 · qwen3:8b · 2595 ms`、Explain `AI 错因解析 · 第 1/8 步 · 813 ms`、Finish 返回评语；后端不在线时自动 `Ignore` |
| `FullJourney_Portal_Shopping_Assembly_And_Boot` | Passed | 修复后的全流程（含真实子动作），过程中产生的 Explain/Finish 也走真实后端入库 |
| `AssemblyRules_RequireMotherboardFirstAndBothPowerCables` | Passed | 原有 |
| `Catalogue_Follows_BrandAndQuantityRules` | Passed | 原有 |

落库核对（`server/data/app.db`，2026-12-24 17:21 跑出）：会话 `s_20261224_172148` → `ask_records step_index=5 question=CPU 三角标记要怎么对准？ source=ai latency_ms=2595`、`explain_records step_index=1 error_type=orientation part_id=cpu source=ai latency_ms=813`、`finish_records score=88 source=ai`；全流程会话 `s_20261224_172155` → `explain_records step_index=6 error_type=missing_part part_id=cable_8p source=ai latency_ms=1338`、`finish_records score=95 source=ai latency_ms=814`。

## 六、必须交代的几件事

1. **全流程测试的补丁**：`StarforgeFlowTests.cs` 沿用 12-23 版（补真实前置/固定子动作）；在 12-23 的 `08c2be6` 原始快照上该测试本来就在 `aligned first-person click should seat Motherboard` 失败（基线 `Logs/flow-journey-baseline.xml`）。新版 690d74e 的 `QaPerformSubAction` 仍直接调用 `PerformSubAction`，不经过「必须手持螺丝刀 + 按住」的新交互，因此全流程用例在 690d74e 上 7/7 全过。
2. **新版 690d74e 已适配**：`manifest.json`/`packages-lock.json` 删除了本机不存在的 4 个本地依赖（`com.coplaydev.unity-mcp`、`com.gamelovers.mcp-unity`、`com.unity.pico.livepreview`、`com.unity.xr.picoxr`），否则本机 Unity 无法解析包；`PICO/XR` 资产会显示缺脚本，但不影响桌面运行。
3. **改动都在 zip 快照里**：`uw-main-690d74e` 不是 git 仓库，改动尚未进 `universe_work` 的 `origin/main` 或 `c/server`。要入库需把本目录 `Assets/Scripts/{Net,UI,Runtime}`、`Assets/Tests/PlayMode` 与 `Packages/*.json` 的差异拷进目标分支。
