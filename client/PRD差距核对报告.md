# PRD 差距核对报告 · VR 装机模拟

> 基准：[PRD-VR装机模拟.md](file:///d:/universe/universe_work/docs/PRD-VR装机模拟.md)（2026-12-01 版）
> 被核对对象：`d:\universe\universe_work\client`（Unity 客户端）+ `d:\universe\universe_work\server`（FastAPI 后端）
> 方法：以代码/配置实测为准，PRD 的「现状」描述只作参考。本轮只读，未改任何工程文件。

---

## 0. 前置结论：核对对象已不是 PRD 描述的那个工程

**当前工作区是一个被回退过的早期快照（STARFORGE 桌面版），不是 PRD §3.3 描述的 BuildIt VR 工程。** 证据：

| 事实 | 证据 |
|---|---|
| `Assets/Scripts` 只有 4 个目录 / 34 个 `.cs`：`Core`、`Runtime`、`UI`、`World` | 目录实测；[GameData.cs](file:///d:/universe/universe_work/client/Assets/Scripts/Core/GameData.cs) 命名空间为 `Starforge` |
| PRD §10 依赖的 `Scripts/Net`、`Scripts/Assistant`、`Scripts/Editor` **全部不存在** | 无 `Assets/Scripts/Net`、`Assets/Scripts/Assistant`、`Assets/Scripts/Editor` |
| 后端注释引用的 `client/Assets/Scripts/Net/ApiModels.cs` 不存在 | [models.py](file:///d:/universe/universe_work/server/app/models.py#L1-L9) 第 3 行 |
| 工程内**零** XR 代码：全 `Assets` 树 grep `XRGrabInteractable`/`UnityEngine.XR`/`PXR_`/`InputSystem` = 0 命中 | 实测 grep |
| `Packages/manifest.json` **无** PICO XR SDK、XRI、Input System、glTFast | [manifest.json](file:///d:/universe/universe_work/client/Packages/manifest.json) 全 42 行仅有 ugui/timeline/mcp 等 |
| 无 `Assets/XR`、`Assets/XRI` 目录与任何 XR Loader 资产 | 目录实测 |
| git HEAD 是新版（`fe42772 引入 BuildItVR.Core/Net 与测试 asmdef（P3-01）`），工作树却是回退态：`2201 deleted / 32 modified / 57 untracked` | `git status --porcelain` |

**推论**：任务背景里那些「已知事实」（编译 0 error、EditMode 89/89、`AIChatClient` 离线短路、`VrBuildTools.cs`、`FlowHud.cs`、`PartSocket.cs`、`SampleScene` 程序化生成）**在当前工作树上全部不成立**，不能在核对中引用。

**但后端是完好的**：`server/` 与 PRD §13.1 高度一致（详见 §2）。所以本次差距分两类性质：
- 后端：**实现滞留在 Mock 阶段**（PRD 说要做真模型）→ 属于「实现未跟上 PRD」；
- 客户端：**根本是另一个产品**（第一人称桌面装机 + 霓虹集市选购 + 性能评级）→ 属于「基准冲突，不是补差距能解决的」。

这一点必须先拍板，否则后面所有工作量估算都无意义（见 §5-A）。

---

## 1. 验收点判定表

判定口径：**已实现** / **部分实现** / **未实现** / **与 PRD 冲突**（写了但做法与 PRD 相反）。

### 1.1 客户端 · 玩法与流程

| # | PRD 验收点 | 判定 | 证据 |
|---|---|---|---|
| 1 | §4.2 八步标准装机流程（主板→CPU→散热器→内存×2→M.2→显卡→电源接线→POST） | **未实现** | 现流程是按「品类」而非「步骤」驱动：5 个品类枚举 [GameData.cs L7-L14](file:///d:/universe/universe_work/client/Assets/Scripts/Core/GameData.cs#L7-L14)；全工程无 `stepIndex`/`StepDefinition`/状态机（grep 0 命中） |
| 2 | §4.2 步骤依赖（散热器没 CPU 压不下、CPU 没主板装不进） | **部分实现** | 只有一条硬依赖：主板必须先装 [GameData.cs L281-L285](file:///d:/universe/universe_work/client/Assets/Scripts/Core/GameData.cs#L281-L285)。其余 4 件任意顺序、无散热器、无「CPU→散热器」依赖 |
| 3 | §4.2 步骤 1 位置容差 ±3cm、螺孔对齐 | **未实现** | 无距离/坐标容差判定；安装靠准星命中可交互体点击（[AssemblyDragController.cs L351-L364](file:///d:/universe/universe_work/client/Assets/Scripts/Runtime/AssemblyDragController.cs#L351-L364)） |
| 4 | §4.2 步骤 2 / §6.2 FR-08 方向校验（旋转误差 <15°、方向反拒绝吸附） | **未实现** | 全工程无「用四元数夹角做方向判定」；`Quaternion` 仅用于手持件视觉抖动 [AssemblyDragController.cs L224](file:///d:/universe/universe_work/client/Assets/Scripts/Runtime/AssemblyDragController.cs#L224)、[L275](file:///d:/universe/universe_work/client/Assets/Scripts/Runtime/AssemblyDragController.cs#L275) |
| 5 | §7.2 吸附容差表（CPU/内存/SSD 2cm·15°，显卡 3cm·12°，线缆 4cm·25°） | **未实现** | 无容差参数，任何位置偏移都不影响成功/失败 |
| 6 | §6.2 FR-09 四类错误检测（①插错槽 ②方向反 ③顺序错 ④漏装即开机） | **部分实现** | 实现了「②③④的弱化版」：未选购 [L271-L275](file:///d:/universe/universe_work/client/Assets/Scripts/Core/GameData.cs#L271-L275)、已装重复 [L276-L280](file:///d:/universe/universe_work/client/Assets/Scripts/Core/GameData.cs#L276-L280)、主板优先 [L281-L285](file:///d:/universe/universe_work/client/Assets/Scripts/Core/GameData.cs#L281-L285)、漏装不能开机（开机被 `AllPowerCablesConnected` 硬门禁，[CyberForgeApp.cs L403](file:///d:/universe/universe_work/client/Assets/Scripts/Runtime/CyberForgeApp.cs#L403)、[L432](file:///d:/universe/universe_work/client/Assets/Scripts/Runtime/CyberForgeApp.cs#L432)）。**「插错槽」「方向反」完全没有** |
| 7 | §6.2 FR-10 错误反馈（拒绝吸附 + 红闪 + 错误音 + HUD 文字，不依赖网络） | **部分实现** | 本地文字 Toast + 合成错误音已接线（[AssemblyDragController.cs L350-L364](file:///d:/universe/universe_work/client/Assets/Scripts/Runtime/AssemblyDragController.cs#L350-L364)、[GameAudio.cs L44](file:///d:/universe/universe_work/client/Assets/Scripts/Runtime/GameAudio.cs#L44)/[L157](file:///d:/universe/universe_work/client/Assets/Scripts/Runtime/GameAudio.cs#L157)），**无红闪、无错误定位高亮、无错误分类** |
| 8 | §4.2 步骤 8 POST 全量校验 + 错误清单 + 高亮对应零件（FR-11） | **与 PRD 冲突** | 现实现是「用硬门禁阻止带错开机」，通过后播一段显示器开机动画（POST→Logo→欢迎→桌面）[ScreenDisplay.cs L54-L87](file:///d:/universe/universe_work/client/Assets/Scripts/Runtime/ScreenDisplay.cs#L54-L87)，**没有「有错→蜂鸣+定位」这条分支** |
| 9 | §4.4 评分 = 100 − 错误×5 − 提示×3 − 超时扣分 | **与 PRD 冲突** | 现评分是把 5 件配件的**性能分相加**并映射 S+/S/A/B/C 等级 [GameData.cs L328-L337](file:///d:/universe/universe_work/client/Assets/Scripts/Core/GameData.cs#L328-L337)、[L350-L358](file:///d:/universe/universe_work/client/Assets/Scripts/Core/GameData.cs#L350-L358)。无错误计数、无提示计数、无计时 |
| 10 | §4.4/§11 结算页（总分/用时/错误明细/AI 评语）+ 重玩 | **未实现** | 全 UI 层无「结算/得分/用时」页（grep `结算\|Summary\|Result` 只命中商店「性能评分」[GameUI.Shop.cs L143](file:///d:/universe/universe_work/client/Assets/Scripts/UI/GameUI.Shop.cs#L143)） |
| 11 | §6.2 FR-12 本地 PlayerPrefs 存最佳成绩 | **未实现** | 全工程无 `PlayerPrefs` 使用 |
| 12 | §6.1 FR-02 近身抓取 + 2m 射线抓；FR-03 手腕旋转 + 摇杆微调 | **与 PRD 冲突** | 输入是键鼠第一人称：准星 + `左键/E`，光标锁定 [CyberForgeApp.cs L45-L47](file:///d:/universe/universe_work/client/Assets/Scripts/Runtime/CyberForgeApp.cs#L45-L47)、[L545-L549](file:///d:/universe/universe_work/client/Assets/Scripts/Runtime/CyberForgeApp.cs#L545-L549) |
| 13 | §6.1 FR-04 幽灵预览 + 位置/角度双判定 + 松手吸附 | **未实现** | 有「靶心高亮」但无幽灵预览、无角度判定、无松手吸附（点击即装） |
| 14 | §6.1 FR-05 吸附反馈（Lerp 150ms + 音效 + 震动 0.5/80ms + 缩放 1.02） | **部分实现** | 有安装弹跳缩放与音效（[CaseController.cs L507](file:///d:/universe/universe_work/client/Assets/Scripts/Runtime/CaseController.cs#L507)），**无震动**（桌面端无手柄） |
| 15 | §6.1 FR-06 已装零件可拆（挑战模式允许返工） | **部分实现** | 只能通过「重新选一件该品类配件」间接卸下 [GameData.cs L258-L260](file:///d:/universe/universe_work/client/Assets/Scripts/Core/GameData.cs#L258-L260)，无主动拆除 |
| 16 | §6.2 FR-13 任意时刻重开（重置 socket 与计数） | **已实现** | `GameState.Reset()` [GameData.cs L224-L232](file:///d:/universe/universe_work/client/Assets/Scripts/Core/GameData.cs#L224-L232) |
| 17 | §6.2 FR-14 挑战模式（5 分钟倒计时/无提示/错误扣时） | **未实现** | — |
| 18 | §6.2 FR-15 埋点日志（每步耗时/错误类型写本地 txt） | **未实现** | 无日志落盘 |
| 19 | §6.4 FR-16 目标 socket 呼吸光圈 + 箭头 + 目标零件描边 | **部分实现** | 有全息靶心与提示箭头（[CaseController.cs L369-L377](file:///d:/universe/universe_work/client/Assets/Scripts/Runtime/CaseController.cs#L369-L377)、[L471](file:///d:/universe/universe_work/client/Assets/Scripts/Runtime/CaseController.cs#L471)），无零件描边 |
| 20 | §6.4 FR-17 零件信息卡 | **已实现** | 商店/待装台有规格卡 [GameUI.Shop.cs L143](file:///d:/universe/universe_work/client/Assets/Scripts/UI/GameUI.Shop.cs#L143) |
| 21 | §6.4 FR-18 HUD 常驻提示 +「为什么这么做」按钮 | **部分实现** | HUD 提示有（[GameUI.cs L151](file:///d:/universe/universe_work/client/Assets/Scripts/UI/GameUI.cs#L151)），**无「为什么」入口** |
| 22 | §6.4 FR-20 音效（抓/放/吸附/卡扣/错误/风扇/POST） | **部分实现** | 程序合成 8 类音效（click/select/install/error/powerOn/bootChime/success/ambient）[GameAudio.cs L12-L13](file:///d:/universe/universe_work/client/Assets/Scripts/Runtime/GameAudio.cs#L12-L13)；无风扇声、无卡扣锁死声 |
| 23 | §6.4 FR-21 完成演出（侧板合上→风扇转→RGB 渐亮→Logo） | **部分实现** | 有开机演出与 RGB/辉光动画，无侧板合上 |
| 24 | §7.1 工作台 1:1 尺寸、AI 面板左 0.4m 倾角 15° | **未实现** | 无 AI 面板；工作台尺寸未按 PRD 表复核 |
| 25 | §6.3 FR-30~FR-37 AI 助教全部 8 条（唤起/快捷问/键盘/上下文/打字机/思考态/错误增强/结算评语） | **未实现** | 全工程无 Assistant 层、无网络代码（见 1.2） |
| 26 | §6.3 FR-38 降级（3s 超时、重试 1 次、离线话术库、HUD「离线模式」角标） | **未实现** | 无网络层，也就无从降级 |
| 27 | §6.3 FR-42 设置页可改服务器 IP:Port | **未实现** | 无设置页、无地址配置 |

### 1.2 客户端 ↔ 后端 联通

| # | PRD 验收点 | 判定 | 证据 |
|---|---|---|---|
| 28 | 客户端存在 `Assets/Scripts/Net/`（ApiModels + AIChatClient） | **未实现** | 目录不存在；[models.py L3](file:///d:/universe/universe_work/server/app/models.py#L3) 引用的路径为空 |
| 29 | 客户端代码中不出现任何后端调用 | **未实现（且与 PRD 相反）** | `Assets/Scripts` 全树 grep `http://` / `127.0.0.1` / `:8000` / `/chat` / `/explain` / `/settle` / `/health` = **0 命中** |
| 30 | `sessionId` 生成、`installedParts` / `lastError` 上下文上报（FR-33） | **未实现** | 无序列化模型 |
| 31 | 3s 超时 + 重试 1 次 + 队列（连点不并发，§11） | **未实现** | — |

### 1.3 后端与 AI

| # | PRD 验收点 | 判定 | 证据 |
|---|---|---|---|
| 32 | §3.1/§13.1 四端点，路径与字段一致 | **已实现（实测通过）** | `/api/v1/assistant/ask`、`/explain`、`/session/finish`、`/health` — [main.py L172-L334](file:///d:/universe/universe_work/server/app/main.py)。本轮用 TestClient 实测 4 个端点全 `200`，字段与 §13.1 一致（`answer/source/fallback/latencyMs/model` + 增量 `cacheHit`） |
| 33 | 契约容错（未知 errorType / 越界 stepIndex 不 500） | **已实现（实测通过）** | `stepIndex=9` + 越界问题实测返回通用话术 200；解释表未知类型走通用模板 [mock_data.py L284-L301](file:///d:/universe/universe_work/server/app/mock_data.py#L284-L301) |
| 34 | FastAPI + Pydantic v2 + OpenAPI `/docs` | **已实现** | [main.py L88-L112](file:///d:/universe/universe_work/server/app/main.py)、[models.py](file:///d:/universe/universe_work/server/app/models.py) 全篇 `ConfigDict(extra="ignore")` |
| 35 | §8.2 `run.bat` 一条命令起服务 | **已实现** | [run.bat L13-L62](file:///d:/universe/universe_work/server/run.bat#L13-L62)（自动建 venv / 装依赖 / 复制 .env / 起 uvicorn） |
| 36 | §3.2/§8.3 限制监听地址（不暴露到局域网） | **已实现** | 默认 `127.0.0.1` [settings.py L79](file:///d:/universe/universe_work/server/app/settings.py#L79)、[run.bat L56](file:///d:/universe/universe_work/server/run.bat#L56) |
| 37 | §9/§8.4 Ollama 真实接入（`/api/chat`、keep_alive 30m、temp 0.3、num_predict 160、num_ctx 2048） | **未实现** | `MOCK_MODE=0` 时**仍不调用模型**，直接返回兜底模板并标 `source="fallback"` [main.py L216-L230](file:///d:/universe/universe_work/server/app/main.py#L216-L230)；全后端无 `httpx` 调用、无 `api/chat`、无 `keep_alive`，`httpx` 仅在 requirements 里躺着 [requirements.txt L8-L9](file:///d:/universe/universe_work/server/requirements.txt#L8-L9) |
| 38 | §9.2 提示词工程（`prompt.py` 维护的 SYSTEM_PROMPT） | **未实现** | 无 `prompt.py`；无 system prompt 文本 |
| 39 | §9.3 知识库 38 条（`knowledge/steps.json` / `errors.json`）+ `stepIndex` 过滤 + tags 打分取 top2 | **未实现** | `server/` 下无 `knowledge/` 目录。现有替代物是硬编码关键词表 + 按 partId 的文案表 [mock_data.py](file:///d:/universe/universe_work/server/app/mock_data.py)，**可作兜底文案，但不是 PRD 的知识库**（无 tags 打分、无热加载） |
| 40 | §9.4 缓存（sha1 key、TTL 10min、LRU 200） | **未实现** | 响应 `cacheHit` 恒为 `false` [main.py L212](file:///d:/universe/universe_work/server/app/main.py) |
| 41 | §9.4 超时（ask 3s / explain 3s / finish 8s / health 1s） | **部分实现（仅配置）** | 四个超时值已在 [settings.py L87-L90](file:///d:/universe/universe_work/server/app/settings.py#L87-L90) 定义，但**无任何调用点**，即配置存在、行为不存在 |
| 42 | §9.4 预热（`tools/warmup.py`）+ 缓存预热后首答 ≤5s | **未实现** | 无 `tools/` 目录；`/health.warmedUp` 恒 `false` |
| 43 | §9.4/§11 降级：模型超时→兜底 + `fallback:true` | **已实现（后端侧）** | 兜底模板齐全 [mock_data.py L417-L441](file:///d:/universe/universe_work/server/app/mock_data.py#L417-L441)；但客户端侧尚无消费方 |
| 44 | §11 `/health` 返回 `ollamaReachable:true` | **与 PRD 不符（如实）** | Mock 与占位模式都返回 `false`、`status="ok"`/`"degraded"` [main.py L335-L353](file:///d:/universe/universe_work/server/app/main.py#L335-L353)。后端自己文档化了这一点，属实而非 bug |
| 45 | §8.1 日志埋点 `logs/*.jsonl`、latency 落盘、`queueDepth` 真实值 | **部分实现** | 有 access log + `X-Process-Time-Ms` + 50 次滑动平均 [main.py L120-L140](file:///d:/universe/universe_work/server/app/main.py)；**无 jsonl 落盘**，`queueDepth` 恒 `0` |
| 46 | §9.5 评测（20 题 + `tools/eval.py` + 结果表）、§11 越界拒答率 100% | **未实现** | 无 `tools/eval.py`；越界问题目前**不拒答**，返回通用装机话术（实测「今天天气怎么样」→ 通用回答） |
| 47 | §9.5/§11 联网方案：`adb reverse` 脚本、局域网 IP 说明 | **未实现（交付物）** | 无 `tools/`、无脚本；[README.md](file:///d:/universe/universe_work/server/README.md) 有文字说明，无脚本 |
| 48 | §10.5 兜底文案单一来源 `Assets/Data/Fallback/` ←→ 后端同步 | **未实现** | `Assets/Data/` 不存在；无 `tools/sync_fallback.py` |

### 1.4 交付物 · 技术底座

| # | PRD 验收点 | 判定 | 证据 |
|---|---|---|---|
| 49 | §11 APK 装 Neo3、冷启动 ≤15s | **未实现（不可能达成）** | 无 PICO SDK、无 XRI、无 XR Loader、无 `Assets/Plugins/Android`（目录为空）。当前工程是桌面键鼠工程 |
| 50 | §8.3 Target Architectures = ARM64(2) | **与 PRD 冲突** | [ProjectSettings.asset L265](file:///d:/universe/universe_work/client/ProjectSettings/ProjectSettings.asset) `AndroidTargetArchitectures: 1`（仅 ARMv7）——PRD §8.3 表格写「✅ 已改」，实际未改 |
| 51 | §8.3 Minimum API Level = 29 | **与 PRD 冲突** | [L173](file:///d:/universe/universe_work/client/ProjectSettings/ProjectSettings.asset) `AndroidMinSdkVersion: 22` |
| 52 | §8.3 Allow HTTP = 1 | **与 PRD 冲突** | [L864](file:///d:/universe/universe_work/client/ProjectSettings/ProjectSettings.asset) `insecureHttpOption: 0`（NotAllowed）→ 即便接了后端也会被系统拦截 |
| 53 | §8.3 Scripting Backend = IL2CPP | **与 PRD 冲突** | [L748](file:///d:/universe/universe_work/client/ProjectSettings/ProjectSettings.asset) `scriptingBackend: {}`（空 = 默认 Mono） |
| 54 | §8.3 Package Name 非空 | **与 PRD 冲突** | [L165](file:///d:/universe/universe_work/client/ProjectSettings/ProjectSettings.asset) `applicationIdentifier: {}`；[L15-L16](file:///d:/universe/universe_work/client/ProjectSettings/ProjectSettings.asset) `companyName: DefaultCompany` / `productName: My project (16)` |
| 55 | §8.1 URP 14.x + Single Pass Instanced | **与 PRD 冲突** | manifest 无 `com.unity.render-pipelines.universal`；README 自述 Built-in RP |
| 56 | §11 稳定 72fps | **与 PRD 冲突** | [CyberForgeApp.cs L45](file:///d:/universe/universe_work/client/Assets/Scripts/Runtime/CyberForgeApp.cs#L45) `Application.targetFrameRate = 60`；且画质档位默认 Ultra（`m_CurrentQuality: 5`，pixelLightCount 12 / AA 2）[QualitySettings.asset L7](file:///d:/universe/universe_work/client/ProjectSettings/QualitySettings.asset) |
| 57 | §8.5 消除 `file:` 本机绝对路径（R14 高危） | **部分实现** | PICO 相关 `file:` 已消失（因为 SDK 根本没装），但 [manifest.json L3](file:///d:/universe/universe_work/client/Packages/manifest.json#L3) 仍留 `com.coplaydev.unity-mcp: file:D:/universe/...` |
| 58 | §8.1 显式声明 XRI 2.6.4 / Input System 1.14.0 为直接依赖 | **未实现** | manifest 两者皆无；`activeInputHandler: 0`（旧 Input Manager）[L852](file:///d:/universe/universe_work/client/ProjectSettings/ProjectSettings.asset) |
| 59 | §8.1 Newtonsoft Json（JsonUtility 不适用嵌套） | **未实现** | manifest 无 `com.unity.nuget.newtonsoft-json` |
| 60 | §5.1 分层：XR Rig 抓取/吸附/校验/状态机（本地离线） | **部分实现（形态完全不同）** | 有本地判定但非 XR、非状态机 |
| 61 | §1.4 交付：部署脚本 + 演示视频 + 答辩 PPT + 实验报告 | **未实现** | `docs/` 有 10 份设计文档，但无视频/PPT/实验报告；`server/` 有 README/CONTRACT-MAPPING |
| 62 | §1.5 / §10.3 包体 ≤300MB、单零件 ≤8k 面、场景 DC ≤120 | **未验证** | 无 APK、无 Profiler 数据；无法从工程静态判定 |
| 63 | §3.1 完整音效 + 完成后的开机演出 | **部分实现** | 见 1.1 #22/#23 |

**统计**：已实现 8 / 部分实现 14 / 未实现 33 / 与 PRD 冲突 8（共 63 个可核对点）。

---

## 2. 重点核对小结（按 PRD 的四大块）

**① 后端 `server/`（相对最好，但停在 Mock）**
- 4 端点 ✓、路径与 §13.1 逐字对齐 ✓、Pydantic 容错 ✓、`run.bat` ✓、监听地址收窄 ✓、降级模板 ✓、访问日志 ✓。
- **Ollama 完全没接**：`MOCK_MODE=0` 也只是换了一套兜底文案（`source="fallback"`），不产生任何 `httpx` 请求。这是 PRD §3.1/§9 的核心交付，属最大单点缺口。
- **提示词、知识库、LRU 缓存、预热、评测、jsonl 日志、`adb reverse` 脚本** 全缺；`knowledge/`、`tools/` 目录不存在。
- 现有 `mock_data.py` 的按 partId 文案表质量不错，**可以直接降格复用为「本地兜底话术库」**，不算浪费。

**② 客户端 ↔ 后端联通**
- **零联通**。客户端无 Net 层、无任何 HTTP 调用、无 sessionId、无上下文上报、无超时/重试/队列、无离线角标。
- 契约是**单边的**：后端按 `ApiModels.cs` 的字段命名（camelCase）来写，但那个文件在当前树里不存在，所谓「字段级对齐」无法验证。

**③ 判定与流程**
- 没有「8 步」，是「5 件硬件 + 2 根线 + 1 个开机键」的品类流程。
- 判定只有 3 条硬规则：未选购 / 已装 / 主板优先 + 开机门禁。**方向、容差、插错槽、漏装清单四项核心判定全部缺失**（PRD §9.1 称「判定是产品可信度的根」，这块是空心）。
- 评分口径与 PRD 完全冲突（性能分 CD 值 vs 行为分）。
- 结算页、计时、错误计数、最佳成绩均无。

**④ 交付物**
- APK **不可用**（无 XR SDK、Android 配置全为默认值），72fps 不可能（目标 60 + Ultra 画质）。
- 权限：无 `AndroidManifest.xml`，无网络权限声明（`insecureHttpOption: 0` 下即使加了也不会放行）。
- 包体/面数/DC：无实测数据。
- 文档：设计文档齐全（`docs/` 10 份），**交付类材料（视频/PPT/实验报告）为零**。

---

## 3. PRD 说「本期不做」却做了的部分

**§3.2 的 9 条 Out-of-Scope，逐条核对结果：一条都没做。** 无向量库、无 TTS、无云端/账号/鉴权、无螺丝、无硅脂/BIOS/装系统、无线材物理、无手部追踪、无多人/排行榜。

**但存在更严重的问题：做了 PRD 完全没定义的整块功能（超范围）**，这才是「做了不该做的」的真实形态：

| 现实现有、PRD 未定义的功能 | 证据 |
|---|---|
| **采购 / 商店 / 经济系统**：传送门 → 霓虹集市 5 家精品店选购，配件带价格（1099/2699/4299…）与总价 | [GameData.cs L58-L120](file:///d:/universe/universe_work/client/Assets/Scripts/Core/GameData.cs#L58-L120)（15 个 SKU + price）、[L339-L348](file:///d:/universe/universe_work/client/Assets/Scripts/Core/GameData.cs#L339-L348)（`TotalPrice`）、[ShopKiosk.cs](file:///d:/universe/universe_work/client/Assets/Scripts/World/ShopKiosk.cs)、[MarketWorld.cs](file:///d:/universe/universe_work/client/Assets/Scripts/World/MarketWorld.cs) |
| **性能评分 / 评级体系**（S+ 星际旗舰·S 性能猛兽·A/B/C） | [GameData.cs L350-L358](file:///d:/universe/universe_work/client/Assets/Scripts/Core/GameData.cs#L350-L358) |
| **太空工作室 + 传送门 + 商店街** 场景形态 | [SpaceEnvironment.cs](file:///d:/universe/universe_work/client/Assets/Scripts/World/SpaceEnvironment.cs)、[PortalBuilder.cs](file:///d:/universe/universe_work/client/Assets/Scripts/World/PortalBuilder.cs)、[PortalVortex.cs](file:///d:/universe/universe_work/client/Assets/Scripts/Runtime/PortalVortex.cs) |
| **第一人称行走 + 鼠标锁定**（PRD 是固定工位 6DoF） | [PlayerController.cs](file:///d:/universe/universe_work/client/Assets/Scripts/Runtime/PlayerController.cs)、[CyberForgeApp.cs L545-L549](file:///d:/universe/universe_work/client/Assets/Scripts/Runtime/CyberForgeApp.cs#L545-L549) |

按 PRD §2，目标用户是「站立/坐姿固定在工位前，手柄代替双手」；当前是「穿过传送门逛市场买配件」。**这不是差距，是产品定义分歧。**

---

## 4. 按优先级排的差距清单

改动量：S ≈ 半天内、M ≈ 1–3 天、L ≈ 1 周以上（单人不含返工）。

| 序 | 差距 | 缺什么 | 影响哪条验收 | 量 |
|---|---|---|---|---|
| **1** | **产品基线未定** | 当前树是 STARFORGE，PRD 是 BuildIt VR。需明确「以哪个为母体」 | §11 全部（不解决则其余项无意义） | **L** |
| **2** | **无 XR 底座** | PICO Integration SDK 2.5.0 + XRI 2.6.4 + Input System 1.14.0 进 manifest；XR Loader；XR Origin；手柄输入映射 | §11「APK 装 Neo3」「冷启动」「抓取成功率」；§8.5 R14 | **L** |
| **3** | **Android 打包配置全是默认值** | arch→ARM64、minSdk→29、insecureHttp→1、IL2CPP、包名、targetFrameRate→72、画质档位降到 Android 可用档 | §8.3 全表、§11 72fps、§11 后端联通 | **S** |
| **4** | **没有 8 步状态机与判定内核** | `StepDefinition` 配置表 + `stepIndex` + 四类错误枚举（orientation/not_fully_inserted/step_order/missing_on_boot/misaligned）+ 容差表 + 方向夹角判定 | §4.2、FR-07/08/09/11、§11「4 类错误 100% 拦截」 | **L** |
| **5** | **无结算与评分** | 100 分公式（错误/提示/超时）+ 计时 + 错误明细 + 结算页 + 重玩 + PlayerPrefs | §4.4、FR-12、§11「…结算→重玩」 | **M** |
| **6** | **客户端无 Net / Assistant 层** | `ApiModels` + `AIChatClient`（3s 超时/重试 1 次/串行队列）+ sessionId + 上下文 + 离线角标 + 服务器地址设置 | FR-30~38/42、§11 降级三条 | **L** |
| **7** | **后端不接 Ollama** | `prompt.py`（SYSTEM_PROMPT）+ `httpx` 调 `/api/chat`（keep_alive/temp/num_predict/num_ctx）+ 超时落地 + LRU 缓存接入 | §11「`/health` ollama:true」「p95 ≤3s」「20 题 ≥85%」 | **M–L** |
| **8** | **知识库缺失** | `knowledge/steps.json`（8）+ `errors.json`（30）+ `stepIndex` 过滤 + tags 打分 top2 | §9.3、FR-36 解释质量 | **M** |
| **9** | **AI 表现层缺失** | AI 面板（左 0.4m/15°）、4 个动态快捷问、虚拟键盘、打字机、思考态、机器人三态 | FR-30/31/32/34/35、FR-23 | **M–L** |
| **10** | **POST 语义反了** | 改成「带错也能开机 → 蜂鸣 + 错误清单 + 高亮定位」，而不是硬门禁 | FR-11、§4.2 步 8、§11「漏装即开机被拦截」 | **M** |
| **11** | **评测与运维脚本缺失** | `tools/warmup.py`、`tools/eval.py`（20 题）、`tools/adb_reverse.bat`、`logs/*.jsonl`、`queueDepth` 真实化 | §11 后端 5 条 + 降级 3 条 | **M** |
| **12** | **兜底文案双源风险** | `Assets/Data/Fallback/` + `tools/sync_fallback.py` 打通 | §10.5 约束 4 | **S–M** |
| **13** | **无真机性能数据** | 建 Dev Build、Profiler 72fps 采样、APK 体积、DC 统计 | §1.5 包体/帧率、§10.3 DC ≤120 | **M**（需真机） |
| **14** | **交付材料为零** | 演示视频、答辩 PPT、实验报告、断网演练记录 | §1.4、§10.4 第 8–9 项 | **M** |

---

## 5. 需要你拍板的产品口径（不拍板就会返工）

**A. 以哪个产品为基线？**（最关键，卡住 1–14 全部）
1. 回到 PRD：把当前树当「视觉/场景参考」，重做 XR + 8 步（工作量大，但符合答辩口径）；
2. 保留 STARFORGE：改 PRD 为「第一人称桌面装机 + 选购 + 评级」（保住已有工作量，但要重写 PRD §2/§4/§6/§7 和全部验收指标）；
3. 混合：STARFORGE 做场景与零件美术母体，逻辑层移植为 VR 8 步（推荐，但要说清「移植」是重写交互层，不是搬脚本）。

**B. 采购/经济/评级是否保留？** PRD §3.1 完全没有商店、价格、S+ 评级。保留则 PRD 需扩范围；砍掉则 [MarketWorld.cs](file:///d:/universe/universe_work/client/Assets/Scripts/World/MarketWorld.cs)、[ShopKiosk.cs](file:///d:/universe/universe_work/client/Assets/Scripts/World/ShopKiosk.cs) 与 15 个 SKU 全废。

**C. 「8 步」如何对齐现有 5 件 + 2 线？** 建议映射：主板入箱 / CPU / 散热器 / 内存 / M.2 / 显卡 / 电源+24pin+8pin / POST。当前缺「散热器」这一实体与「内存×2」的条数概念，需要确认是否补模型。

**D. 评分口径二选一还是并存？** PRD 的 100 分行为分（错误/提示/超时）与现有性能评级（S+/A/B/C）语义不同。并存会让结算页出现两个「分」，建议：**行为分做主分，性能评级降级为「配置点评」副信息**。

**E. 时间不够时砍哪条？** 按 §10.4 验收，后端有 5 条硬指标依赖 Ollama。若 Ollama 来不及，需明确接受「`/health` 恒 `ollamaReachable:false`，Mock 交付」，并同步修改 §11 验收表——**不能留着一个必然失败的表去答辩**。

---

## 6. 建议接下来先做的 3 件事

**第 1 件：定基线并落一页纸结论（先于一切编码）**
就 §5-A/B/C/D 出一份决策记录，写清「母体是哪个工程、商店留不留、8 步映射表、评分口径」。理由：现在客户端与 PRD 是两套产品定义，任何编码都在赌一个未定的前提。

**第 2 件：把 XR 与 Android 底座打通，并用一个空场景在真机上验证**
manifest 补 PICO SDK 2.5.0 + XRI 2.6.4 + Input System 1.14.0，`ProjectSettings` 改 ARM64 / minSdk 29 / insecureHttp 1 / IL2CPP / 包名 / `targetFrameRate=72` / 画质降档，出一个能在 Neo3 上跑起来、能读到双手柄位姿的最小 APK。理由：这是 §11 所有真机条目的唯一前置，也是唯一能证明「工程可交付」的动作；配置改动量只有 S，收益最大。

**第 3 件：在现有 `GameState` 上加装「8 步状态机 + 四类错误枚举 + 100 分评分/结算页」，先不接 AI**
现有 `GameState` 已有变更事件（[GameData.cs L214](file:///d:/universe/universe_work/client/Assets/Scripts/Core/GameData.cs#L214)）、安装/拆除/供电/开机四个明确的判定点，加装成本最低；做完后 §11 的「4 类错误 100% 拦截」「完整走通到结算→重玩」「后端全挂也能玩完」三条同时可验。理由：这三条是 PRD §1.3 第 2 条原则的落点，且完全不依赖后端与美术。

**后端不建议动**：Mock 阶段成果（4 端点 + 契约 + `run.bat` + 兜底模板）本轮实测全部通过，是本仓库唯一可以直接进答辩演示的部分。等第 1、2 件落地、客户端 Net 层就位后，再接 Ollama 与知识库，避免「接好了没人调用」的空转。
