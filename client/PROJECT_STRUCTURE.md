# PROJECT_STRUCTURE.md — Unity 项目结构文件

> 本文件是项目的**唯一真相源**，位于 Unity 工程根目录。任何设备开工前必须读取本文件。
> 使用纯 Markdown + UTF-8 编码，路径同时记录绝对路径与相对路径，兼容 Windows / macOS / Linux。
> 唯一维护者：`unity-project-engineer`。其他成员只读。
> **每完成工作流程一步必须立即更新本文件，写入精确到分钟的时间戳并追加同步记录；禁止攒批或只在收工更新。**

---

## 0. 项目元信息

| 字段 | 值 |
|------|----|
| 项目名称 | BuildIt VR / 装机模拟器（VR 电脑装机模拟，PICO Neo3 + 本地 AI 助教） |
| 工程根目录（绝对路径） | `D:/universe/universe_work/client` |
| 工程根目录（相对路径约定） | `.`（本文件所在目录）；仓库根 `D:/universe/universe_work`（含 `docs/` PRD、`server/` 后端占位） |
| Unity 版本 | 2022.3.62f3c1（中国版）；渲染管线 URP 14.0.12；Android 配置 ARM64 / IL2CPP / API 29 / 允许明文 HTTP |
| 目标平台 | 主平台 **PICO Neo3**（Android 10 / API 29，PICO Integration SDK 2.5.0，6DoF 双手柄）；配套本地后端 Windows（FastAPI + Ollama qwen2.5，`server/` 尚未实现） |
| 微信小游戏优化师介入状态 | **跳过**（依据：目标平台为 PICO Neo3 Android，不含微信小游戏） |
| MCP 服务地址 | `http://127.0.0.1:8080/mcp`（HTTP JSON-RPC / SSE，uvicorn，运行于 Unity 编辑器内；**每次开工必须重新向用户确认，禁止使用缓存**） |
| MCP 工具清单摘要 | execute_code、execute_menu_item、read_console、refresh_unity、manage_scene、manage_gameobject、manage_components、manage_prefabs、manage_asset、find_gameobjects、manage_build、manage_editor、manage_packages 等 |
| Git 仓库 / 分支 / 基线提交 | 仓库 `D:/universe/universe_work`；分支 `mhy`；基线提交 `94c45aa`（docs: 新增资源与目录规范 v1.0） |
| 策划基线文档 | `D:/universe/universe_work/docs/设计-功能清单与验收标准.md`（457 行，Phase 1 产出 / T004；里程碑 M0–M4、FR 清单 40 条：P0 28 / P1 11 / P2 1（含 FR-NEW-01~04）、验收标准 V-* 及 6 条已拍板决策点） |
| 架构基线文档 | `D:/universe/universe_work/docs/架构设计.md`（837 行，Phase 2 / T005 产出，unity-architect 贺宏图；ADR-01~09、数据模型、核心运行时、AI 旁路与网络层、兼容性与工程治理、Phase 3 子任务 P3-00~P3-24、5 条待确认问题） |
| 创建时间 | 2026-12-15T15:23+08:00 |
| 最后更新时间 | 2026-12-15T15:42+08:00 |
| 最近一次同步步骤 | Phase 2 决策点已由用户拍板（5 条全采纳 + P3-00 提交授权），进入 Phase 3 Wave 0 |
| 最后更新设备 | 毛恒宇 PC（设备标识 `maoheng yu-PC / win32`，OS Windows，shell: Git Bash） |
| 文档版本 | v1.0 |

---

## 1. 任务清单

| 任务 ID | 任务名称 | 负责人 | 状态 | 优先级 | 依赖任务 | 验收标准 | 更新记录（精确到分钟） |
|---------|----------|--------|------|--------|----------|----------|------------------------|
| T001 | 还原 B 的美术场景并清理穿模墙 | unity-artist（B，此前会话） | 已完成 | P0 | 无 | `_Creepy_Cat` 美术资源还原进 `Assets/Scenes/SampleScene.unity`；`_OriginalScene/_Walls/Wall_Simple_03_Long (1)` 已停用；Play 模式无穿模墙 | 2026-12-15T15:23+08:00 预检回填（此前会话产出，未提交 git） |
| T002 | 搭建 5 零件最小交互闭环（编辑器内） | unity-client-dev（此前会话） | 已完成 | P0 | T001 | 编辑器菜单 `BuildItVR/搭建最小交互闭环（5 步）` 幂等重建 XR Interaction Setup / VR_Flow / 5 StepDefinition / 5 PartDefinition / VR_Parts_Workbench 5 个 GrabbablePart / VR_Sockets 5 个 PartSocket / VR_DeskCollider / VR_HUD；Play 模式 5 零件稳定停在工作台不穿桌，5 步推进正确、错序被拒绝、HUD 更新正确 | 2026-12-15T15:23+08:00 预检回填（此前会话 Play 模式自测通过，非六级门禁正式归档） |
| T003 | 初始化 PROJECT_STRUCTURE.md 并完成 Phase 0 预检同步 | unity-project-engineer（舒承前） | 已完成 | P0 | 无 | 本文件在工程根目录创建成功；0–9 板块齐全且无占位符残留；用户已确认预检结论（MCP / 工程路径 / 目标平台 PICO Neo3 / 优化师跳过） | 2026-12-15T15:24+08:00 用户确认开工预检结论，PROJECT_STRUCTURE.md 初始化完成，Phase 0 收口 |
| T004 | Phase 1 需求与策划（PRD 8 步 → 功能清单 / 验收标准对齐） | unity-game-designer（计周全） | 已完成 | P0 | T003 | 8 步装配流程逐条映射为功能清单与可测验收标准；与 `docs/PRD-VR装机模拟.md` 无冲突；本文件功能结构板块同步更新 | 2026-12-15T15:30+08:00 产出 `docs/设计-功能清单与验收标准.md`（457 行，以策划最终版为准）；6 条决策点待用户拍板；2026-12-15T15:32+08:00 用户拍板 6 条决策点，全部按推荐采纳 |
| T005 | Phase 2 架构设计（模块边界 / 数据方案 / 兼容策略） | unity-architect（贺宏图） | 已完成 | P0 | T004 | 模块边界、数据方案（ScriptableObject / JSON）、跨设备与包依赖兼容策略（含 manifest 绝对路径问题 R14）成文；核心逻辑板块同步 | 2026-12-15T15:38+08:00 产出 `docs/架构设计.md`（837 行，ADR-01~09，P3-00~P3-24）；5 条待确认问题已提请用户 |
| T006 | Phase 3 客户端开发（按 Phase 2 拆分：完整 8 步、错误检测、HUD/UI、AI 客户端；M1 范围：8 步含 SSD / 电源接线 / POST，内存 1 PartDefinition + 2 socket，砍 FR-14） | unity-client-dev（待指派） | 待办 | P0 | T005 | 完整 8 步装配流程可跑通（含 M.2 SSD、电源 24pin/8pin 接线、POST 开机自检）；四类错误检测与提示生效；内存复用 Part_ram 1 个 PartDefinition + 2 个 socket（允许只装 1 条）；不实现挑战模式 FR-14；HUD/UI 覆盖主流程；`AIChatClient` 与本地后端联调通过；按架构 §8 子任务 P3-00~P3-23 执行 | 2026-12-15T15:32+08:00 用户拍板 6 条决策后补充 M1 范围口径；2026-12-15T15:38+08:00 补注「按架构 §8 子任务 P3-00~P3-23 执行」 |
| T007 | Phase 3 美术 / 场景 / 音频（9 个零件 / 线缆 prefab、工作台、音效、机器人） | unity-artist（待指派） | 待办 | P1 | T005 | 9 个 prefab（现有 5 + 新增 ssd / psu / cable_24pin / cable_8pin_cpu）位于 `Assets/Prefabs/Parts/Part_{partId}.prefab` 并挂好 GrabbablePart/PartSocket；工作台与场景表现达标；抓取/吸附/成功/错误音效接入（8 组）；机器人 AI 助教表现到位；按架构 P3-15/16 执行 | 2026-12-15T15:38+08:00 依架构 §4.3 / P3-15 将「8 个零件预制体」更正为「9 个零件 / 线缆 prefab」并补 prefab 路径约定 |
| T008 | 本地 FastAPI 后端 + Ollama + 知识库（`server/`） | 后端（待指派） | 待办 | P1 | T005 | `server/` 提供可行走的 FastAPI 服务与 `/chat` 类接口；接入 Ollama qwen2.5 与装机知识库；网络层契约与 `ApiModels` 一致 | 2026-12-15T15:23+08:00 建立条目（PRD 明确范围，Phase 3） |
| T009 | 六级门禁测试（Gate 1–6） | 测试（待指派） | 待办 | P0 | T006, T007 | Gate 1–6 逐关卡出结果并归档报告；第 5 板块门禁表与缺陷表逐条填写 | 2026-12-15T15:23+08:00 建立条目 |
| T010 | PICO Neo3 真机打包与回归 | unity-client-dev / 测试（待指派） | 待办 | P0 | T009 | ARM64 APK 打包成功；PICO Neo3 真机（Android 10 / API 29，6DoF 双手柄）跑通完整 8 步闭环；真机回归报告归档 | 2026-12-15T15:23+08:00 建立条目 |

> 状态流转规则：待办 → 进行中 → 已完成；阻塞需注明原因与解除条件。完成必须有测试结果支撑。
> 每次状态变更必须立即更新本表与第 9 板块同步记录。
> 遗留待修项（L-01～L-03）与未提交改动清单见第 8 板块。

---

## 2. 功能结构

> **策划基线**：`docs/设计-功能清单与验收标准.md`（D:/universe/universe_work/docs/设计-功能清单与验收标准.md，457 行，Phase 1 / T004 产出，起草 unity-game-designer 计周全 2026-12-15）。功能清单与验收标准以该文档为准，本板块只记录模块结构与实现状态。FR 清单口径（策划最终版）：共 **40 条 = PRD 36 条 + FR-NEW 4 条**，其中 **P0 28 项 / P1 11 项 / P2 1 项**（FR-NEW-01~04 均为 P1）；任务映射见下表。

### 2.1 策划里程碑基线（引自设计文档 §1.2）

| 里程碑 | 目标 | 包含 FR | 可演示闭环 | 对应任务 | 当前状态 |
|--------|------|---------|-----------|----------|----------|
| M0 最小闭环原型 | 编辑器 Play 模式跑通 5 零件顺序装配（主板→CPU→散热器→内存→显卡） | 部分 FR-02/04/05/07/10/16/18（5 步子集） | 编辑器 Play 5 步 + HUD + 错序拒绝 | T001、T002 | 已完成（此前会话人工自测，未按 Gate 1–6 正式归档） |
| M1 8 步规则闭环 | 补齐 M.2 SSD、电源 + 24pin/8pin 接线、开机自检 POST；错误类型枚举完整（错槽 / 反向 / 跳步 / 漏装即开机） | FR-03/04/07–11/13/16/18 及 FR-NEW-04 | 编辑器 Play：8 步标准流程 → 开机自检成功；四类错误 100% 拦截；30 条兼容校验用例 P0 子集（21 条，不含 C 组兼容性 6 条）全过 | T006 前半 | 待架构 / 开发（依赖 T005） |
| M2 完整可玩闭环 | 主菜单 / 结算 / 音效 / 完成演出 / 重玩；AI 面板用 Mock 打通 | FR-01/02/05/06/12/16/17/18/20/21、FR-30~35/38（对 Mock 后端起效）、FR-NEW-01/02/03（P1） | 主菜单→教学→8 步→开机演出→结算（本地模板评语）→重玩，全程无后端也成立 | T006 后半、T007 | 未开始（依赖 T005） |
| M3 AI 助教上线 | 真后端 + 知识库 + 4 端点 + 真模型 | FR-36/37/38（真模型）、FR-42，M2 中 Mock 的 FR-30~35 切真 | 任意步提问结合当前步骤回答；插错后本地文案 0ms 先出、AI 解释 3s 内追加 | T008（+ 客户端 `Scripts/Net` 联调） | 未开始 |
| M4 真机发布与交付 | APK、72fps、六级门禁、课程材料 | 全部 P0 回归；P1 视时间取舍 | PICO Neo3 真机冷启动→完整 8 步→开机演出→结算→重玩 | T009、T010 | 未开始 |

> 口径说明（已对齐）：M1 仅保留 FR-NEW-04（编辑器幂等搭建工具）；FR-NEW-01/02/03（P1，兼容性校验 / 双通道评定 / 开机级软警告）归 M2，与设计文档 §2.5 及用户决策 #5（21 条 P0 不含 C 组兼容性 6 条）一致。
> M0 收口动作（设计文档 §1.2 要求、归 T009）：M1 开始前应以 Gate 1（编译）、Gate 3（编辑模式单元测试，当前 0 用例）、Gate 4（PlayMode 集成）对 M0 的 5 零件闭环出正式结论。
> 决策确认（2026-12-15T15:32+08:00）：用户已拍板设计文档 §6 全部 6 条决策点（均按推荐选项采纳），M1/M2 范围据此确定；逐条内容见板块 3.3 决策记录①–⑥。

### 2.2 模块树（实现现状）

```
BuildIt VR（client/）
├── Core/                      # 装机核心规则与交互闭环（Assets/Scripts/Core）
│   ├── PartDefinition         # 零件数据定义（ScriptableObject）
│   ├── StepDefinition         # 装配步骤数据定义（ScriptableObject）
│   ├── AssemblyFlowController # 装配流程状态机（Step0..Step4 → IsFinished）
│   ├── GrabbablePart          # 零件抓取 / 释放
│   └── PartSocket             # 插槽吸附与正确性判定回调
├── Net/                       # 本地 AI 助教网络层（Assets/Scripts/Net，尚未联调）
│   ├── ServerConfig           # 后端地址 / 超时等配置
│   ├── ApiModels              # 请求 / 响应数据模型
│   └── AIChatClient           # HTTP 调用本地 FastAPI 后端
├── UI/                        # 表现层（Assets/Scripts/UI）
│   └── FlowHud                # 世界空间 Canvas HUD，订阅 flow 事件
├── Editor/                    # 编辑器工具（Assets/Scripts/Editor）
│   └── VrBuildTools           # 菜单 BuildItVR/搭建最小交互闭环（5 步），幂等重建场景交互
├── Data/                      # 数据资产（Assets/Data）
│   ├── Parts/                 # 5 个 PartDefinition：主板 / CPU / 散热器 / 内存 / 显卡
│   └── Steps/                 # 5 个 StepDefinition（Step_01_Motherboard .. Step_05_GPU）
├── Scenes/                    # 场景：Assets/Scenes/SampleScene.unity（工作台场景）
├── Art/                       # 美术与参考：Assets/_Creepy_Cat（3D SciFi Kit HD，253MB，Git LFS）、Assets/XR_Samples（XRI Starter Assets + XR Device Simulator）、Assets/resources（小写：PICO 配置目录 + 运行时资源）、Assets/Scripts/ 根目录 ~39 个参考工程脚本（归属 B / 美术参考，被场景引用）
└── Backend/                   # 本地后端：仓库 server/（仅 server.md 占位，未实现）
```

| 模块 | 功能点 | 所属任务 ID | 关联目录/程序集 | 当前状态 |
|------|--------|-------------|-----------------|----------|
| Core | PartDefinition：零件 ID / 名称 / 对应插槽等基础数据 | T002 | `Assets/Scripts/Core/PartDefinition.cs`、`Assets/Data/Parts/` | 已有（5 个资产） |
| Core | StepDefinition：步骤序号 / 目标零件 / 提示文案 | T002 | `Assets/Scripts/Core/StepDefinition.cs`、`Assets/Data/Steps/` | 已有（5 个资产） |
| Core | AssemblyFlowController：5 步顺序状态机、错误拒绝、事件广播 | T002 | `Assets/Scripts/Core/AssemblyFlowController.cs` | 已有（5 步自测通过，非正式归档） |
| Core | GrabbablePart：零件抓取 / 释放（已清除子物体嵌套 Rigidbody） | T002 | `Assets/Scripts/Core/GrabbablePart.cs` | 已有 |
| Core | PartSocket：插槽吸附、零件归位、向 flow 上报 `ReportPartPlaced(partId, correct)` | T002 | `Assets/Scripts/Core/PartSocket.cs` | 已有 |
| Core | 完整 8 步装配流程与错误检测 | T006 | `Assets/Scripts/Core/` | 未开始（当前仅 5 步最小闭环） |
| UI | FlowHud：世界空间 Canvas 标题 / 提示 / 错误文案，订阅 flow 事件 | T002 | `Assets/Scripts/UI/FlowHud.cs`、场景 `VR_HUD` (6.15, 1.95, 4.92) | 已有（自测显示正确） |
| UI | 完整 HUD / 菜单 / 引导界面 | T006 | `Assets/Scripts/UI/` | 未开始 |
| Net | ServerConfig / ApiModels / AIChatClient：本地 AI 助教 HTTP 客户端 | T006 / T008 | `Assets/Scripts/Net/` | 代码已存在，**尚未联调** |
| Net | 本地 FastAPI + Ollama qwen2.5 + 知识库 | T008 | 仓库 `server/`（当前仅 `server.md` 占位） | 未开始 |
| Editor | VrBuildTools：幂等重建 XR Interaction Setup、VR_Flow、5 StepDefinition、数据资产、5 GrabbablePart、5 PartSocket、VR_DeskCollider、VR_HUD | T002 | `Assets/Scripts/Editor/VrBuildTools.cs` | 已有（菜单 `BuildItVR/搭建最小交互闭环（5 步）`） |
| Data | 零件与步骤数据资产 | T002 | `Assets/Data/Parts/`（5）、`Assets/Data/Steps/`（5） | 已有 |
| Scene | SampleScene：B 的美术场景 + 交互闭环（XR Interaction Setup 位于 (6.15, 0, 3.25) 朝 +Z；含 XR Device Simulator；`_OriginalScene/_Walls/Wall_Simple_03_Long (1)` 已停用） | T001 / T002 | `Assets/Scenes/SampleScene.unity` | 已有（未提交 git） |
| Art | 3D SciFi Kit HD 场景美术、XRI Starter Assets、XR Device Simulator | T001 / T007 | `Assets/_Creepy_Cat/`、`Assets/XR_Samples/` | 已有基础资源；8 零件预制体与机器人等表现未开始 |
| Art | 9 个零件 / 线缆 prefab（`Assets/Prefabs/Parts/Part_{partId}.prefab`）、工作台、音效、机器人 AI 助教表现 | T007 | `Assets/Prefabs/Parts/`（规划） | 未开始 |
| Build | PICO Neo3 真机打包与回归 | T010 | `ProjectSettings/`（ARM64 / IL2CPP / API 29 / 明文 HTTP 已配置） | 未开始 |

### 2.3 架构目标结构（引自 `docs/架构设计.md`，实施归 P3-01/11/13/14 等）

**程序集（asmdef 最小集 4 个，ADR-06）**：`BuildItVR.Core`（`Assets/Scripts/Core/BuildItVR.Core.asmdef`，覆盖 `Scripts/Core/**`，引用 `Unity.XR.Interaction.Toolkit`、`Unity.InputSystem`，`autoReferenced: true`）、`BuildItVR.Net`（`Assets/Scripts/Net/BuildItVR.Net.asmdef`，仅依赖 `UnityEngine.Networking`）、`BuildItVR.Tests.EditMode` / `BuildItVR.Tests.PlayMode`（`Assets/Tests/` 下，引用 Core + TestRunner）。不为 `Scripts/Editor`、`UI/`、`Assistant/` 建 asmdef（留在 `Assembly-CSharp` / `Assembly-CSharp-Editor` 作交界面）。

**新增目录与资产约定**：`Assets/Tests/`（EditMode、PlayMode 测试）、`Assets/Prefabs/Parts/`（`Part_{partId}.prefab`）、`Assets/Data/Fallback/FallbackCatalog.asset`、`Assets/Data/ScoringConfig.asset`（新目录归属待登记，见板块 8.3 #5）。

**模块分层（自上而下，依赖方向单向）**：

| 层 | 组成 | 允许依赖 | 禁止依赖 |
|----|------|---------|----------|
| 表现层 `UI/` + `Assistant/` | `FlowHud`（扩展）· `PostReportPanel` · `ResultPanel` · `MainMenuController` · `SettingsPanel` · `AssistantBridge`（唯一跨层点，UI 目录）· `AssistantPanel` / `TypewriterText` / `StatusBadge`（C，`Scripts/Assistant/`） | Core + Net（仅 `AssistantBridge` 同时可见两层） | 不写状态（除 `RequestReset()`） |
| 旁路层 `BuildItVR.Net` | `AIChatClient`（契约对齐：latest-wins 单槽 / `tips` / `cacheHit` / `memoryMode` / `BeginNewSession` / `CancelPending`）· `ApiModels` · `ServerConfig` | 仅数据层 `ServerConfig` | **不引用 Core**、不引用 UI / Assistant |
| 交互层（与规则同程序集） | `GrabbablePart`（XRGrab）· `PartSocket`（XRSocket）· `CableConnector` · `PowerButton` | 规则层、XRI | 任何网络 API |
| 规则层 `BuildItVR.Core` | `AssemblyFlowController`（状态机）· `AssemblyRuleValidator`（纯函数）· `PostCheckService` / `PostCheckReport` · `ScoringService` · `SessionTracker` / `SessionSnapshot` · `FallbackCatalog` · `AssemblyErrorType` / `AssemblyErrorEvent` · `FeedbackRouter` + `IFeedbackSink` 实现 | 数据层、XRI、Input System | **不引用 `BuildItVR.Net`**、UI、Assistant、`UnityEngine.Networking` |
| 数据层 `Assets/Data/**` | `PartDefinition`（9）· `StepDefinition`（8）· `FallbackCatalog` · `ScoringConfig` · `ServerConfig` | 无 | 无代码依赖 |
| 后端 `server/` | FastAPI 4 端点 + KnowledgeBase / Cache / Fallback / jsonl；Ollama qwen2.5（M3）；M2 阶段 `MOCK_MODE=1` 返回固定 JSON（Mock 先行） | — | 不反向依赖客户端代码（只脚本化读取 `fallback.export.json`） |

**「AI 不参与判定」的工程化约束**：`BuildItVR.Core` 不引用 `BuildItVR.Net`（编译期即无法命名 `AIChatClient`）；`BuildItVR.Net` 不引用 Core（旁路层碰不到状态机 / socket / 分数）；唯一跨层点 `AssistantBridge` 只读 `flow.CaptureSnapshot()`（`readonly struct` 快照）并调 `AIChatClient.*`，零写回；Core 写入口 `ReportPartPlaced` / `ReportSeatConfirmed` / `ReportPartRemoved` 一律 `internal`，UI/Net 改状态只能走 `RequestReset()`；Gate 3 反射用例 `UT-ISOLATION-01` 断言 `AIChatClient` 所在程序集不引用 `BuildItVR.Core`（若 asmdef 方案失败则回退反射断言）。

---

## 3. 核心逻辑

### 3.1 关键类与职责

| 类/组件 | 职责 | 所在路径 | 依赖 | 备注 |
|---------|------|----------|------|------|
| `AssemblyFlowController` | 装机流程状态机：维护当前步骤索引，提供 `ReportPartPlaced(partId, correct)` 入口，判定正确/错序并广播流程事件 | `Assets/Scripts/Core/AssemblyFlowController.cs` | `StepDefinition`、`PartDefinition` | 场景组件 `VR_Flow`；**判定完全由规则决定，AI 不参与** |
| `GrabbablePart` | 零件抓取 / 释放行为，承载零件运行时状态 | `Assets/Scripts/Core/GrabbablePart.cs` | XRI Grab Interactable、`PartDefinition` | 工作台 `VR_Parts_Workbench` 下 5 个实例 |
| `PartSocket` | 插槽吸附判定，零件落入后回报 `AssemblyFlowController.ReportPartPlaced(partId, correct)` | `Assets/Scripts/Core/PartSocket.cs` | `GrabbablePart`、`AssemblyFlowController` | 场景 `VR_Sockets` 下 5 个实例 |
| `PartDefinition` | 零件数据（ScriptableObject）：标识、名称、插槽关联等 | `Assets/Scripts/Core/PartDefinition.cs` | — | 资产位于 `Assets/Data/Parts/`（5 个） |
| `StepDefinition` | 步骤数据（ScriptableObject）：步骤序号、目标零件、HUD 提示文案 | `Assets/Scripts/Core/StepDefinition.cs` | — | 资产位于 `Assets/Data/Steps/`（5 个） |
| `FlowHud` | 世界空间 Canvas HUD：订阅 flow 事件刷新标题 / 提示 / 错误信息 | `Assets/Scripts/UI/FlowHud.cs` | `AssemblyFlowController` | 场景对象 `VR_HUD` (6.15, 1.95, 4.92) |
| `VrBuildTools` | 编辑器菜单工具，幂等重建场景交互闭环与数据资产 | `Assets/Scripts/Editor/VrBuildTools.cs` | UnityEditor、XRI | 菜单 `BuildItVR/搭建最小交互闭环（5 步）` |
| `ServerConfig` | 本地后端地址 / 请求参数配置 | `Assets/Scripts/Net/ServerConfig.cs` | — | Android 已开启允许明文 HTTP |
| `ApiModels` | AI 助教请求 / 响应数据模型 | `Assets/Scripts/Net/ApiModels.cs` | — | 与后端契约待 T008 对齐 |
| `AIChatClient` | 调用本地 FastAPI 的 HTTP 客户端 | `Assets/Scripts/Net/AIChatClient.cs` | `ServerConfig`、`ApiModels`、UnityWebRequest | **尚未联调**，不参与装配判定 |
| `AssemblyRuleValidator` + `PlacementContext` | 规划（Phase 3 实现，P3-04）：纯静态判定引擎，`PlacementContext` → `Verdict{Accept \| Reject(errorType, messageKey)}`，6 步流水线 + late-fill 分支 | `Assets/Scripts/Core/AssemblyRuleValidator.cs`（规划） | `Enums`、`ToleranceDefaults`、`AssemblyErrorType` | Core 唯一判定入口；入参不含 Transform，角度/距离由 `PartSocket` 算好传入 |
| `AssemblyErrorType` / `AssemblyErrorEvent` | 规划（P3-03）：错误枚举（wire 串 + 兜底 key + 是否计分）+ 错误事件 | `Core/AssemblyErrorType.cs`、`Core/AssemblyErrorEvent.cs`（规划） | — | Core 唯一对外错误契约，字段 `{stepIndex, errorType, partId, socketId, timestampMs}`（P3-03 验收另要求含 `countsAsError`）；见 ADR-02 |
| `PostCheckService` / `PostCheckReport` | 规划（P3-07）：开机全量校验（前 7 步 + 接线）→ `{Passed, Errors[], Warnings[]}` | `Core/PostCheckService.cs`、`Core/PostCheckReport.cs`（规划） | `AssemblyFlowController`、`CableConnector` | 纯函数 `Check(flow)`，EditMode 可测；缺件/缺线拒绝开机并定位，软警告不阻断（P1） |
| `ScoringService` | 规划（P3-07）：按设计 §4.5 公式评分 + `PlayerPrefs` 存最佳 | `Core/ScoringService.cs`（规划） | `SessionTracker`、`ScoringConfig` | 纯静态，EditMode 可测 |
| `CableConnector` / `PowerButton` | 规划（P3-07）：线缆两端聚合（24pin / 8pin 各自两端 socket 与 latch）；电源键触发 `RequestPowerOn()` → POST | `Core/CableConnector.cs`、`Core/PowerButton.cs`（规划） | `PartSocket`、`AssemblyFlowController` | 第 7 步 `minSeats=5`；第 8 步 `socketId = power_button` |
| `SessionSnapshot` / `SessionTracker` | 规划（P3-06）：只读会话快照（`StepIndex` 1 基、`InstalledParts`、`FilledSockets`、`LastErrorType`、`ErrorCount`、`HintCount`、`ElapsedSec`、`MemoryMode`、`SessionId`）+ 计数 / 计时 / 去重 | `Core/SessionSnapshot.cs`、`Core/SessionTracker.cs`（规划） | `AssemblyFlowController` | `readonly struct` + 数组拷贝；Net / `AssistantBridge` 每次现取，无缓存态 |
| `FallbackCatalog` | 规划（P3-09）：兜底文案（9 条 errorTexts / 8 条 stepHints / ≥3 离线话术 / 结算模板）+ 导出 `fallback.export.json` 与 `.sha256` | `Core/FallbackCatalog.cs`、`Assets/Data/Fallback/FallbackCatalog.asset`、`Editor/FallbackExporter.cs`（规划） | — | 0ms 本地兜底，不依赖网络 |
| `FeedbackRouter` / `IFeedbackSink` | 规划（P3-08）：反馈分发，`HapticFeedbackSink` / `FlashFeedbackSink` / `NullFeedbackSink` | `Core/FeedbackRouter.cs`、`Core/IFeedbackSink.cs` 等（规划） | `AssemblyFlowController` 事件 | 无音频资源时也可编译可 Play；抓 / 吸附 / 确认 / 拒绝 / POST 各有回调 |
| `ToleranceDefaults` / `Enums` | 规划（P3-02）：8 类默认容差表（PRD §7.2 值）+ 枚举 `PartClass` / `SeatConfirmKind` / `StepKind` / `FlowPhase` + 数据扩展字段（`FormerlySerializedAs` 保旧资产） | `Core/ToleranceDefaults.cs`、`Core/Enums.cs`、`PartDefinition.cs`、`StepDefinition.cs`（规划） | — | 旧 5+5 资产加载不报错不丢值 |
| `AssistantBridge` | 规划（P3-18）：唯一跨层点，读 `flow.CaptureSnapshot()` → 调 `AIChatClient.*` → 抛 `AiAppended` / `LocalLine` 事件 | `Assets/Scripts/UI/AssistantBridge.cs`（规划） | Core、Net | 在 `Assembly-CSharp`，同时可见两层，**零写回** |
| `PostReportPanel` / `MainMenuController` / `ResultPanel` / `SettingsPanel` / `AssistantPanel` | 规划（P3-12/18/20）：POST 报告面板、主菜单、结算页、设置页、AI 面板（打字机 + 状态角标） | `Assets/Scripts/UI/`、`Assets/Scripts/Assistant/`（规划） | Core、Net（`Assistant` 仅经 `AssistantBridge`） | 后端断开时本地兜底照常显示 |

### 3.2 状态机与数据流

**当前实现（M0，5 步最小闭环，已自测）**：

```
Step0（主板） --放置正确--> Step1（CPU） --放置正确--> Step2（散热器） --放置正确--> Step3（内存） --放置正确--> Step4（显卡） --放置正确--> IsFinished
     |                        |                          |                          |                          |
     └── 错序/错件 ───────────┴──────────────────────────┴──────────────────────────┴────→ 拒绝（保持当前步）+ 上报错误事件 → HUD 错误提示
```

**目标状态机（M1，8 步；架构 §5.1，`stepIndex` 对外统一 1 基，`steps[]` 数组顺序为唯一真相，`CurrentIndex` 0 基仅 `FlowHud` 兼容用）**：

```
Idle --GoToStep(1)--> Running(stepNo 1..7；seat 达成 minRequiredSeats 且 seatConfirm 满足 → Advance) --第 7 步达成--> PostChecking
       ▲                       │ 拆除已确认 seat → Rollback(stepNo-1)                                        │ RequestPowerOn()
       │                       └────────────── 拒绝/错序不改变 stepNo，只发 ErrorRaised ────────────────────┤
   RequestReset()                                                                                           ├─ Passed=true  → Finished（AllStepsCompleted → 演出 / 结算）
       └────────────────────────────────────────────────────────────────────────────────────────────────── └─ Passed=false → 回 Running(stepNo=8) + 报告 + errorCount+1
```

- 8 步顺序（架构 §4.3 `StepCfg[]` 基线）：1 主板 → 2 CPU（Lever 确认）→ 3 散热器 → 4 内存（MultiPlace，`socket_ram_a2` / `socket_ram_b2`，`minSeats=1` 允许只装 1 条，Snap 确认）→ 5 M.2 SSD（PressDown 30°→0°）→ 6 显卡（Latch）→ 7 电源 + 24pin / 8pin 接线（Cable，`minSeats=5`，线缆两端聚合判定）→ 8 开机自检 POST（`power_button`）。
- `Error` **不是状态**：错误只是一次 `ErrorRaised` 事件 + 计数，`CurrentStepNo` 不变；仅有的状态读接口为 `CurrentStepNo` 与 `Phase{Idle,Running,PostChecking,Finished}`，`IsFinished` 保留为 `Phase==Finished` 的语法糖。
- **late-fill**：第 4 步推进后再把第 2 条内存插入空 socket → 接受、写 `SeatState`、不推进、不报错、发 `PartInstalled` 并更新 `memoryMode`（待确认 #4 推荐项）。
- **统一判定入口**：`PartSocket` 只负责几何与 XRI 事件，所有「该不该接受」都调 `AssemblyRuleValidator.Validate(in PlacementContext)` → `Verdict{Accept | Reject(errorType, messageKey)}`。

数据流说明（现状 + 目标）：`StepDefinition` / `PartDefinition`（ScriptableObject；M1 由 VrBuildTools 按 `StepCfg[]` / `PartCfg[]` 生成）→ 运行时玩家用 XRI 抓取 `GrabbablePart` → 靠近 `PartSocket` 后由插槽判定落位并调用 `AssemblyFlowController` 上报（M0：`ReportPartPlaced(partId, correct)`；M1：`internal` 的 `ReportPartPlaced(socketId, partId)` / `ReportSeatConfirmed` / `ReportPartRemoved`）→ 状态机经 `AssemblyRuleValidator` 判定：正确则推进并广播 `StepChanged`，错误则拒绝并广播 `ErrorRaised` → `FlowHud` 订阅事件更新标题 / 提示 / 错误文案。`Net` 层（`AIChatClient`）为旁路链路：通过 `AssistantBridge` 读 `SessionSnapshot` / `AssemblyErrorEvent` 生成讲解，**不写入任何装配判定结果，零写回**。

### 3.3 重要决策记录

| 日期 | 决策 | 理由 | 影响范围 |
|------|------|------|----------|
| 2026-12-15 | 清除零件子物体上的嵌套 Rigidbody，仅保留根节点 Rigidbody | 嵌套刚体导致 5 个零件在 Play 模式穿桌掉落 | `GrabbablePart` 预制体结构、`VrBuildTools`、场景 `VR_Parts_Workbench` |
| 2026-12-15 | 停用隔断墙 `_OriginalScene/_Walls/Wall_Simple_03_Long (1)` | 原 B 场景隔断墙穿过工作台，影响玩家视线与交互 | `Assets/Scenes/SampleScene.unity` |
| 2026-12-15 | AI 绝不参与装配判定（PRD §1.3） | 规则确定性、可测性、离线可用；避免模型幻觉误判正误 | `AssemblyFlowController`、`Net/AIChatClient`、T006/T008 |
| 2026-12-15 | 规则判定与 AI 讲解分离：Core 只认 `PartSocket` 上报结果，Net 只做旁路问答 | 单一判定源，便于六级门禁逐关验证 | `Core/` 与 `Net/` 模块边界 |
| 2026-12-15 | 删除 `Assets/Materials/Floor_Fallback.mat`（临时兜底材质） | 已被 B 的美术资源替代，避免冗余资产 | `Assets/Materials/`（git 中删除，未提交） |
| 2026-12-15 | 微信小游戏优化师跳过 | 目标平台为 PICO Neo3（Android / API 29），不含微信小游戏，平台专项验收不适用 | 全流程任务范围、T009 验收标准 |
| 2026-12-15 | 决策①：本轮 Phase 3 / T006 将「8 步补全（M.2 SSD + 电源 24pin/8pin 接线 + 开机自检 POST）」列为 P0 必达（用户 15:32 拍板，采纳设计文档 §6 #1 推荐项） | PRD §11 验收明文要求「完整走通 8 步装机 → 开机演出 → 结算 → 重玩」；缺 3 步则 30 条用例中 10 条以上无法执行 | T005 架构范围、T006（M1 必达）、T009 用例范围、T010 真机演示 |
| 2026-12-15 | 决策②：内存建模采用 1 个 `PartDefinition`（复用 `Part_ram`）+ 2 个命名 socket（A2/B2），允许只装 1 条（用户 15:32 拍板，采纳设计文档 §6 #2 推荐项） | 与 `测试用例清单` #24–#26（可只装 1 条、双通道加分）一致；数据不重复、复用现有资产；避免「2 个实例谁算第一根」的排序与评分歧义 | `PartDefinition` 数据方案、场景 `VR_Sockets` 内存槽、FR-NEW-02 双通道评定（T005/T006/T007） |
| 2026-12-15 | 决策③：挑战模式 FR-14（P1）本轮砍掉（用户 15:32 拍板，采纳设计文档 §6 #3 推荐项） | PRD R7 明示「W4 功能冻结；P1 功能可整体砍掉不影响 P0」；挑战模式不带来新的判定规则，随时可加 | T006/T007 范围（不实现 5 分钟倒计时、无高亮、错误扣时），排期让位于离线降级验证；若复活须重新确认验收标准 |
| 2026-12-15 | 决策④：容差冲突以 PRD §7.2 表格为准（主板 5cm，其它按表格）（用户 15:32 拍板，采纳设计文档 §6 #4 推荐项） | PRD §7.2 自带设计注释「宁可让玩家轻易成功」，符合教学产品取向；且 §7.2 是统一参数表，可被 FR-04/08 直接消费；消除 PRD §4.2 步 1「±3cm」的内部冲突 | `PartSocket` / 方向与位置判定参数单一来源、T006 判定阈值、T007 美术摆放对齐 |
| 2026-12-15 | 决策⑤：`测试用例清单` 30 条兼容校验用例切分为 21 条 P0（A 组顺序依赖、B 组类型、D 组方向姿态、F 组开机条件 + #23 正确路径）/ 9 条 P1（C 组兼容性 6 条、E 组双通道 3 条）（用户 15:32 拍板，采纳设计文档 §6 #5 推荐项） | P0 子集正好对应 PRD FR-09 / FR-11 四类错误与开机条件；P1 子集需 FR-NEW-01/02 支撑，属增强；30 条全压 P0 会把 M1 扩成兼容性矩阵工程 | T009 Gate 测试范围、M1 退出标准（21 条 P0 全过）、FR-NEW-01/02 排期（P1） |
| 2026-12-15 | 决策⑥：M2 阶段 AI 面板与结算评语先用客户端 Mock Server 打通 UI / 降级链路，M3 换真模型（用户 15:32 拍板，采纳设计文档 §6 #6 推荐项） | PRD §10.5 协作约束 1 要求 Mock 先行、契约冻结后只加字段；先打通 UI 才能在真机冒烟，避免风险堆到最后一周（PRD R12） | T006 后半（AI 面板 UI 与 0ms 本地兜底）、T008（真后端 M3 接入）、`Net/ApiModels` 契约先行冻结 |
| 2026-12-15 | ADR-01：`stepIndex` 对外统一 **1 基**；唯一真相是 `steps[]` 数组顺序（0 基 `CurrentIndex` 仅 `FlowHud` 兼容用）（`docs/架构设计.md` §3） | 消除 PRD / 策划 / 代码间 0 基与 1 基混用；增删步骤只改数组顺序，不引入编号字段 | Core 全部 `stepIndex` 语义、UI、测试用例，P3-06 |
| 2026-12-15 | ADR-02：判定 / 讲解边界——`AssemblyErrorType` 枚举 + `AssemblyErrorEvent{stepIndex, errorType, partId, socketId, timestampMs}` 为 Core 唯一对外错误契约；建议新增 `misaligned`（位置超容差）且 `CountsAsError=false` 不计分（待确认 #2） | 单一错误词表可测、可写兜底文案；AI 只消费事件不回写；`misaligned` 不污染 4 类错误计分口径 | `Core/AssemblyErrorType.cs` / `AssemblyErrorEvent.cs`、`FallbackCatalog`、`AIChatClient` / `AssistantBridge`、Gate 3 用例，P3-03 |
| 2026-12-15 | ADR-03：零件接入方式——`VrBuildTools` 只装配结构；prefab 查找优先级 `Assets/Prefabs/Parts/Part_{partId}.prefab` → 现有 resources prefab → 灰盒（缺 prefab 时 `LogWarning` 降级） | 结构与美术解耦：B 可独立产出 prefab，缺美术资产时编辑器仍能幂等搭出 8 步骨架 | `Editor/VrBuildTools.cs`、B 的 9 个 prefab 交付（P3-11 / P3-15） |
| 2026-12-15 | ADR-04：数据驱动——8 步全部由 SO 描述，代码不含任何「第 N 步是什么」 | 配置与逻辑分离，调整步骤/顺序不改代码，便于测试与教学变体 | `StepDefinition` / `PartDefinition` 扩展字段、`StepCfg[]`、P3-02 / P3-10 |
| 2026-12-15 | ADR-05：资源目录**不动**——除 `Assets/resources` → `Assets/Resources`（D-001）外零迁移 | 避免大范围移动资产导致 GUID / 引用断裂与 git 噪音 | 资产目录策略、P3-23 |
| 2026-12-15 | ADR-06：引入 asmdef 最小集（`BuildItVR.Core` / `BuildItVR.Net` / 测试 ×2），让「AI 不参与判定」成为**编译期约束**（若 asmdef 方案失败则回退反射断言 `UT-ISOLATION-01`） | 用编译期依赖方向固化模块边界，比口头约定可验证 | 程序集结构、依赖方向硬规则、P3-01 |
| 2026-12-15 | ADR-07：命名统一——`partId` / `socketId` 沿用现有资产值（`motherboard`、`socket_mobo`、`socket_ram_a2` / `socket_ram_b2` 等），PRD 写法（`mb`、`socket_pcie`）登记为别名 | 不翻新旧资产与场景引用，契约文本以别名表衔接 PRD 与资产 | 数据资产、接口契约（`ApiModels`）、测试用例命名 |
| 2026-12-15 | ADR-08：交互原语收敛——只有 3 个原语：Grab / SocketSelect / SeatConfirm | 避免多种交互路径并行导致判定分叉与状态漏复位 | `GrabbablePart` / `PartSocket` / `CableConnector` / `PowerButton`，P3-05 |
| 2026-12-15 | ADR-09：触发半径与位置容差**分离**——触发半径只决定是否显示吸附预览，位置容差取 PRD §7.2 值决定是否接受 | 手感参数与判定参数解耦：调手感不改变判定口径，容差仍单源于 PRD §7.2（决策④） | `PartSocket`、P3-05、T007 美术摆放 |
| 2026-12-15 | 架构决策 #1 拍板：gltfast 缺失选 **B——弃用 `Assets/resources/*.glb`**，零件外观以 `_Creepy_Cat` 的 fbx / 已导入 mesh 或自制为准，glb 仅作历史资产（用户 15:41 拍板） | 实测 `com.unity.cloud.gltfast` 6.14.1 未安装（manifest / packages-lock / PackageCache 均无）；B 零新增包依赖、D-001 改动面更小（架构 §9 #1 推荐项） | T007 建模路线（9 个 prefab 用 fbx 或自制）、D-001 修复范围、板块 6 依赖清单 |
| 2026-12-15 | 架构决策 #2 拍板：**接受新增 `misaligned`（位置超容差）**，`CountsAsError=false`（不计分），写入 `errorType` 词表与兜底文案（用户 15:41 拍板） | 可区分「对准失败」与「插错槽」且不污染 4 类错误计分口径；V-ERR-09 要求吸附失败必有反馈（架构 §9 #2 推荐项） | `AssemblyErrorType` / `AssemblyErrorEvent`、`FallbackCatalog` 文案表、T006 判定与 HUD、T009 用例 |
| 2026-12-15 | 架构决策 #3 拍板：**FR-38 口径——超时不重试，仅连接类错误（立即失败）重试 1 次**（用户 15:41 拍板） | 超时后重试总耗时 6s，破坏 p95 ≤3s 与「3s 内失败」验收；现有 `AIChatClient` 即此行为（架构 §9 #3 推荐项） | `AIChatClient`（T006）、V-DEG-03 与 FR-38 验收口径（T009）、后端契约说明（T008） |
| 2026-12-15 | 架构决策 #4 拍板：**内存 late-fill 接受**——第 4 步只装 1 条推进后再插第 2 条不报错、不改 stepNo、只更新 `memoryMode`（用户 15:41 拍板） | 与决策②「允许只装 1 条」一致；否则「多装一根」这个正确动作会被判错，FR-NEW-02 双通道评定也无从触发（架构 §9 #4 推荐项） | `AssemblyFlowController` / `AssemblyRuleValidator` late-fill 分支（T006）、`PostCheckService` 的 `memoryMode` 评定（T006/T008） |
| 2026-12-15 | 架构决策 #5 拍板：**三个新目录补登《资源与目录规范》**——`Assets/Tests/`（A 客户端测试，含 EditMode/PlayMode）、`Assets/Prefabs/Parts/`（B 零件 prefab，`Part_{partId}.prefab`）、`Assets/Data/Fallback/`（A 兜底文案唯一真相源）（用户 15:41 拍板） | 三目录未列入规范 §3/§5，不登记则有越界改动与归属争议风险（架构 §9 #5 推荐项） | `docs/资源与目录规范.md` v1.1（2026-12-15 已补登）、T006/T007 目录使用 |
| 2026-12-15 | P3-00 基线提交授权：将当前工程未提交改动提交到分支 `mhy` 作干净基线；仓库根 `unity_exported_resources/` 与 `unity_exported_resources.zip` 加入 `.gitignore` 不入库（用户 15:41 授权，由 unity-client-dev 执行，工程交接成员不执行 git 操作） | 架构 §8.1 P3-00 要求 `git status` 干净 + Gate 1 重跑，M0 基线才可追溯（对应 L-03） | 仓库基线与 `.gitignore`、T006 P3-00 / P3-01 起手、L-03 状态 |

---

## 4. 完成进度

| 指标 | 数值 |
|------|------|
| 总体进度 | 40%（Phase 0 预检、Phase 1 策划 `docs/设计-功能清单与验收标准.md` 457 行 / FR 40 条 P0 28 P1 11 P2 1、Phase 2 架构 `docs/架构设计.md` 837 行 / ADR-01~09 / P3-00~P3-24 均完成；M0 5 零件闭环仅编辑器 Play 自测，未经六级门禁正式归档；Phase 3 待启动） |
| 已完成任务数 | 5 / 10（T001–T005 已完成） |
| 当前阶段 | Phase 3 并行开发（Wave 0 待启动：P3-00 基线提交 → P3-01 asmdef + Gate 1） |
| 当前里程碑 | M1 8 步规则闭环（架构已就绪，待开发） |
| 阻塞项 | 无（5 条架构待确认已于 2026-12-15T15:41+08:00 由用户全部按推荐选项拍板；P3-00 基线提交已授权） |
| 下一步任务 ID | T006（首步 P3-00 / P3-01；并行 T007、T008） |

---

## 5. 测试结果

### 5.1 六级门禁状态

| 关卡 | 名称 | 状态 | 执行时间 | 证据路径 | 备注 |
|------|------|------|----------|----------|------|
| Gate 1 | 编译门禁 | 未测 | — | — | 上期会话 Play 模式可进入、重开场景 Console 0 错误 0 警告，但非正式门禁归档 |
| Gate 2 | 静态检查 | 未测 | — | — | 未执行 |
| Gate 3 | 编辑模式单元测试 | 未测 | — | — | 未执行；当前无单元测试用例 |
| Gate 4 | PlayMode 集成测试 | 未测 | — | — | 上期仅人工 Play 模式自测（5 零件最小闭环），未按门禁正式归档 |
| Gate 5 | 构建与真机回归 | 未测 | — | — | 未开始；PICO Neo3 真机打包归 T010 |
| Gate 6 | 验收签字 | 未测 | — | — | 未开始 |

> 每个关卡出结果（含失败与回归）必须立即更新本表，不得等全部关卡结束再汇总。
> 微信小游戏平台专项验收：**不适用**（目标平台非微信小游戏，优化师已判定跳过）。

**上期自测记录（2026-12-15 之前会话，非正式归档，仅作参考）**——验证范围限「5 零件最小闭环 + 编辑器 Play 模式」：
- 5 个零件在 Play 模式稳定停在工作台，不再穿桌（已清除子物体嵌套 Rigidbody）；
- 状态机 5 步推进正确、错序被拒绝、HUD 标题/提示/错误更新正确；
- 玩家视角截图：HUD 居中、机箱三风扇朝玩家、主板在左、cpu/cooler/ram/gpu 在右侧 2×2；
- 重开场景 Console 0 错误 0 警告。

### 5.2 未关闭缺陷

| 缺陷 ID | 等级 | 描述 | 状态 | 责任人 | 关联任务 |
|---------|------|------|------|--------|----------|
| D-001 | 一般 | `Assets/resources` 目录名为小写（PICO 配置目录 + 运行时资源），`Resources.Load` 在打包后可能加载失败 | 待修 | 待指派 | T006 / T010 |
| D-002 | 严重 | `Packages/manifest.json` 中 PICO SDK / unity-mcp / livepreview 使用本机 `file:D:/...` 绝对路径，组员 clone 后无法解析（PRD R14） | 待修 | 待指派 | T005（架构兼容策略） |

### 5.3 测试报告索引

| 报告 | 路径 | 日期 | 结论 |
|------|------|------|------|
| （暂无正式测试报告） | — | — | — |

> 上期 Play 模式自测无独立报告文件归档；T009 启动后按 Gate 1–6 逐关补齐报告并回填本表。

---

## 6. 环境依赖与 MCP 配置

| 项目 | 值 |
|------|----|
| Unity 版本要求 | Unity 2022.3.62f3c1（中国版）；URP 14.0.12 |
| 依赖包（Package Manager） | `com.unity.xr.picoxr` 2.5.0（`file:` 本地绝对路径 `D:/universe/unity_project/PICO-Unity-Integration-SDK-release_2.5.0`）、`com.unity.render-pipelines.universal` 14.0.12、XRI 2.6.4 / Input System 1.14.0（当前为 PICO SDK 传递依赖；架构 §7.3 要求写入 manifest 直接依赖，归 P3-23）、Newtonsoft Json 3.2.1（传递依赖，本轮不显式引入）、`com.coplaydev.unity-mcp`（`file:` 本地路径，开发期工具，MCP 服务本体，需保留）、`com.unity.pico.livepreview`（`file:` 本地路径，开发期工具，评估后可删）；**`com.unity.cloud.gltfast` 6.14.1 实测未安装**（`manifest.json` / `packages-lock.json` / `Library/PackageCache` 均无；PRD 称已装与事实不符，见 §9 #1；用户 15:41 拍板：不补装，弃用 `resources/*.glb`） |
| MCP 实现 | com.coplaydev.unity-mcp（Unity 编辑器内 uvicorn 服务） |
| MCP 地址类型 | HTTP JSON-RPC / SSE |
| MCP 地址或命令 | `http://127.0.0.1:8080/mcp`（**每次开工重新向用户确认**） |
| 目标平台 SDK | PICO Unity Integration SDK 2.5.0（Android 10 / API 29，ARM64 / IL2CPP / 允许明文 HTTP）；配套本地后端 Windows（FastAPI + Ollama qwen2.5） |
| 已知环境差异 | 当前仅单机环境（`maoheng yu-PC / win32`，Git Bash）；`Packages/manifest.json` 中 3 个 `file:` 依赖指向本机 `D:/universe/unity_project/...`，换机需重新映射本地路径（架构 §7.1 定**方案 A：三人统一本机路径**，交接卡见下表下方）；`Assets/_Creepy_Cat`（253MB）走 Git LFS，新设备须先 `git lfs pull`；编辑器 XR Device Simulator 与 PICO 真机输入差异见架构 §7.5（抓取/吸附/确认手感需 T010 真机回归） |
| 架构治理结论（`docs/架构设计.md` §7，落地归 P3-23） | ① R14 / D-002 → §7.1 **方案 A**（统一本地路径 + 交接卡）；`com.unity.pico.livepreview` 确认无人使用后可删（一次提交），`com.coplaydev.unity-mcp` 是 MCP 服务本体必须保留；② R15 版本锁定 → `com.unity.xr.interaction.toolkit` 2.6.4、`com.unity.inputsystem` 1.14.0 写入 manifest 直接依赖；Newtonsoft 3.2.1 本轮不显式引入（4 个 DTO 平坦，`JsonUtility` 足够，若 M2 后出现字典/嵌套数组再引入）；③ D-001 → `git mv client/Assets/resources client/Assets/Resources`（Windows 大小写不敏感，须显式 rename 并 `git status` 确认；GUID 不变），单独一次提交，4 步回归（Gate 1 / `Resources.Load` 可取 / PICO 设置可读 / 真机冷启动归 T010），任一步失败即 revert 改为显式引用资产；④ gltfast 缺失 → §9 #1 建议 B 弃用 `resources/*.glb`（待用户确认） |
| gltfast 处理结论（2026-12-15T15:41+08:00 用户已拍板） | 不补装 `com.unity.cloud.gltfast`；`Assets/resources/*.glb`（10 个）**弃用**，仅作历史资产；零件外观以 `_Creepy_Cat` 的 fbx / 已导入 mesh 或自制为准（T007 起手即按此，零新增包依赖） |
| 导出包不入库（P3-00） | 仓库根 `unity_exported_resources/` 与 `unity_exported_resources.zip` 加入 `.gitignore`，不提交入库；由 unity-client-dev 在 P3-00 基线提交中一并处理 |
| 微信小游戏优化师介入状态 | 跳过（目标平台 PICO Neo3 Android，不含微信小游戏） |

**交接卡（复制即用，架构 §7.1 方案 A，归 P3-23 落地）**

```
本工程 client/Packages/manifest.json 含 3 个 file: 本地依赖，克隆后先确认以下目录存在，
否则 Unity 打开会报「An error occurred while resolving packages」：
1) com.unity.xr.picoxr 2.5.0         → D:/universe/unity_project/PICO-Unity-Integration-SDK-release_2.5.0
2) com.unity.pico.livepreview 1.0.5  → D:/universe/unity_project/Unity Live Preview Plugin-1.0.5-20250211
3) com.coplaydev.unity-mcp（MCP 本体）→ D:/universe/unity_project/unity-mcp-beta/MCPForUnity
- 方案 A：三人统一本机路径（目录名与位置保持不变）。
- 若只做美术 / 后端、不需要 MCP：可临时删掉 unity-mcp 那一行再打开 Unity，但不要提交该修改。
- 另需先执行 git lfs pull（Assets/_Creepy_Cat 253MB 走 Git LFS）。
```

---

## 7. 接力日志

> 只追加，不覆盖历史记录。

| 时间 | 设备标识 | OS | Unity 版本 | MCP 地址 | 变更摘要 | 待办事项 |
|------|----------|----|-----------|----------|----------|----------|
| 2026-12-15T15:23+08:00 | maoheng yu-PC / win32 | Windows（Git Bash） | 2022.3.62f3c1 | `http://127.0.0.1:8080/mcp` | 初始化工程根目录 `PROJECT_STRUCTURE.md`（0–9 全板块）；登记既有产出：Core 5 脚本、Net 3 脚本、UI 1 脚本、Editor 1 脚本、Data 5+5 资产、SampleScene 交互闭环、美术 `_Creepy_Cat` 与 `XR_Samples` | 等待用户确认 Phase 0 预检结论 → 启动 Phase 1 需求与策划（T004）；修复 D-001（`resources` 小写）、D-002（manifest 绝对路径）；提交当前未提交改动（见第 8 板块） |
| 2026-12-15T15:26+08:00 | maoheng yu-PC / win32 | Windows（Git Bash） | 2022.3.62f3c1 | `http://127.0.0.1:8080/mcp` | Phase 0 预检通过并经用户确认（确认时间 2026-12-15T15:24+08:00），PROJECT_STRUCTURE.md 初始化完成、T003 转已完成 | Phase 1 需求与策划（T004） |
| 2026-12-15T15:30+08:00 | maoheng yu-PC / win32 | Windows（Git Bash） | 2022.3.62f3c1 | `http://127.0.0.1:8080/mcp` | Phase 1 需求与策划完成：unity-game-designer（计周全）产出 `docs/设计-功能清单与验收标准.md`（464 行：里程碑 M0–M4、FR P0 42 项 + FR-NEW-01~04、验收标准 V-*、6 条待拍板决策点）；T004 转已完成（4/10，进度 30%）；板块 2 追加策划里程碑基线与设计文档链接 | Phase 2 架构设计（T005），需先取得用户对 6 条决策点的拍板；D-001/D-002、L-01～L-03 与未提交改动清单仍待处置 |
| 2026-12-15T15:32+08:00 | maoheng yu-PC / win32 | Windows（Git Bash） | 2022.3.62f3c1 | `http://127.0.0.1:8080/mcp` | Phase 1 决策点用户拍板：6 条全部按推荐选项采纳（①8 步补全列 P0 ②内存 1 PartDefinition + 2 socket ③砍 FR-14 ④容差以 PRD §7.2 为准（主板 5cm）⑤30 条切 21 P0 / 9 P1 ⑥M2 用 Mock Server 打通 AI 面板）；板块 3.3 追加决策①–⑥，T006 范围补充 M1 口径，板块 4 阻塞项清零，板块 8 决策行关闭 | Phase 2 架构设计（T005）按已拍板范围启动；D-001/D-002、L-01～L-03 与未提交改动清单仍待主理人处置 |
| 2026-12-15T15:38+08:00 | maoheng yu-PC / win32 | Windows（Git Bash） | 2022.3.62f3c1 | `http://127.0.0.1:8080/mcp` | Phase 2 架构设计完成：unity-architect（贺宏图）产出 `docs/架构设计.md`（837 行：§1 现状评估、§2 架构总览与模块边界、§3 ADR-01~09、§4 数据模型、§5 核心运行时、§6 AI 旁路与网络层、§7 兼容性与工程治理、§8 子任务 P3-00~P3-24、§9 风险与 5 条待确认）；T005 转已完成（5/10，进度 40%）；板块 2.3 追加架构目标结构、板块 3 更新 8 步状态机与 ADR 摘要、板块 6 补架构治理结论与交接卡、板块 8.3 登记 5 条待确认；T007 prefab 数更正为 9 | Phase 3 并行开发（T006 / T007 / T008，按 P3-00~P3-24 波次）；5 条架构待确认问题待用户拍板（gltfast 缺失、misaligned、超时重试、内存 late-fill、新目录登记）；D-001/D-002、L-01～L-03 与未提交改动清单待处置 |
| 2026-12-15T15:42+08:00 | maoheng yu-PC / win32 | Windows（Git Bash） | 2022.3.62f3c1 | `http://127.0.0.1:8080/mcp` | Phase 2 待确认项用户拍板（15:41）：5 条全部按推荐采纳（#1 gltfast 选 B 弃用 glb #2 接受 misaligned 不计分 #3 超时不重试仅连接类重试 1 次 #4 内存 late-fill 接受 #5 三新目录补登规范）+ P3-00 基线提交授权（导出包入 .gitignore）；板块 3.3 追加 5 条决策 + P3-00 授权，板块 6 补 gltfast 结论与导出包不入库，板块 8.3 五行关闭、L-03 转处理中，`docs/资源与目录规范.md` 升 v1.1 补登三目录 | Phase 3 Wave 0：P3-00 基线提交 → P3-01 asmdef + Gate 1（由 unity-client-dev 执行）；T006/T007/T008 并行待启动 |

---

## 8. 已知问题与风险

### 8.1 遗留待修项（L 系列）

| 问题/风险 | 影响 | 应对方案 | 状态 |
|-----------|------|----------|------|
| L-01：`Assets/resources` 目录名为小写 | `Resources.Load` 大小写敏感，打包后可能加载失败（PICO 配置目录与运行时资源依赖） | 评估改为 `Resources/` 并同步 `.meta` 与引用；或改为显式引用资产；纳入 T006 修复并回归 | 待修 |
| L-02：`Packages/manifest.json` 使用本机绝对路径（PRD R14） | 组员/换机 clone 后无法解析 3 个 `file:` 依赖，工程打不开 | Phase 2（T005）制定兼容策略：改为相对路径 / 内嵌包 / 文档化本地路径映射；写入接力清单 | 待修 |
| L-03：当前未提交改动清单（分支 `mhy`，基线 `94c45aa`） | 资产与场景改动仅存在于本机，换机即丢失 | 由主理人安排提交：`Assets/Scenes/SampleScene.unity`（改）、`Assets/_Creepy_Cat/`（新增）、`Assets/XR_Samples/`（新增）、`Assets/Data/`（新增）、`Assets/Scripts/Editor/`（新增）、`Assets/Scripts/UI/`（新增）、`Assets/Materials/Floor_Fallback.mat`（删除）、`ProjectSettings/ShaderGraphSettings.asset`（改）；另仓库根有未跟踪 `unity_exported_resources/` 与 `unity_exported_resources.zip` | 处理中（2026-12-15T15:41+08:00 用户授权 P3-00 基线提交，由 unity-client-dev 执行；导出包与 zip 加 `.gitignore` 不入库；工程交接成员不执行 git 操作） |

### 8.2 风险

| 问题/风险 | 影响 | 应对方案 | 状态 |
|-----------|------|----------|------|
| 5 零件最小闭环仅有 Play 模式人工自测，未按六级门禁归档 | 结论不可追溯，回归风险高 | T009 逐关补齐 Gate 1–6 与报告 | 待处理 |
| `Net` 层未联调，`server/` 仅占位 | AI 助教链路不可用，`ApiModels` 契约可能漂移 | T008 落地后端后与 T006 联调对齐契约 | 待处理 |
| PICO Neo3 真机环境（Android 10 / API 29 / 6DoF 双手柄）与编辑器 XR Device Simulator 行为差异 | 模拟器通过但真机交互（抓取距离、手柄输入）可能不一致 | T010 真机回归；交互参数留出可调项 | 待处理 |
| `_Creepy_Cat` 253MB 走 Git LFS | 新设备未 `git lfs pull` 会缺美术资源 | 交接清单强制注明 `git lfs pull` | 已记录 |
| 目标平台为 PICO Neo3，无微信小游戏 | 微信小游戏优化师成果不可用 | 保持跳过判定；若目标平台变更须重新确认并重估验收标准 | 已记录 |
| 策划决策点 6 条待用户拍板（设计文档 §6，2026-12-15 登记）：①8 步补全（SSD/电源接线/POST）列本轮 P0；②内存 1 个 PartDefinition + 2 个 socket（允许只装 1 条）；③挑战模式 FR-14 本轮砍掉；④容差以 PRD §7.2（主板 5cm）为准；⑤`测试用例清单` 30 条切 21 P0 / 9 P1；⑥M2 用 Mock Server 打通 AI 面板，M3 切真模型 | Phase 2 架构设计（T005）的范围、数据方案与验收边界取决于这 6 条结论；未拍板前 T005 只能按「推荐选项」预设 | 请用户逐条拍板；拍板结果回填设计文档与本文件板块 2/4，并作为 T005 输入 | 已关闭（2026-12-15T15:32+08:00 用户全部按推荐选项采纳：①8 步补全列 P0 ②内存 1 PartDefinition + 2 socket ③砍 FR-14 ④容差以 PRD §7.2 为准（主板 5cm）⑤30 条切 21 P0 / 9 P1 ⑥M2 用 Mock Server 打通 AI 面板；结论已写入板块 3.3 决策记录①–⑥ 与 T006 范围） |
| `com.unity.cloud.gltfast` 6.14.1 实测未安装（manifest / packages-lock / PackageCache 均无），但 `Assets/resources/*.glb`（10 个）的 `.meta` 指向 glTFast 的 `ScriptedImporter`；现有 5 个零件 prefab 的 `m_Mesh` 引用是否仍可解析待开包确认 | PRD 声称已装与事实不符；若继续依赖 `resources/*.glb`，零件外观与 D-001 的 `Resources` 修复都会悬空 | 架构 §9 #1 推荐 **B：弃用 `resources/*.glb`**，零件外观以 `_Creepy_Cat` 的 fbx / 已导入 mesh 为准，B 的 9 个 prefab 用 fbx 或自制（零新增包依赖、D-001 改动面更小）；待用户拍板（见 8.3 #1） | 已关闭（2026-12-15T15:41+08:00 用户全部按推荐选项采纳；结论已写入板块 3.3 决策记录与板块 6） |
| PICO Neo3 真机输入与编辑器模拟器差异（架构 §7.5：抓取/吸附/确认手感） | 编辑器通过但真机手感可能不一致 | T010 真机回归；交互参数（`triggerRadiusM`、容差）在配置中留可调项 | 已记录 |

### 8.3 架构待确认（5 条，已全部关闭；引自 `docs/架构设计.md` §9）

| # | 问题（实测依据） | 推荐选项 | 不定的后果 | 状态 |
|---|------------------|----------|------------|------|
| #1 | **gltfast 缺失**：PRD 称 `com.unity.cloud.gltfast` 6.14.1 已装，实测 manifest / packages-lock / PackageCache 均无；`Assets/resources/*.glb`（10 个）`.meta` 指向 glTFast `ScriptedImporter` | **B：弃用 `resources/*.glb`**，零件外观以 `_Creepy_Cat` 的 fbx / 已导入 mesh 为准，B 的 9 个 prefab 用 fbx 或自制（A 为补装 gltfast 6.x） | T007 起手建模路线与 D-001「Resources 里到底有什么」都会悬空 | 已关闭（2026-12-15T15:41+08:00 用户全部按推荐选项采纳；结论已写入板块 3.3 决策记录与板块 6） |
| #2 | **新增 `misaligned`（位置超容差）** 作为第 5 类提示，`CountsAsError=false`（不扣分） | **A：接受**，写入 `errorType` 词表与兜底文案（架构已按此设计；B 复用 `type_mismatch`；C 不产生事件仅 HUD 提示） | B 会让 `type_mismatch` 文案语义混淆；C 丢失 FR-04 吸附失败反馈（V-ERR-09 要求必有反馈） | 已关闭（2026-12-15T15:41+08:00 用户全部按推荐选项采纳；结论已写入板块 3.3 决策记录与板块 6） |
| #3 | **FR-38「重试 1 次」与 3s 预算冲突**：超时后重试将总耗时 6s，破坏 p95 ≤3s 与「3s 内失败」 | **A：超时不重试，仅连接类错误（立即失败）重试 1 次**（现有 `AIChatClient` 即此行为；B 一律重试 1 次） | V-DEG-03「≤3s」与 FR-38 字面「重试 1 次」验收打架，拿不到干净证据 | 已关闭（2026-12-15T15:41+08:00 用户全部按推荐选项采纳；结论已写入板块 3.3 决策记录与板块 6） |
| #4 | **内存 late-fill**：第 4 步只装 1 条即推进后，玩家再插第 2 条是否接受（不报错、不改 stepNo、只更新 `memoryMode`） | **A：接受（late-fill）**（B 拒绝并报 `step_order`） | B 会让「多装一根」这个正确动作被判错，与决策②「允许只装 1 条」冲突，FR-NEW-02 双通道评定也无从触发 | 已关闭（2026-12-15T15:41+08:00 用户全部按推荐选项采纳；结论已写入板块 3.3 决策记录与板块 6） |
| #5 | **三个新目录归属登记**：`Assets/Tests/`、`Assets/Prefabs/Parts/`、`Assets/Data/Fallback/` 未列入《资源与目录规范》§3/§5 | **A：由主理人安排补登规范**（三行表格；B 不登记按口头约定） | 越界改动风险，下次无人认领目录归属 | 已关闭（2026-12-15T15:41+08:00 用户全部按推荐选项采纳；结论已写入板块 3.3 决策记录与板块 6） |

---

## 9. 实时同步记录

> 每完成工作流程一步必须追加一条记录，只追加不覆盖，时间戳精确到分钟。

| 时间（ISO 8601，精确到分钟） | 触发步骤 | 更新板块 | 变更摘要 | 执行者 |
|------------------------------|----------|----------|----------|--------|
| 2026-12-15T15:23+08:00 | Phase 0 开工预检（初始化 PROJECT_STRUCTURE.md） | 0 项目元信息 / 1 任务清单 / 2 功能结构 / 3 核心逻辑 / 4 完成进度 / 5 测试结果 / 6 环境依赖与 MCP 配置 / 7 接力日志 / 8 已知问题与风险 / 9 实时同步记录 | 新建本文件并填入已核实事实：项目元信息（PICO Neo3、优化师跳过、MCP `http://127.0.0.1:8080/mcp`、设备 `maoheng yu-PC / win32`）、T001–T010 任务清单、现有模块与脚本映射、状态机与 6 条决策记录、Gate 1–6 全部「未测」并附上期非正式自测记录、D-001/D-002 缺陷、L-01～L-03 遗留项与风险；无微信小游戏专项内容（跳过：目标平台非微信小游戏） | unity-project-engineer |
| 2026-12-15T15:26+08:00 | Phase 0 开工预检完成（用户确认） | 0 项目元信息 / 1 任务清单 / 4 完成进度 / 7 接力日志 / 9 实时同步记录 | 用户于 2026-12-15T15:24+08:00 确认预检结论（MCP `http://127.0.0.1:8080/mcp`、工程路径 `D:/universe/universe_work/client`、目标平台 PICO Neo3 Android 10 / API 29、微信小游戏优化师跳过）；T003 转已完成（3/10）；总体进度 20%；当前阶段 Phase 1 需求与策划（待启动）；阻塞项：无；下一步 T004；接力日志追加 Phase 0 收口记录 | unity-project-engineer |
| 2026-12-15T15:30+08:00 | Phase 1 需求与策划完成 | 0 项目元信息 / 1 任务清单 / 2 功能结构 / 4 完成进度 / 7 接力日志 / 8 已知问题与风险 / 9 实时同步记录 | 策划产出 `docs/设计-功能清单与验收标准.md`（464 行，2026-12-15，unity-game-designer 计周全）；T004 待办→已完成（4/10）；总体进度 30%；当前阶段 Phase 2 架构设计（待启动）；里程碑 M0 已完成、M1 8 步规则闭环待架构/开发；阻塞项：无硬阻塞，6 条策划决策点待用户拍板（影响 T005 范围）；板块 0 新增「策划基线文档」行；板块 2 追加策划里程碑基线表（M0–M4）、FR 口径与设计文档链接，并记录 §1.2 与 §2.5 的 FR-NEW 里程碑口径差异；板块 8 登记 6 条决策点；下一步 T005 | unity-project-engineer |
| 2026-12-15T15:32+08:00 | Phase 1 决策点用户拍板 | 0 项目元信息 / 1 任务清单 / 2 功能结构 / 3 核心逻辑 / 4 完成进度 / 7 接力日志 / 8 已知问题与风险 / 9 实时同步记录 | 用户于 2026-12-15T15:32+08:00 拍板设计文档 §6 全部 6 条决策点，均按推荐选项采纳（①8 步补全列本轮 P0 ②内存 1 个 PartDefinition（复用 Part_ram）+ 2 个 socket、允许只装 1 条 ③砍挑战模式 FR-14 ④容差以 PRD §7.2 表格为准（主板 5cm）⑤30 条兼容用例切 21 P0 / 9 P1 ⑥M2 用 Mock Server 打通 AI 面板与降级链路、M3 换真模型）；板块 3.3 追加决策记录①–⑥；T004 更新记录补充拍板、T006 任务名与验收标准补充 M1 范围口径；板块 2.1 追加决策确认备注；板块 4 阻塞项清零、下一步 T005；板块 8 决策行状态改为已关闭；最后更新时间刷新为 2026-12-15T15:32+08:00 | unity-project-engineer |
| 2026-12-15T15:34+08:00 | Phase 1 数据勘误同步（策划最终版口径更正） | 0 项目元信息 / 1 任务清单 / 2 功能结构 / 4 完成进度 / 9 实时同步记录 | 策划最终版 `docs/设计-功能清单与验收标准.md` 实为 **455 行**（原记 464 行为旧稿数字），FR 清单共 **40 条 = PRD 36 条 + FR-NEW 4 条**，优先级 **P0 28 / P1 11 / P2 1**（原记「P0 42 项」作废）；当前状态字段已全部更正：板块 0「策划基线文档」行、T004 更新记录、板块 2 策划基线段、板块 2.1 表 M1/M2 的 FR-NEW 范围、板块 4 总体进度；M1 FR-NEW 口径统一为「M1 仅 FR-NEW-04；FR-NEW-01/02/03（P1）归 M2」，与设计文档 §2.5 及用户决策 #5（21 条 P0 不含 C 组兼容性 6 条）一致，原「差异待澄清」备注改为已对齐说明；板块 7/9 的 15:30、15:32 历史行按规则保留原样未改；最后更新时间刷新为 2026-12-15T15:34+08:00 | unity-project-engineer |
| 2026-12-15T15:35+08:00 | Phase 1 数据勘误同步补注（文档对齐后 457 行） | 0 项目元信息 / 1 任务清单 / 2 功能结构 / 4 完成进度 / 9 实时同步记录 | 策划完成 §1.2 对齐（M1 行去掉 FR-NEW-01/02/03、保留 FR-NEW-04；M2 行补上 FR-NEW-01/02/03；§5.2 下新增 2 行口径说明），`docs/设计-功能清单与验收标准.md` 对齐后为 **457 行**（455 + 2）；当前状态字段的「455 行」统一更新为「457 行」（板块 0 策划基线文档行与最近同步步骤、T004 更新记录、板块 2 策划基线段、板块 4 总体进度）；FR 口径不变（40 条：P0 28 / P1 11 / P2 1，FR-NEW-01~04 均 P1；M1 仅 FR-NEW-04）；上一行 15:34 勘误记录保留不改以保持可追溯；最后更新时间刷新为 2026-12-15T15:35+08:00 | unity-project-engineer |
| 2026-12-15T15:38+08:00 | Phase 2 架构设计完成 | 0 项目元信息 / 1 任务清单 / 2 功能结构 / 3 核心逻辑 / 4 完成进度 / 6 环境依赖与 MCP 配置 / 7 接力日志 / 8 已知问题与风险 / 9 实时同步记录 | 架构产出 `docs/架构设计.md`（837 行，unity-architect 贺宏图，ADR-01~09、P3-00~P3-24）；T005 待办→已完成（5/10）；总体进度 40%；当前阶段 Phase 3 并行开发（待启动）；里程碑 M1 8 步规则闭环（架构已就绪，待开发）；板块 0 新增「架构基线文档」行；T006 验收补注「按架构 §8 子任务 P3-00~P3-23 执行」；板块 2.3 追加架构目标结构（asmdef 最小集 4 个、新目录、分层依赖表、AI 不参与判定的编译期约束）；板块 3.1 追加规划类 10 组（标注「规划（Phase 3 实现）」），3.2 追加 M1 8 步目标状态机（stepIndex 1 基、Error 非状态、late-fill），3.3 追加 ADR-01~09 摘要；板块 6 补架构 §7 治理结论与三目录交接卡、标注 gltfast 实测未安装；板块 8.2 补 gltfast 与真机输入差异风险、新增 8.3「架构待确认」5 条；T007 prefab 数由 8 更正为 9（架构 §4.3 / P3-15）；下一步 T006（并行 T007、T008） | unity-project-engineer |
| 2026-12-15T15:42+08:00 | Phase 2 决策用户拍板 + P3-00 授权 | 0 项目元信息 / 1 任务清单 / 3 核心逻辑 / 4 完成进度 / 6 环境依赖与 MCP 配置 / 7 接力日志 / 8 已知问题与风险 / 9 实时同步记录 | 用户于 2026-12-15T15:41+08:00 拍板架构 5 条待确认（全部按推荐）：#1 gltfast 选 B 弃用 `resources/*.glb`（不补装，glb 仅作历史资产，T007 用 fbx/已导入 mesh 或自制）#2 接受 `misaligned`（CountsAsError=false 不计分）写入词表与兜底文案 #3 FR-38 口径「超时不重试、仅连接类立即失败重试 1 次」#4 内存 late-fill 接受（不报错、不改 stepNo、只更新 memoryMode）#5 三个新目录补登规范；同时授权 P3-00 基线提交（未提交改动提交到分支 `mhy`，根目录 `unity_exported_resources/` 与 `.zip` 入 `.gitignore` 不入库，由 unity-client-dev 执行）；落盘：板块 3.3 追加 5 条架构决策 + P3-00 授权记录共 6 行；板块 4 当前阶段改「Phase 3 并行开发（Wave 0 待启动：P3-00 → P3-01 asmdef + Gate 1）」、阻塞项改「无」、下一步 T006（首步 P3-00/P3-01）；板块 6 补 gltfast 处理结论与导出包不入库两行；板块 8.3 五条状态改已关闭、8.2 gltfast 行同步关闭、L-03 转「处理中」；`docs/资源与目录规范.md` 升 v1.1 补登三目录（另同步）；最后更新时间刷新为 2026-12-15T15:42+08:00 | unity-project-engineer |
