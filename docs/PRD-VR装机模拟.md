# VR 装机模拟器 · 需求规格与系统设计说明书

> **项目名称**：VR 装机模拟器（VR PC Assembly Simulator）
> **项目类型**：课程大作业 / 三人协作 / 基于 Unity 引擎
> **对标参考**：Steam《装机模拟器》（PC Building Simulator）
> **文档版本**：**v2.1**（定位修正版，取代 v2.0）
> **文档状态**：待评审
> **编制日期**：2026-12-03
> **适用仓库**：`ygyguiui/universe_work` · 分支 `main` / `a/client` / `b/art` / `c/server`
> **配套文档**：《协作开发与配置管理规范 v2.1》（`docs/Git协作手册.md`）

---

## 摘要

本项目面向无硬件装机经验的初学者，设计并实现一个**基于 Unity 引擎开发的 VR 台式机装配教学游戏**：学生戴上头显、用 6DoF 手柄完成"拿起零件 → 对准插槽 → 压下听到咔哒声"的 8 步装机流程；系统以确定性 C# 规则引擎承担全部"对错判定"，以可降级 AI 机器人助手承担"步骤指引、错误提醒、知识讲解"，并在结束时完成开机自检与评分结算。主交付物是**可在 Unity 中运行的 VR 工程及其 Windows Standalone x64 原生构建包**；目标设备已于 2026-12-03 由组内拍板为 **PC VR（Windows + OpenXR / SteamVR）**，本期不构建一体机 APK（附录 F 第 7 项，已关闭）。

**网页发布是附带的演示通道，不是项目目标**：主线功能稳定后，可额外尝试将工程导出为 WebGL + WebXR，通过 HTTPS 链接在浏览器中打开；该路线受 Unity 官方不支持 WebXR、社区桥接包实验性、WebGL 平台限制等因素影响，**允许在 W2 末评估后整体放弃，且不影响主线验收**。本文 §3.7、§10.1~10.7 及相关加分项统一按"可选附加路线（OW，P2）"管理，与 P0 主线严格分离。

本文按软件工程规范组织：先给出对标分析与可行性论证，再以编号化功能需求（FR）与非功能需求（NFR）定义范围，每个功能模块均给出**可观测、可测量、可复现的验收标准**；随后给出总体设计、详细设计、技术选型论证、三人分工与产出物清单、六周进度、测试计划、打包与发布流程（主线原生构建 + 可选网页路线）、风险矩阵，并设置需求扩展预留位与变更管理流程，以支持后续追加功能。

**关键词**：Unity；虚拟现实；XR Interaction Toolkit；OpenXR；装配仿真；规则引擎；AI 助教；渐进增强；WebGL / WebXR（可选附加路线）

---

## 变更记录

| 版本 | 日期 | 变更摘要 | 编制 |
|---|---|---|---|
| v1.0 | 2026-11-25 | 初版，确立 8 步装机流程与 PICO Neo3 客户端方案 | 组内 |
| v1.1 | 2026-12-01 | 新增本地 FastAPI + Ollama AI 助教层，重划三人职责 | 组内 |
| **v2.0** | **2026-12-03** | **技术路线整体变更**：客户端由 PICO/Android APK 改为 **WebXR + WebGL**；交付物由 APK 改为 **HTTPS 网页链接**；AI 服务由"局域网 `adb reverse`"改为**同源反向代理**；渲染管线要求由可选改为**强制 URP**；重写分工、验收、测试、部署、风险与扩展章节 | 组内 |
| **v2.1** | **2026-12-03** | **定位修正**：项目本体由"浏览器中的 WebXR 网页应用"改回**Unity 原生 VR 游戏**；主交付物由 HTTPS 链接改为 Unity 工程 + 原生构建包；网页发布整体降为 **P2 可选附加路线（OW）**，不进主验收、可整体放弃；重排可行性、架构、分工、进度、测试、验收、风险与答辩口径；**补录（同日）**：附录 F 第 7 项由组内拍板，主交付目标设备确定为 **PC VR（Windows Standalone x64 + OpenXR / SteamVR）**，据此锁定 §10.0 构建平台、provider、E1 环境与 W1 门禁 | 组内 |

### v2.0 变更对照表（历史记录；定位已由 v2.1 修正，见下）

| 维度 | v1.1 | v2.0 | 变更理由 |
|---|---|---|---|
| 目标平台 | PICO Neo3 / Android | **WebXR 浏览器 / WebGL** | 免安装、免分发，一条链接即可在课堂与答辩现场演示 |
| 交付物 | APK（150–400 MB） | **WebGL 静态站点 + HTTPS URL** | 【v2.0 误判】曾以为课程要求网页发布，并想规避应用商店与设备侧安装；**v2.1 已撤回** |
| XR 接入 | XR Interaction Toolkit + PICO SDK | **WebXR Export（OpenUPM）+ WebXR Interactions** | Unity 官方不提供 WebXR 平台支持，须由社区桥接层提供 |
| 渲染管线 | 建议 URP（可延后） | **强制 URP（W1 完成）** | WebXR Export ≥0.20.0 已移除 Built-in Render Pipeline 支持 |
| AI 服务连通 | `adb reverse` / 局域网 HTTP | **同源 `/api` 反向代理（HTTPS）** | HTTPS 页面请求 `http://…` 触发 Mixed Content 拦截；学生侧 `localhost` 指向其本机而非服务器 |
| 语音链路 | PICO 麦克风 + faster-whisper | **浏览器 `getUserMedia` + JS 桥接** | Unity `Microphone` 类在 WebGL 平台不可用 |
| 中文输入 | 系统 VR 键盘 | **自绘虚拟键盘 / 隐藏 input 桥接** | WebGL 下 IME 支持不完整 |
| 安全配置 | 无 | **COOP / COEP / Permissions-Policy / CSP** | 用户明确要求"配置 WebXR 所需安全头"；跨源隔离是 WebXR 与 WASM 线程的运行时前提 |
| 性能目标 | 72fps（单一） | **分级：桌面 ≥60fps / 头显 ≥60fps，72fps 为冲刺目标** | WebGL 单线程 + 头显浏览器性能预算需留安全边界 |

> **注**：上表为 v2.0 当时的判断，其前提"课程要求网页发布"经复核不成立；**该表全部结论已由 v2.1 撤回**，保留仅作变更追溯，不作为当前需求依据。

> **不变项（主题约束）**：8 步标准装机流程、"判定归规则、讲解归 AI"、"渐进增强、AI 挂了也能玩完"三条设计原则、对标《装机模拟器》的教学定位、三人六周的组织形式，全部保留。

### v2.1 定位修正（本次变更，答辩须主动说明）

v2.0 把"网页发布"当成项目目标来倒推架构，属**定位错误**：课程作业的重点是在 Unity 上把 VR 装机游戏做出来，浏览器访问只是顺带可能做出的演示方式。本版纠正主次关系，**不改变主题与教学内核**。

| 维度 | v2.0（错误定位） | v2.1（本版） | 说明 |
|---|---|---|---|
| 项目本体 | 浏览器里的 WebXR 网页应用 | **Unity 引擎上的 VR 装机教学游戏** | 重点是 VR 游戏本身，不是在浏览器里跑 |
| 主交付物 | WebGL 站点 + HTTPS 链接 | **Unity 工程 + 原生 VR 构建包** | 目标设备已拍板为 PC VR / Windows Standalone x64（附录 F 第 7 项） |
| 网页发布 | P0 必过、一票否决 | **P2 可选附加路线（OW）**，不进主验收 | 主线做完再试；做不出可整体放弃 |
| 验收口径 | 18 项中含多项网页硬指标 | 主线 18 项独立判定；网页项移入 §12.1 加分项专栏 | 放弃网页不影响及格与主线评分 |
| 进度门槛 | W1 "WebXR 样例进会话"为全局前置 | W1 前置改为"Unity 原生 XR 跑通" | 网页验证改为 W2 末一次性 Go/No-Go 评估 |
| 架构中心 | nginx / HTTPS / 安全头 / 同源反代 | **Unity 客户端（规则 + 交互 + 降级）**，后端可关闭 | 网页路线只是可插拔的一层外壳 |

**裁剪规则（写进组内约定）**：

1. 主线（FR-V / L / A / S、规则引擎、AI 助教、评分、原生构建）与附加路线（FR-W、§10.1~10.7）在**代码目录、分支、验收表**上分离；网页路线的失败不得阻塞 `main` 合并与里程碑准出。
2. **W2 末由三人共同做一次 Go/No-Go 评估**：仅在"主线已能完整跑通 8 步 + 至少一人有余力 + 目标设备验完"时启用网页路线；否则登记 `EXT-01` 并整体放弃。
3. 放弃时在实验报告中如实写明技术原因（Unity 官方无 WebXR 支持、社区桥接包实验性、URP 迁移与 WebGL 平台限制），属于**范围管理**，不作缺陷扣分。
4. 本文保留 §3.7、§5.1.3、§10.1~10.7 的网页技术内容，作为**启用附加路线时可直接复用的设计**；未启用时不执行、不计入工作量、不排期。

> **不变项**：8 步标准装机流程、"判定归规则、讲解归 AI"、"渐进增强、AI 挂了也能玩完"三条设计原则、对标《装机模拟器》的教学定位、三人六周的组织形式、A/B/C 分工与 PR 评审流程。


---

## 1 引言

### 1.1 项目背景与意义

DIY 装机对新手存在四重门槛：零件种类多、接口形状相近、方向存在正反、误操作可能损坏硬件（CPU 针脚、内存防呆缺口）。传统图文教程缺少空间操作感，视频教程不可交互，而真机试错成本高。

VR 的 6DoF 手柄与空间定位可还原"拿起零件 → 对准插槽 → 压下听到咔哒声"的完整动作链，且允许零成本试错。**本项目的工作重心是把这条动作链在 Unity 中做成真正可玩、可判定、可讲解、可评分的 VR 游戏**：交互、规则、状态机、AI 助手与结算全部在 Unity 工程内实现并验证。网页访问仅是额外的分发通道——若主线稳定且时间允许，可再导出 WebGL / WebXR 版本供浏览器打开；该通道不参与核心设计决策，也不作为验收前置。

### 1.2 对标产品分析

| 维度 | Steam《装机模拟器》(PC Building Simulator) | 本项目 | 取舍说明 |
|---|---|---|---|
| 视角 | 桌面 3D / 键鼠 | **Unity 原生 6DoF 沉浸 VR + 桌面降级** | 突出"手在动"的空间教学价值；桌面模式保证无头显时仍可演示 |
| 分发 | 客户端购买安装 | **Unity 原生构建包 / 工程现场运行**（HTTPS 网页链接为可选加分项） | 课程作业以"可运行、可演示"为准，不绑定分发形式 |
| 硬件库 | 数百种真实型号 | **8 类教学必需零件** | 教学目标是"懂流程与原理"，不是"认型号" |
| 正确性判定 | 部件兼容性 + 装配状态 | **确定性规则引擎（坐标/角度/依赖 DAG）** | 判定必须 100% 可复现，不接受概率性结果 |
| 引导 | 任务列表 + 静态提示 | **规则提示 + 可问答 AI 机器人助手** | 覆盖"为什么"类开放问题 |
| 商业系统 | 装机接单、经营、评分 | 不实现 | 与教学目标无关，列入 Out of Scope |
| 自由拆装 | 完整螺丝刀/螺丝模拟 | **卡扣/免工具替代** | VR 手柄无力矩反馈，螺丝体验差且挫败（见 §5.2.5） |
| 语音 | 无 | **语音提示 + 可选语音提问** | 机器人助手的"在场感"与无障碍需求 |

**结论**：本项目不复刻商业产品的广度，而在**教学闭环**（做 → 判 → 讲 → 评）与**沉浸式空间操作**上做深；网页发布是可选的分发增益，不是核心论点。这是课程大作业的合理定位，也是答辩时的核心论点。

### 1.3 课程作业约束

| 约束 | 内容 |
|---|---|
| 团队 | 3 人，角色分离：程序 / 美术 / 交互与部署 |
| 周期 | 6 周（含 1 周缓冲） |
| 引擎 | Unity 2022.3.62f3c1（现有 `client/` 工程） |
| 目标平台 | **PC VR（已拍板）**：Windows Standalone x64 + OpenXR（SteamVR 运行时）；桌面降级为同一构建内的保底模式；**不构建 Android / PICO APK** |
| 交付 | ① 可运行的 Unity VR 工程（场景、脚本、资产与 `.meta`） ② Windows Standalone x64 原生构建包（PC VR，附录 F 第 7 项已拍板） ③ 后端与 AI 服务一键启动脚本 ④ 演示视频、答辩 PPT、实验报告 ⑤ 本文档与协作规范；**加分项**：WebGL / WebXR 站点与 HTTPS 链接 |
| 演示 | 答辩现场在 Unity 中用头显（或桌面降级模式）完成一次完整装机；**不要求网络、不要求浏览器预配置、不要求服务器在线** |

### 1.4 文档范围与阅读对象

- 本文定义**做什么、做到什么程度、怎么验证、谁来交付**；
- 协作流程、分支策略、构建与发布流水线见配套《协作开发与配置管理规范 v2.1》；
- 阅读对象：任课教师、答辩评委、三名组员。

---

## 2 可行性分析

| 维度 | 结论 | 论证 |
|---|---|---|
| **技术** | **主线可行；网页附加路线存在硬约束** | ① 主线使用 Unity 官方 XR 技术栈（XR Plug-in Management + OpenXR / SteamVR 运行时 + XR Interaction Toolkit），Unity 2022.3.62f3c1 原生支持，W1 空场景即可验证，风险低。② **仅当启用网页路线时**：Unity 官方 XR 平台列表不含 Web，需社区 `WebXR Export` 桥接，且该包 ≥0.20.0 要求 URP；WebXR 会话还要求 HTTPS secure context。后者只影响加分项，**不阻塞主线**。 |
| **经济** | 可行 | 全部为开源/免费工具链（Unity 个人版、OpenUPM 包、nginx、Ollama、FastAPI）；校内服务器可用现有实验室主机；模型资产已有 10 个 glb（约 17 MB），仅缺内存条需自制。 |
| **操作** | 可行 | 主线：Unity Editor 或原生构建包直接运行，AI 服务本机 / 局域网可达，甚至可整体关闭；无需账号、无需配置 IP、无需联网。网页路线才需要浏览器与 HTTPS 链接。 |
| **法律/合规** | 可行 | 模型资产为组内自制或已授权素材；AI 推理在本机 / 校内服务器完成，不向第三方云端传输数据；不使用需付费授权的 SDK。**仅当启用网页路线时**，社区包 Apache-2.0 的许可声明须随交付物保留。 |
| **进度** | 有条件可行 | W1 前置为"原生 XR 空场景跑通 + Windows Standalone x64 构建 0 error"；网页路线推迟到 **W2 末 Go/No-Go 评估**，未通过即整体放弃，主线六周排期不受影响（R-16）。 |

### 2.1 关键技术结论（答辩高频追问点；★ 为可选附加路线专属）

1. **主线选 Unity 原生 XR**：Unity 2022.3 通过 XR Plug-in Management 注册 OpenXR provider（PC 端由 SteamVR 提供运行时）提供 6DoF 追踪与手柄输入，XR Interaction Toolkit 负责抓取与射线交互；这是官方支持路径，现有工程直接可用，W1 用官方 Sample Scene 在空场景验证一次即可。业务层只依赖 `IXRInputSource` 抽象，换设备、换输入实现均不动判定逻辑。
2. ★ **Unity 官方不支持 WebXR**（仅附加路线相关）。官方 XR 平台覆盖 Android / iOS / Meta Quest / HoloLens / PlayStation VR / Vision Pro，**Web 不在其中**；若启用网页路线，须引入 `com.de-panther.webxr` 与 `webxr-interactions`（OpenUPM，Apache-2.0），由自定义 WebGL 模板在浏览器侧调用 `navigator.xr.requestSession('immersive-vr')`。该依赖是社区维护的实验性项目，故整体定为 P2。
3. ★ **WebXR 要 HTTPS、COOP/COEP 的性质要说准**（仅附加路线相关）。非安全上下文下 `navigator.xr` 为 `undefined`；`COOP: same-origin` + `COEP: require-corp` 达成跨源隔离，是 `SharedArrayBuffer` / WASM 线程的前提，**WebXR 本身不要求它**。
4. ★ **网页路线与本地 AI 后端存在架构冲突**（仅附加路线相关）。HTTPS 页面请求 `http://127.0.0.1:8000` 触发 Mixed Content 拦截，且部署后 `127.0.0.1` 指向学生本机。解法是 nginx 将 `/api` 反代到同机 FastAPI、前端改用相对路径。**主线原生客户端无 Mixed Content / CORS 约束**，`ServerConfig.BaseUrl` 可配置即可。


> **★ 标记项仅在启用网页附加路线时适用**。主线不做任何浏览器侧设计，也不因这些约束调整架构或排期。

---

## 3 需求规格

### 3.1 编号体系

| 前缀 | 含义 | 编号规则 |
|---|---|---|
| `UC-xx` | 用例 | 顺序编号 |
| `FR-V/L/A/W/S-xx` | 功能需求（域 / 序号） | V=VR 交互，L=装机逻辑，A=AI 助手，**W=网页发布（可选附加路线 OW，P2）**，S=系统通用 |
| `NFR-xx` | 非功能需求 | 顺序编号 |
| `TC-xx` | 测试用例 | 与 FR 编号在追溯矩阵中关联 |
| `DEL-[A/B/C]-xx` | 交付产出物 | 按责任人分组 |
| `R-xx` | 风险 | 顺序编号 |
| `EXT-xx` | **扩展预留位** | 见 §13 |

优先级：**P0** = 不做则验收不通过；**P1** = 应做，可整体砍而不影响 P0；**P2** = 有余力再说。
> **优先级补充**：主线 P0 **不含任何 W 域需求**。W 域统一为 P2，其验收标准仅在启用附加路线时生效；§12 主验收表将其全部移入加分项专栏。

### 3.2 用例规格

| 编号 | 用例名 | 主参与者 | 前置条件 | 主成功流程 | 后置条件 |
|---|---|---|---|---|---|
| UC-01 | 进入沉浸体验 | 学生 | 头显已连接 / 或使用 Editor 内 XR Device Simulator | 启动 Unity 构建 → 加载工作台场景 → 初始化 XR loader 与 Rig → 进入 | 头显双眼渲染开始，双手柄可见 |
| UC-02 | 按引导完成装机 | 学生 | UC-01 或桌面模式 | 依 8 步高亮取件 → 对齐 → 放置 → 规则校验 → 下一步 | 8 步全部 `done` |
| UC-03 | 触发并纠正装配错误 | 学生 | 处于任一步骤 | 故意插错/反向/跳步 → 系统拒绝吸附并提示 → 重新操作 | 错误计入 `SessionResult` |
| UC-04 | 向机器人助手提问 | 学生 | 处于任一步骤 | 唤起助手 → 文字/语音提问 → 获得含上下文的回答 | 问答写入会话日志 |
| UC-05 | 开机自检与结算 | 学生 | UC-02 完成或存在漏装 | 按机箱电源键 → 全量校验 → 成功演出或错误定位 → 结算页 | 生成评分与错误明细 |
| UC-06 | 无头显降级体验 | 学生 / 评委 | 现场无头显或设备断连 | 自动切换桌面模式 → 鼠标/键盘完成 UC-02~UC-05 | 教学闭环完整 |
| UC-07 | AI 服务不可用下完成装机 | 学生 | 后端停止 | 离线话术库接管提示与讲解 → 完成 UC-02~UC-05 | 无弹窗、无中断 |
| UC-08 | ★（可选）网页发布与访问 | 部署者(C) | 附加路线已启用、构建产物就绪 | 上传站点 → 配置证书与安全头 → 校内访问 HTTPS 链接 | 桌面/头显浏览器可进入，UC-02 可完成 |

### 3.3 功能域总览

```
FR-V  VR 交互与输入       →  §3.4    （手柄抓取、放置、碰撞校验、会话管理）
FR-L  基础装机逻辑         →  §3.5    （硬件识别、正确装配校验、顺序判断、成功判定）
FR-A  AI 机器人助手        →  §3.6    （可视化角色、语音/文字提示、指引、提醒、讲解）
FR-W（OW）网页发布与部署 → §3.7    （**可选附加路线 P2**：WebGL 导出、安全头、HTTPS 托管；W2 末决定启用或放弃）
FR-S  系统通用             →  §3.8    （菜单、设置、评分、日志、重玩）
```

> 每一条 FR 均按同一模板定义：**需求描述 / 输入与触发 / 处理规则 / 输出 / 验收标准 / 优先级 / 责任角色 / 关联测试**。验收标准一律写成可观测条件，禁止"正常""流畅""友好"等不可测量表述。

---

### 3.4 功能域 V —— VR 交互与输入

#### FR-V-01 XR 会话与运行模式管理

| 项 | 内容 |
|---|---|
| 描述 | 在 Unity 中初始化 / 退出 XR 会话；设备不可用时切换桌面 3D 模式，保证任何现场条件都能演示 |
| 触发 | 场景加载、用户点"进入 VR"、XR 设备断连、应用退出 |
| 处理 | 由 `XRGeneralSettingsPerBuildTarget` 启动 loader；检测 `XRSettings.isDeviceActive`；失败或用户取消则切桌面模式并在 HUD 提示一次；退出时释放 Rig 与输入绑定。**`navigator.xr` 等浏览器侧逻辑仅属于可选附加路线，见 §5.1.3** |
| 输出 | 运行模式枚举 `Idle / Initializing / Immersive / Desktop / Failed`，HUD 状态角标 |
| **验收标准** | AC1：目标头显上双眼渲染正常、无黑屏、无单眼拉伸；AC2：头显断连后 2s 内自动切桌面模式且 Console 0 条 Error；AC3：点"退出 VR"后 2s 内回到主菜单且无异常；AC4：桌面模式下 UC-02~UC-05 全部可完成；AC5：Editor 内 XR Device Simulator 可复现完整抓放流程（无真机时的取证方式） |
| 优先级 / 责任 | **P0** / A |
| 关联测试 | TC-01、TC-02、TC-03 |

#### FR-V-02 头部追踪与手柄输入映射

| 项 | 内容 |
|---|---|
| 描述 | 6DoF 头部位姿、双手柄位姿与按键（抓握 / 扳机 / 主菜单 / 摇杆微调）映射到 Unity 输入 |
| 处理 | 由 OpenXR / 设备 provider 的 Input Action 绑定提供位姿与按键；C# 侧统一经 `XRInputBridge` 读取，禁止业务代码直接引用具体 SDK 类型或浏览器 API |
| 输出 | `HandState { pose, grip, trigger, primaryButton, thumbstick }`，每帧更新 |
| **验收标准** | AC1：头部位姿延迟 ≤ 20ms（主观无拖影，W5 用 60fps 录屏逐帧核对）；AC2：左右手标识不互换；AC3：抓握键按下到 `grip=true` 的事件延迟 ≤ 1 帧；AC4：更换另一厂商手柄后抓握/扳机语义仍正确（Input Action 绑定生效）；AC5：手柄震动在支持设备上可触发，不支持时静默跳过 |
| 优先级 / 责任 | **P0** / A |
| 关联测试 | TC-04、TC-05 |

#### FR-V-03 硬件抓取与释放

| 项 | 内容 |
|---|---|
| 描述 | 近身直接抓取 + 2m 内射线抓取；抓取时零件与手部绑定，可释放、可拆除已装零件 |
| 处理 | `GrabbablePart` 组件；射线命中显示环形光标；抓取瞬间切换父节点并关闭重力；释放时恢复碰撞体；重复抓取单飞保护 |
| 输出 | 抓取事件、零件 `held` 状态、手部震动反馈（0.5 强度 / 80ms） |
| **验收标准** | AC1：20 次连续抓取成功率 ≥ 95%（TC-08 计数）；AC2：抓取后零件不抖动、不穿模、不与手部错位；AC3：射线最大有效距离 2.0±0.1m；AC4：已吸附零件可再次抓起重装，拆除后该 Socket 状态回到 `empty`；AC5：单次抓放无 GC Alloc（Profiler 观测） |
| 优先级 / 责任 | **P0** / A |
| 关联测试 | TC-06、TC-07、TC-08 |

#### FR-V-04 放置、吸附与碰撞校验

| 项 | 内容 |
|---|---|
| 描述 | 目标插槽出现半透明"幽灵预览"，松手后按位置 + 角度双判定决定是否吸附；错误则拒绝并给出碰撞/方向反馈 |
| 处理 | `AssemblySocket` 定义容差（§5.2.3）；进入触发半径计算位置偏差 `Δd` 与四元数夹角 `Δθ`；`Δd ≤ 容差 && Δθ ≤ 容差 && 依赖满足` 才允许吸附；吸附用 150ms Lerp + 缩放 1.02 回弹 |
| 输出 | `PlaceResult { accepted, reason, socketId }`，`reason ∈ { ok, wrong_socket, orientation, dependency, order, out_of_range }` |
| **验收标准** | AC1：4 类错误（错槽 / 反向 / 跳步 / 漏装）**100% 被拒绝吸附**且有红闪 + 错误音 + 一行文字，TC-20~TC-23 逐条通过；AC2：合法放置一次吸附成功率 ≥ 85%（20 次采样）；AC3：CPU 方向偏差 > 15° 必拒绝，≤ 15° 必接受（边界值 TC-24）；AC4：吸附反馈包含音效 + 震动 + 视觉回弹三者；AC5：零件与机箱/主板不发生穿透（Collider 覆盖 8 类零件，TC-25） |
| 优先级 / 责任 | **P0** / A |
| 关联测试 | TC-09、TC-20~TC-25 |

#### FR-V-05 桌面降级输入

| 项 | 内容 |
|---|---|
| 描述 | 无头显（或现场设备不可用）时用鼠标射线 + 键盘完成全部装配动作 |
| 处理 | 与 FR-V-03/04 共用同一套 `PlaceResult` 判定路径，仅替换输入源 |
| **验收标准** | AC1：桌面模式下 8 步装机完整可完成；AC2：与 XR 模式的判定结果逐条一致（同一输入序列产生相同 `reason`）；AC3：鼠标拾取、旋转（Q/E）、放置（左键）有屏幕提示 |
| 优先级 / 责任 | **P0** / A |
| 关联测试 | TC-03、TC-26 |

---

### 3.5 功能域 L —— 基础装机逻辑

#### FR-L-01 硬件识别与零件定义

| 项 | 内容 |
|---|---|
| 描述 | 用 `PartDefinition` 描述每个可交互硬件的 ID、类别、目标 Socket、几何特征与信息卡文案 |
| 数据 | §5.2.1 字段表；8 类零件见附录 B |
| **验收标准** | AC1：8 类零件全部有唯一 `partId` 且可在场景中抓起；AC2：抓起任一零件 0.5s 内浮出信息卡（名称/规格/一句话作用）；AC3：新增一个零件**只改数据文件、不改规则代码**即可被识别（扩展性验证 TC-27）；AC4：缺件（RAM）由 B 自制并纳入清单 |
| 优先级 / 责任 | **P0** / A（结构）、B（资产）、C（数据校验） |
| 关联测试 | TC-27 |

#### FR-L-02 正确装配校验

| 项 | 内容 |
|---|---|
| 描述 | 位置、角度、卡扣、依赖四类校验，**纯确定性规则实现，AI 不得参与** |
| 处理 | 见 §5.2.3 容差表与 §5.2.4 判定伪代码 |
| **验收标准** | AC1：所有校验函数有单元测试覆盖，分支覆盖率 100%；AC2：相同输入重复执行 100 次结果一致；AC3：4 类错误 100% 拦截；AC4：判定耗时 ≤ 2ms/次（Profiler 采样 100 次 p95）；AC5：错误反馈**不发起任何网络请求**（断网演练 TC-40 验证） |
| 优先级 / 责任 | **P0** / A |
| 关联测试 | TC-20~TC-25、TC-28、TC-40 |

#### FR-L-03 装配顺序判断

| 项 | 内容 |
|---|---|
| 描述 | 8 步状态机 + 依赖 DAG，用"压不下去"自然教会顺序，而非纯文字说教 |
| 处理 | `StepDefinition` 定义 `requires[]`；跳步时 `PlaceResult.reason = order/dependency` 并拒绝 |
| **验收标准** | AC1：8 步顺序与 §5.2.2 冻结表完全一致，`stepIndex` 取值范围恒为 1–8；AC2：在 CPU 未装时尝试装散热器，100% 拒绝且提示指出缺哪一步（TC-29）；AC3：任意时刻可回退/拆除并重新满足依赖；AC4：状态机迁移表（§5.2.2）每条迁移都有对应用例；AC5：**`stepIndex` 契约写入 API 文档并由后端 `models.py` 强校验 1–8**，前后端不一致会导致答非所问，联调时以 TC-30 核对 |
| 优先级 / 责任 | **P0** / A（状态机）、C（契约一致性） |
| 关联测试 | TC-29、TC-30 |

#### FR-L-04 组装成功判定（POST 自检）

| 项 | 内容 |
|---|---|
| 描述 | 按机箱电源键触发全量校验，成功则播放开机演出，失败则蜂鸣并高亮错误零件 |
| 处理 | 遍历 8 步 `done` 状态与所有 Socket；任一未满足 → 输出 `ErrorRecord[]` |
| **验收标准** | AC1：8 步全对 → 侧板合上、风扇转、RGB 渐亮、Logo 出现，且结算页生成；AC2：故意漏装 1 件 → 100% 判定失败并高亮该件（TC-31）；AC3：漏装 2 件以上 → 错误清单完整不截断；AC4：成功判定不依赖 AI 服务（TC-40）；AC5：连续 20 分钟运行无状态错乱、无崩溃 |
| 优先级 / 责任 | **P0** / A、B（演出表现） |
| 关联测试 | TC-31、TC-40 |

#### FR-L-05 评分、结算与重玩

| 项 | 内容 |
|---|---|
| 描述 | 结算公式与错误明细；一键重玩完整重置 |
| 处理 | `score = clamp(100 − 错误×5 − 提示×3 − floor(超时秒/30), 0, 100)` |
| **验收标准** | AC1：给定输入序列的评分可手算复现（TC-32 提供 3 组基准）；AC2：结算页展示总分/用时/错误明细；AC3：重玩后所有 Socket 回到 `empty`、计数归零、状态机回到步骤 1；AC4：桌面与 XR 模式评分一致 |
| 优先级 / 责任 | **P0** / A |
| 关联测试 | TC-32 |

---

### 3.6 功能域 A —— AI 机器人助手

> 设计前提：**判定归规则，讲解归 AI**。AI 绝不参与 FR-L-02 的对错判定（LLM 幻觉会使产品不可信）；AI 挂掉时由离线话术库接管，产品退化为完整可用的离线教学模拟器。

#### FR-A-01 可视化机器人角色

| 项 | 内容 |
|---|---|
| 描述 | 工作台右侧的机器人形象，三态：待机（呼吸）/ 思考（转圈+粒子）/ 说话（口型+气泡） |
| **验收标准** | AC1：三态可由事件驱动切换，切换延迟 ≤ 1 帧；AC2：不遮挡工作台正视区域（世界坐标约束见 §5.3.1）；AC3：机器人模型 ≤ 8k 三角面、材质 ≤ 2 个；AC4：目标平台构建后模型与动画正常显示，无粉材质 |
| 优先级 / 责任 | **P0** / B（资产）、C（状态驱动） |
| 关联测试 | TC-33 |

#### FR-A-02 步骤指引与文字提示

| 项 | 内容 |
|---|---|
| 描述 | 每步给出一句话指引；HUD 常驻当前步骤；提供"为什么这么做"入口 |
| **验收标准** | AC1：8 步每步均有且仅有 1 条本地指引文案，0ms 出现（不依赖网络）；AC2：步骤切换时 HUD 与目标 Socket 高亮同步更新，延迟 ≤ 1 帧；AC3：文案 ≤ 40 汉字，在 0.5m 观看距离可读（≥ 24px 等效）；AC4：所有文案来源于 `Data/Fallback/` 单一数据源，后端 `fallback.py` 由其导出，两边一致（TC-34 字符串比对） |
| 优先级 / 责任 | **P0** / C（文案）、A（HUD 实现） |
| 关联测试 | TC-34 |

#### FR-A-03 错误提醒与讲解

| 项 | 内容 |
|---|---|
| 描述 | 错误发生时本地文案 0ms 先出；AI 解释异步到达后追加到气泡下方（渐进增强） |
| 处理 | 见 §5.3.3 数据流；超时 3s 静默放弃增强，不弹窗 |
| **验收标准** | AC1：断网状态下错误提醒仍完整出现（TC-40）；AC2：AI 结果到达前 HUD 已有可读文案，不出现空白等待；AC3：AI 超时不产生错误弹窗、不阻塞操作；AC4：同一错误在同一会话内不重复长篇说教（去重规则）；AC5：解释内容不包含编造的型号/针脚数（20 题人工评测中 0 条硬性事实错误） |
| 优先级 / 责任 | **P0** / C |
| 关联测试 | TC-35、TC-40 |

#### FR-A-04 装机知识问答（文字）

| 项 | 内容 |
|---|---|
| 描述 | 唤起面板 → 输入问题 → 结合 `stepIndex` / 已装零件 / 最近错误返回针对性回答 |
| 处理 | 主线使用 Unity 原生输入（UGUI `InputField` / 世界空间虚拟键盘）发起 `/api/v1/assistant/ask`；★ 仅当启用网页路线时，中文输入需 jslib 隐藏 `<input>` 桥接，见 §5.1.3 |
| **验收标准** | AC1：4 个按当前步骤动态生成的快捷问题可一键发送；AC2：中文可正常输入（含拼音 IME），不出现乱码或丢字（TC-36）；AC3：回答 ≤ 60 汉字、无 Markdown 标记、口语化；AC4：越界问题（如"今天天气"）100% 礼貌拒答（24 题评测集 TC-37）；AC5：20 题人工评测**可用率 ≥ 85%**，p95 延迟 ≤ 3s（服务器侧 7B 模型、预热后）；AC6：回答来源标记 `ai / cache / mock / fallback` 在面板可查 |
| 优先级 / 责任 | **P0** / C |
| 关联测试 | TC-36、TC-37 |

#### FR-A-05 语音提示（TTS）

| 项 | 内容 |
|---|---|
| 描述 | 关键指引与错误提醒可语音播报；可开关 |
| 处理 | 主线用预录中文语音片段 / 本地 TTS，经 Unity `AudioSource` 直接播放（零网络）；★ 网页路线可改用浏览器 `SpeechSynthesis`，见 §5.1.3 |
| **验收标准** | AC1：中文语音在目标平台可播报，首字延迟 ≤ 500ms；AC2：静音开关生效且不阻塞画面；AC3：语音资源缺失时自动降级为纯文字，无异常；AC4：**不调用任何云端 TTS**（数据不出本机 / 校内网） |
| 优先级 / 责任 | **P1** / C |
| 关联测试 | TC-38 |

#### FR-A-06 语音提问（ASR）

| 项 | 内容 |
|---|---|
| 描述 | 按手柄键录音 → Unity `Microphone` 采集 → 后端转写（faster-whisper / ASR 端点）→ 走问答；★ 网页路线下改用 `getUserMedia` + `MediaRecorder` 桥接 |
| **验收标准** | AC1：麦克风授权/占用/拒绝时回退文字输入且无报错；AC2：5 句标准指令识别率 ≥ 80%；AC3：转写失败回退文字输入；AC4：★ 仅附加路线追加静态检查 TC-39（WebGL 生产代码不得出现 `Microphone` 类） |
| 优先级 / 责任 | **P1** / C（P1 可整体砍，不影响 P0） |
| 关联测试 | TC-39 |

#### FR-A-07 服务降级与离线可用

| 项 | 内容 |
|---|---|
| 描述 | `/api` 不可达、超时、返回 5xx 时切换离线话术库 |
| **验收标准** | AC1：停掉 FastAPI 后，UC-02~UC-07 全流程可完成；AC2：3s 超时 + 重试 1 次（仅网络错误）；AC3：HUD 角落显示一次"离线模式"角标，不弹窗、不打断；AC4：连点提问不产生并发请求（单飞队列，网络面板观测）；AC5：恢复服务后无需刷新页面即可自动回到在线模式 |
| 优先级 / 责任 | **P0** / C |
| 关联测试 | TC-40、TC-41 |

---

### 3.7 功能域 OW（原 W）—— 可选附加路线：网页发布与部署

> **本章整体为 P2 可选项，不属于主线交付**。启用条件：W2 末 Go/No-Go 评估通过（主线 8 步已跑通 + 有余力 + 目标设备验完）。未启用或中途放弃时，本章全部 FR 与 TC-42~47 **不执行、不计入 §12 主验收、不影响成绩与主线里程碑**；技术内容保留，供后续学期或扩展需求 `EXT-01` 直接复用。为保持与 v2.0 的引用连续性，以下仍沿用 `FR-W-xx` 编号。

#### FR-W-01 WebGL 导出

| 项 | 内容 |
|---|---|
| 描述 | 产出可静态托管的 WebGL 构建，含自定义 WebXR 模板 |
| 处理 | 见 §10.2 构建参数表与 §10.1 检查清单 |
| **验收标准** | AC1：构建 0 error、0 个 `Missing Script`；AC2：产物包含 `index.html / Build/*.wasm / Build/*.data / Build/*.framework.js / TemplateData/`；AC3：压缩格式（gzip 或 Brotli）与 nginx `Content-Encoding` 一致，浏览器加载不报 `Unable to parse Build/*.framework.js`；AC4：产物总大小 ≤ 80 MB（gzip 后），其中 WASM ≤ 30 MB；AC5：Development Build 标志关闭、日志级别收敛为发布级；AC6：`WebGL Template = WebXR` 已设置，否则页面无"进入 VR"入口 |
| 优先级 / 责任 | **P2（可选，不计入主验收）** / C |
| 关联测试 | TC-42 |

#### FR-W-02 HTTPS 与安全响应头

| 项 | 内容 |
|---|---|
| 描述 | 全站 HTTPS；配置 WebXR / 跨源隔离所需响应头 |
| 处理 | 见 §6.5 头表与 §10.5 nginx 配置 |
| **验收标准** | AC1：`curl -I https://<校内域名>/` 返回下表全部头且值精确；AC2：浏览器控制台 `self.crossOriginIsolated === true`；AC3：证书有效（浏览器无"不安全"警告）；AC4：`http://` 访问 301 跳 `https://`；AC5：开启 COEP 后所有静态资源均加载成功，Network 面板 0 条 `blocked by COEP`；AC6：`navigator.xr?.isSessionSupported('immersive-vr')` 在头显浏览器返回 `true` |
| 优先级 / 责任 | **P2（可选，不计入主验收）** / C |
| 关联测试 | TC-43 |

| 响应头 | 值 | 作用 | 缺失症状 |
|---|---|---|---|
| `Cross-Origin-Opener-Policy` | `same-origin` | 跨源隔离条件之一 | `SharedArrayBuffer is not defined` |
| `Cross-Origin-Embedder-Policy` | `require-corp` | 跨源隔离条件之一；限制跨域子资源 | 头显会话/线程异常；CDN 资源被拦 |
| `Cross-Origin-Resource-Policy` | `same-origin`（静态资源显式声明） | 配合 COEP | 资源被 COEP 拦截 |
| `Permissions-Policy` | `xr-spatial-tracking=(self), microphone=(self)` | 允许沉浸会话与麦克风（iframe 场景必需） | iframe 内 WebXR 被拒 |
| `Content-Security-Policy` | `default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; connect-src 'self'` | 允许 WASM 实例化，禁止外链 | Unity 加载被 CSP 拦 |
| `Content-Encoding` | `gzip` / `br`（按产物实际） | 正确解压 Unity 构建 | 白屏 / 解析错误 |
| `Content-Type` | `.wasm → application/wasm` | WASM 流式编译 | 回退到慢速解析 |
| `Cache-Control` | `Build/*` 长期缓存；`index.html` `no-cache` | 版本更新可控 | 旧版本缓存不更新 |

#### FR-W-03 同源 API 反向代理

| 项 | 内容 |
|---|---|
| 描述 | nginx 将 `/api` 反代到同机 FastAPI（8000），Ollama 仅监听 `127.0.0.1:11434` |
| **验收标准** | AC1：前端代码中**不存在任何 `http://` 绝对地址**（静态扫描 TC-44）；AC2：`POST /api/v1/assistant/ask` 返回 200 且无 CORS 报错、无 Mixed Content 报错；AC3：`GET /api/v1/health` 返回模型状态；AC4：从校外无法直连 8000 / 11434 端口（防火墙/监听地址验证 TC-45）；AC5：Ollama 未配置 `OLLAMA_HOST=0.0.0.0` |
| 优先级 / 责任 | **P2（可选，不计入主验收）** / C |
| 关联测试 | TC-44、TC-45 |

#### FR-W-04 校内 HTTPS 链接可访问

| 项 | 内容 |
|---|---|
| 描述 | 在校内网络环境通过 HTTPS 链接直接游玩，无需安装与配置 |
| **验收标准** | ★ 仅附加路线：AC1：校内 3 台不同设备（PC Chrome、PC Edge、头显浏览器）均可打开并完成 UC-02；AC2：首屏加载（校园网 100 Mbps）≤ 15s；AC3：URL 为可读域名或校内 IP + 有效证书，非 `localhost`；AC4：答辩现场**不依赖 USB 线、不依赖 `adb`、不依赖任何客户端预装**；AC5：刷新页面后进度按设计重置，无残留脏状态 |
| 优先级 / 责任 | **P2（可选，不计入主验收）** / C |
| 关联测试 | TC-46 |

#### FR-W-05 部署流水线与回滚

| 项 | 内容 |
|---|---|
| 描述 | 一条命令完成构建产物上传、版本标记与回滚 |
| 处理 | 见 §10.6、配套协作规范 §9 |
| **验收标准** | AC1：`deploy.bat` / `deploy.sh` 单命令发布，包含产物校验与版本号写入；AC2：每次发布生成 `releases.json` 一条记录（版本/时间/commit hash/操作人）；AC3：可回滚到上一版本且 2 分钟内生效；AC4：发布过程不需要停服超过 10s（先传新目录再切软链） |
| 优先级 / 责任 | **P2（可选，不计入主验收）** / C |
| 关联测试 | TC-47 |

---

### 3.8 功能域 S —— 系统通用

| 编号 | 需求 | 验收标准 | 优先级 | 责任 |
|---|---|---|---|---|
| FR-S-01 | 主菜单 / 开始 / 设置 / 重玩 | AC1：菜单→装机→结算→重玩闭环无卡死；AC2：设置项（音量、画质、AI 开关、TTS 开关）即时生效并持久化 | P0 | A |
| FR-S-02 | 世界空间 HUD | AC1：8 步常驻提示、评分、步骤号可见；AC2：AI 面板位于左手侧 0.4m、不遮挡正视工作台；AC3：0.5m 距离可读 | P0 | A（实现）/ B（视觉） |
| FR-S-03 | 音效与反馈 | AC1：抓/放、吸附咔哒、卡扣、错误蜂鸣、风扇、POST、环境音 8 组齐备；AC2：目标平台音频无延迟、无爆音（★ 网页路线另需首次交互后启动 AudioContext） | P0 | B |
| FR-S-04 | 会话日志与埋点 | AC1：每步耗时、错误类型、AI 来源与延迟写入 `logs/*.jsonl`；AC2：可导出 CSV 供实验报告出图；AC3：不采集任何个人身份信息 | P1 | C |
| FR-S-05 | 设置页服务状态 | AC1：显示在线/离线、模型名、promptVersion；AC2：显示当前构建版本与 commit hash（答辩核对用） | P1 | C |
| FR-S-06 | 无障碍与舒适度 | AC1：支持坐姿/站姿高度偏移 1.5–1.9m；AC2：可关闭头部晃动与震动；AC3：桌面模式全程键鼠可达 | P1 | A |

### 3.9 非功能需求

| 编号 | 类别 | 指标 | 目标值 | 测量方式 |
|---|---|---|---|---|
| NFR-01 | 性能 | 桌面模式帧率 | ≥ 60fps 占运行时长 90% | Unity Profiler / Stats |
| NFR-02 | 性能 | 头显帧率 | ≥ 72fps（按设备刷新率）；最低 ≥ 60fps | 设备帧率工具 + 录屏 |
| NFR-03 | 性能 | 场景加载 | ≤ 10s（原生构建冷启动） | 启动计时 |
| NFR-04 | 性能 | 单帧 GC Alloc | 0（对象池 + 缓存 Transform） | Unity Profiler |
| NFR-05 | 性能 | Draw Call / 三角面 | ≤ 120 / ≤ 150k | Profiler Rendering |
| NFR-06 | 性能 | 规则判定耗时 | p95 ≤ 2ms | 100 次采样 |
| NFR-07 | 可靠性 | 连续运行 | 20 min 无崩溃、无内存持续增长 | 长稳测试 TC-48 |
| NFR-08 | 可靠性 | AI 服务不可用 | 教学闭环 100% 可完成 | TC-40 |
| NFR-09 | 兼容性 | 运行模式 | PC VR 头显（SteamVR / OpenXR，型号见附录 F 第 2 项）+ 桌面降级双路径通过 UC-01~UC-05 | 环境矩阵 §9.2 |
| NFR-10 | ★ 安全（可选） | 传输 | **仅附加路线**：全站 HTTPS，无 Mixed Content、无外链资源 | TC-43/44 |
| NFR-11 | 安全 | 本地服务 | 后端默认绑定 `127.0.0.1`；不向公网暴露无鉴权端口（★ 附加路线由 nginx 收敛到 443） | TC-45 |
| NFR-12 | 隐私 | 数据 | 问答与日志不出校内服务器；不向第三方云 API 发送 | 网络抓包抽查 |
| NFR-13 | 可维护性 | 规则/文案数据化 | 新增零件、步骤、错误、问答均不改核心代码 | TC-27 扩展性验证 |
| NFR-14 | 可维护性 | 契约 | `stepIndex` 1–8 前后端双向强校验并写入 OpenAPI | TC-30 |
| NFR-15 | ★ 体积（可选） | WebGL 产物 | ≤ 80 MB（gzip 后），**仅附加路线** | 构建产物统计 |

> ★ 标记项仅适用于可选网页路线；**主线 NFR 不包含任何浏览器 / HTTPS / WASM 指标**。

### 3.10 范围界定

**In Scope**：固定工作台工位（无自由行走）；8 步标准流程；抓取/旋转/吸附/碰撞；4 类错误检测；AI 机器人助手（文字 P0、语音 P1）；评分结算；**Unity 原生 VR 构建、桌面降级与离线兜底**。**可选附加（OW，P2）**：WebGL + WebXR 网页发布、HTTPS 安全头、同源反代 AI 服务。

**Out of Scope（答辩主动说明取舍）**：真实螺丝拧紧、硅脂涂抹、BIOS/系统安装、软体线缆物理、手部追踪、多人联机与排行榜、商业经营玩法、用户账号体系、向量数据库、云端大模型 API、手机端适配。**网页发布未启用时不产生任何浏览器适配工作**（含 URP 强制迁移、jslib 桥、安全头配置）。

### 3.11 需求追溯矩阵（节选，完整表见附录 E）

| FR | 模块 | 责任 | 优先级 | 测试用例 | 里程碑 |
|---|---|---|---|---|---|
| FR-V-01 | XR 会话与运行模式管理 | A | P0 | TC-01~03 | M1 |
| FR-V-04 | 吸附与碰撞校验 | A | P0 | TC-09, 20~25 | M2 |
| FR-L-02 | 正确装配校验 | A | P0 | TC-20~25, 28, 40 | M2 |
| FR-L-03 | 顺序判断 | A / C | P0 | TC-29, 30 | M2 |
| FR-L-04 | 成功判定 | A / B | P0 | TC-31, 40 | M3 |
| FR-A-04 | 知识问答 | C | P0 | TC-36, 37 | M3 |
| FR-A-07 | 服务降级 | C | P0 | TC-40, 41 | M5 |
| FR-W-01 | ★ WebGL 导出（可选） | C | **P2** | TC-42 | M4+（可选） |
| FR-W-02 | ★ HTTPS 与安全头（可选） | C | **P2** | TC-43 | M4+（可选） |
| FR-W-03 | ★ 同源反代（可选） | C | **P2** | TC-44, 45 | M4+（可选） |
| FR-W-04 | ★ 校内可访问（可选） | C | **P2** | TC-46 | M5+（可选） |

---

## 4 总体设计

### 4.1 三条设计原则

1. **判定归规则，讲解归 AI**：装没装对由 C# 确定性规则判定（坐标/角度/依赖）；AI 只负责翻译成人话、回答提问、写评语。理由：LLM 幻觉导致判定错一次，产品即不可信；"讲得好不好"容错率高。
2. **渐进增强，AI 挂了也能玩完**：本地文案 0ms 先出，AI 结果到达再追加；后端宕机时退化为纯离线教学模拟器，功能闭环完整。
3. **客户端零网络依赖、数据可本地闭环**：装配判定与兜底话术全在 Unity 工程内；AI 后端可本机 / 局域网部署，也可整体关闭。这样头显、桌面、断网、无服务器四种场景都能演示；**网页发布只是可选的一层外壳，不参与核心架构决策**。

### 4.2 分层架构

```
┌──────────────────────────────────────────────────────────────┐
│ ① Unity 客户端（主线，唯一必交付）                              │
│  ┌────────────────────────────────────────────────────────┐  │
│  │ XR 层：OpenXR / SteamVR + XR Interaction Toolkit         │  │
│  │        XRInputBridge（IXRInputSource）← 抓握/射线/震动   │  │
│  │ 业务层：AssemblyFlowController / ValidationService       │  │
│  │        AssemblySocket / PostCheckService / ScoringSystem │  │
│  │ 表现层：World Space HUD / RobotController / Audio / VFX  │  │
│  │ 助手层：AssistantPanel / FallbackLibrary（本地，零网络）  │  │
│  │ 网络层：AIChatClient ── ServerConfig.BaseUrl（可关闭）    │  │
│  └────────────────────────────────────────────────────────┘  │
│  运行形态：Win x64 原生构建（PC VR）/ 桌面降级 / Editor        │
└──────────────┬───────────────────────────┬───────────────────┘
               │ HTTP（可选，可整体关闭）    │ ★ 可选附加路线（OW）
               │                           ▼
┌──────────────▼──────────────┐   ┌──────────────────────────────┐
│ ② FastAPI（本机/局域网 8000） │   │ ★ WebGL 导出 + HTTPS + 安全头  │
│  ask/explain/finish/health    │   │   nginx 同源反代 /api → ②     │
│  PromptBuilder / Knowledge    │   │   仅 W2 末 Go/No-Go 通过后启用 │
│  Cache / SingleFlight / 日志  │   │   失败即整体放弃，不影响 ①     │
└──────────────┬──────────────┘   └──────────────────────────────┘
               │ 127.0.0.1:11434
┌──────────────▼──────────────────────────────────────────────┐
│ ③ Ollama（本地推理，仅回环监听；可替换为 Mock / 离线话术）     │
└──────────────────────────────────────────────────────────────┘
```

**为什么保留第 ② 层、却不让主线依赖它（答辩必问）**：① 判定与装机闭环完全在 ① 内，后端挂掉仍可玩完；② 提示词与知识库不随客户端产物下发；③ 统一缓存、限流、单飞与日志，便于评测；④ 换模型无需重新构建客户端；⑤ `BaseUrl` 可配置，本机 / 局域网 / 同源反代三种接法都兼容，**网页路线只是其中一种部署形态，而非架构前提**。

### 4.3 模块划分与所有权

| 模块 | 目录 | 单一所有者 | 对外接口 |
|---|---|---|---|
| 交互与规则 | `client/Assets/_Project/Scripts/Core/` | A | `PlaceResult`、步骤事件、`IAskClient` |
| XR 接入与输入抽象 | `Scripts/Core/Input/` + `ProjectSettings/XR*` | A | `XRInputBridge`、运行模式事件（★ 网页适配层为可选目录 `Assets/WebGLTemplates/`） |
| UI 程序 | `client/Assets/_Project/Scripts/UI/` | A | HUD/菜单/结算控制器 |
| 美术资源 | `client/Assets/_Project/Art/` `Prefabs/` | B | 预制体 + `.meta` + 尺寸规范 |
| 助手交互与前端 | `client/Assets/_Project/Scripts/Assistant/` | C | `AssistantPanel`、`RobotController` |
| 网络客户端 | `client/Assets/_Project/Scripts/Net/` | C | `AIChatClient`、`ApiModels`、`ServerConfig` |
| 数据与话术 | `client/Assets/_Project/Data/` | A（结构）/ C（文案导出） | `PartDefinition` / `StepDefinition` / `FallbackLibrary` |
| 后端服务 | `server/` | C | 5 个 REST 端点（4 个 P0 + 1 个 P1） |
| 构建与发布 | `scripts/` `deploy/` | C | **主**：原生构建脚本与产物清单；★ 可选：nginx 配置与网页发布脚本 |

> 目录即边界，与配套协作规范的分支权限一一对应；不跨目录改代码，是三人并行不冲突的根本手段。

### 4.4 关键数据流

**（A）装配判定（本地，零网络）**
```
抓取零件 → 进入 Socket 触发半径 → 幽灵预览
  → 计算 Δd / Δθ / 依赖 / 顺序
  → PlaceResult(accepted | reason)
  → [接受] 150ms Lerp 吸附 + 咔哒音 + 震动 + 状态机前进一步
  → [拒绝] 红闪 + 错误音 + 本地文案(0ms) ─┬→ UI 立即显示
                                          └→ 异步 POST /api/v1/assistant/explain
                                               → ≤3s 到达则追加 AI 解释；超时静默放弃
```

**（B）主动问答（本机 / 局域网，可配置）**
```
唤起面板 → 中文输入（原生 InputField / 虚拟键盘）/ 快捷问题 / 语音(P1)
  → AIChatClient 单飞队列 + 1.5s 去重
  → POST {BaseUrl}/api/v1/assistant/ask（服务不可达时直接走本地话术库）
  → FastAPI 检索知识条目 → 拼 Prompt → Ollama → 清洗/限长 60 字
  → {answer, source, fallback, latencyMs, model}
  → 气泡逐字显示 + 机器人切"说话"态
  → 超时/5xx → 离线话术库 + HUD "离线模式"角标（不弹窗）
```

**（C）启动与进入 VR（主线）**
```
启动 Unity 构建 / Editor Play
  → 加载 Workbench 场景 → 初始化 XR loader
  → 检测设备：成功 → 启用 XR Rig 与双眼渲染
              失败 → 桌面模式（键鼠 + 固定相机）
  → 本地加载 8 步 StepDefinition + 兜底话术库（零网络）
  → 进入工作台；AI 服务按需异步连接，失败静默降级
```

---

## 5 详细设计

### 5.1 XR 交互层详细设计（A，主线）

#### 5.1.1 会话状态机

| 状态 | 进入条件 | 可迁移至 | 守卫条件 |
|---|---|---|---|
| `Idle` | 场景加载完成 | `Initializing` / `Desktop` | 用户选择"进入 VR"且设备可用；否则 `Desktop` |
| `Initializing` | 启动 XR loader | `Immersive` / `Desktop` / `Failed` | loader 初始化成功且 `XRSettings.isDeviceActive` 为 true |
| `Immersive` | XR 会话建立 | `Idle` | 用户退出 / 设备断连 / 应用暂停 |
| `Desktop` | 无设备 / 主动切换 / 初始化失败 | `Idle` | 用户点"返回" |
| `Failed` | loader 异常 | `Desktop` | 捕获异常并写日志，不弹窗阻断 |

#### 5.1.2 输入抽象

业务代码**只允许**依赖 `XRInputBridge` 提供的 `IXRInputSource` 接口，不得直接引用 OpenXR、设备 SDK 或浏览器 API。这样换头显、换输入设备、或启用/放弃网页路线，都不需要重写判定与交互业务（应急预案 R-01）。

```
interface IXRInputSource {
  HandState GetHand(HandSide side);   // pose, grip, trigger, primary, thumbstick
  void Pulse(HandSide side, float amplitude, int durationMs);
}
enum HandSide { Left, Right }
```

#### 5.1.3 ★ 可选附加路线：WebGL / WebXR 适配层（未启用则不实施）

> 以下 jslib 桥**仅在 §3.7 附加路线启用时需要**；主线使用 Unity 原生输入、音频与网络 API，不引入任何 `.jslib`，也不做 URP 强制迁移。

| 桥 | 用途 | 关联 FR |
|---|---|---|
| `XRBoot.jslib` | 会话请求、会话事件回调、全屏、可见性 | FR-V-01 |
| `ImeBridge.jslib` | 隐藏 `<input>` 承接 IME 组合输入，回传中文字符串 | FR-A-04 |
| `MicBridge.jslib` | `getUserMedia` + `MediaRecorder`，回传音频 Blob | FR-A-06 |
| `TtsBridge.jslib` | `SpeechSynthesis` 中文播报 | FR-A-05 |

> **★ WebGL 平台限制清单（仅附加路线适用，必须写入附加路线开发规范）**：`Microphone` 类不可用；`System.Threading` 默认不可用（除非开启 WASM 线程 + COOP/COEP）；禁止 `Socket`；文件 I/O 走 IndexedDB；网络请求须为同源相对路径或 HTTPS 绝对地址；`JsonUtility` 不支持字典/嵌套数组，改用 Newtonsoft.Json；异步用协程/UniTask 而非阻塞 `Task.Wait`。

### 5.2 装机规则引擎详细设计（A）

#### 5.2.1 核心数据结构

| 类型 | 关键字段 | 说明 |
|---|---|---|
| `PartDefinition` | `partId`, `displayName`, `category`, `targetSocketIds[]`, `mesh`, `collider`, `pivot`, `infoCard`, `tolerancePreset` | 数据驱动，新增零件只加数据 |
| `SocketDefinition` | `socketId`, `stepIndex`, `acceptPartIds[]`, `worldAnchor`, `forwardAxis`, `posToleranceCm`, `rotToleranceDeg`, `requires[]`, `latchRequired` | 插槽与依赖 |
| `StepDefinition` | `stepIndex (1–8)`, `title`, `hint`, `why`, `requiredSockets[]`, `nextOnSuccess` | 步骤状态机配置 |
| `ErrorRecord` | `stepIndex`, `errorType`, `partId`, `timestamp`, `resolved` | 结算与 AI 上下文 |
| `SessionResult` | `sessionId`, `score`, `durationSec`, `errors[]`, `hintsUsed`, `aiSourceCounts` | 结算与埋点 |
| `PlaceResult` | `accepted`, `reason`, `socketId`, `Δd`, `Δθ` | 判定输出，UI 与日志共用 |

`errorType ∈ { wrong_socket, orientation, order, dependency, not_fully_inserted, missing_part, out_of_range }`

#### 5.2.2 8 步流程（**v2.0 冻结，`stepIndex` 契约**）

> v2.0 采用**符合真实装机物理顺序**的流程：大件先在机箱外预装再入箱，避免"主板已入箱再压 CPU"这一在真机上难以操作且易损件的做法。此变更属教学正确性修正，答辩时须主动说明。

| stepIndex | 步骤 | 关键动作 | 校验点 | 与 v1.1 编号映射 |
|---|---|---|---|---|
| 1 | 主板预装 CPU | 抬压杆 → 三角对齐 → 放入 → 压杆下压 | 旋转误差 < 15°；方向反拒绝 | v1.1 步骤 2 |
| 2 | 装内存 ×2 | 缺口对齐 → 两端压到咔哒 | 缺口方向 + 是否到底；A2/B2 槽 | v1.1 步骤 4 |
| 3 | 装 M.2 SSD | 斜插 30° → 压平 | 角度由 30° 收敛至 0° | v1.1 步骤 5 |
| 4 | 装散热器 | 对准 4 扣具孔位 → 压下 | 依赖：步骤 1 已完成 | v1.1 步骤 3 |
| 5 | 主板入箱 | 对准机箱铜柱位 → 落位 | 位置容差 ±3cm，螺孔对齐 | v1.1 步骤 1 |
| 6 | 装电源 + 接线 | 电源入位 → 24pin → 8pin CPU 供电 | 线缆两端均吸附才计完成 | v1.1 步骤 7 |
| 7 | 装显卡 | 对准 PCIe → 压入 → 卡扣锁 | 必须触发 latch 反馈 | v1.1 步骤 6 |
| 8 | 开机自检（POST） | 按机箱电源键 | 前 7 步全对 → 演出；否则错误定位 | 不变 |

**契约冻结规则**：`stepIndex` 是客户端与后端之间唯一的位置约定，取值范围 1–8。后端 `models.py` 以 `Field(ge=1, le=8)` 强校验，知识库 `steps.json` / `errors.json` / `faq.json` 的 `stepIndex` 必须与之严格一致。**任何一端调整顺序，必须同步三处并跑 TC-30**，否则会出现"问内存却答散热器"的答非所问。

#### 5.2.3 吸附容差表

| 零件 | 位置容差 | 角度容差 | 附加条件 |
|---|---|---|---|
| 主板 / 电源 | 5 cm | 20° | 铜柱位对齐 |
| CPU / 内存 / SSD | 2 cm | 15° | 防呆缺口方向正确 |
| 显卡 | 3 cm | 12° | latch 触发 |
| 线缆接头 | 4 cm | 25° | 两端均吸附 |
| 散热器 | 3 cm | 15° | 步骤 1 已完成 |

> 容差取"宽容"策略：教学产品的失败点是挫败感，不是难度。

#### 5.2.4 判定伪代码

```
PlaceResult Validate(part, socket, handPose):
    if socket == null or not socket.InRange(handPose): return Reject(out_of_range)
    if part.partId not in socket.acceptPartIds:      return Reject(wrong_socket)
    if AngleBetween(part.forward, socket.forwardAxis) > socket.rotToleranceDeg:
                                                        return Reject(orientation)
    if Distance(part.pivot, socket.worldAnchor) > socket.posToleranceCm:
                                                        return Reject(out_of_range)
    if not AllDone(socket.requires):                  return Reject(dependency)
    if socket.stepIndex != Flow.CurrentStep:          return Reject(order)
    if socket.latchRequired and not LatchTriggered:   return Reject(not_fully_inserted)
    return Accept(socket.socketId)
```

#### 5.2.5 不实现螺丝的理由

真实螺丝需"对准 + 旋转多圈 + 施力"，主流 VR 手柄普遍无力矩反馈，体验差且极易挫败。改为卡扣/免工具，并在信息卡注明"真实装机此处需要螺丝"，教学目的达成而体验成本为零。

### 5.3 AI 机器人助手详细设计（C）

#### 5.3.1 世界空间布局

| 元素 | 位置 | 约束 |
|---|---|---|
| 工作台 | 正前方 0.45m，台面 75cm | 所有可交互物在肩部以下 |
| 零件盒 | 右侧 0.35m | 可交互物最小尺寸 ≥ 2cm |
| 机器人 | 工作台右后侧，不进入正视 60° 视锥 | 三态动效 |
| AI 面板 | 左手侧 0.4m，胸口高度，0.5×0.35m，倾角 15° 朝上 | **绝不置于正前方**，避免遮挡装机动作 |

#### 5.3.2 三种服务模式（可插拔，与发布形态解耦）

| 模式 | 场景 | 客户端请求 | 后端 | 是否 P0 |
|---|---|---|---|---|
| **A. 本地 / 局域网服务（默认）** | 单机演示 / 校内答辩 | `POST {BaseUrl}/api/v1/...`（`ServerConfig.BaseUrl` 可配置，默认 `http://127.0.0.1:8000`） | FastAPI(8000) → Ollama(11434) | ✅ |
| **B. 纯前端离线** | 后端停止 / 单机演示 | 不发请求 | 无 | ✅（降级路径） |
| **C. 本机 Mock** | W1 联调 / A 不等 C | 同上，指向本机 Mock 服务 | FastAPI `MOCK_MODE=true` | ✅（开发期） |

> **★ 仅当启用网页附加路线时**：生产页面为 HTTPS，硬编码 `http://` 必被 Mixed Content 拦截，须改为同源相对路径 `/api/v1/...` 并由 nginx 反代（静态扫描 TC-44）。**主线原生客户端不受此约束**，但仍建议统一经 `ServerConfig` 配置，便于一键切换三种模式。

#### 5.3.3 渐进增强时序

```
错误发生 ──0ms──> 本地文案 + 红闪 + 错误音（永远可见）
      └──异步──> POST /api/v1/assistant/explain
                    ├─ ≤3s 成功 → 气泡下方追加"为什么"解释（带淡入）
                    ├─ 超时/5xx → 静默放弃，保留本地文案
                    └─ 不可达 → HUD 一次性"离线模式"角标
```

#### 5.3.4 API 契约（W1 冻结，之后只加字段不删改）

| 端点 | 方法 | 请求关键字段 | 响应关键字段 |
|---|---|---|---|
| `/api/v1/assistant/ask` | POST | `sessionId`, `stepIndex(1–8)`, `question`, `context{installedParts[], lastError}` | `answer`, `source`, `fallback`, `latencyMs`, `model` |
| `/api/v1/assistant/explain` | POST | `sessionId`, `stepIndex`, `errorType`, `partId` | `explanation`, `cause`, `source`, `fallback`, `latencyMs` |
| `/api/v1/session/finish` | POST | `sessionId`, `score`, `durationSec`, `errors[]` | `comment`, `tips[]`, `source` |
| `/api/v1/health` | GET | — | `status`, `model`, `ollamaReachable`, `warmedUp`, `mockMode`, `promptVersion`, `avgLatencyMs`, `queueDepth` |
| `/api/v1/assistant/speak` | POST（P1） | `text` | `audioUrl` 或 `useBrowserTts: true` |

`source ∈ { ai, cache, mock, fallback }`；`promptVersion` 用于答辩现场核对代码版本。

示例：

```json
// POST /api/v1/assistant/ask
{"sessionId":"s_20261203_1530","stepIndex":2,
 "question":"内存插哪两个槽",
 "context":{"installedParts":["case","mb","cpu"],"lastError":null}}
// 200
{"answer":"优先插 A2/B2，中间隔一个槽，才能跑双通道。",
 "source":"ai","fallback":false,"latencyMs":1420,"model":"qwen2.5:7b-instruct"}
```

#### 5.3.5 知识库与防幻觉

| 项 | 做法 |
|---|---|
| 规模 | 8 条步骤原理 + 33 条错误规则 + 11 条 FAQ（现状，可扩展） |
| 存储 | `server/app/knowledge/{steps,errors,faq}.json`，热加载 |
| 检索 | **意图路由**：越界/选购类直接拒答 → 故障类走错误库 → 同步骤 FAQ → 步骤要点；FAQ 与错误库统一打分取更贴题者 |
| 为什么不上向量库 | 50 条量级下 embedding 是过度设计；规则检索可解释、可调试、零额外依赖，答辩时讲得清 |
| 防幻觉三件套 | ① 检索到的标准答案作为【参考资料】注入 ② 明确要求"资料没有就说不知道" ③ 输出硬限 60 字 + `temperature=0.3` + `num_predict≤160` |
| 评测局限（诚实声明） | 自动 24 题评测是"规则引擎用同一套标签自己考自己"，**只能证明没答错人，不能证明答得好**；必须附 2 人独立人工评分表 |

#### 5.3.6 延迟与降级预算

| 端点 | 目标 | 超时 | 超时后 |
|---|---|---|---|
| `/ask` | p95 ≤ 3s | 3s | `fallback:true` + 离线话术，HUD 标离线 |
| `/explain` | p95 ≤ 2s | 3s | 静默放弃增强，本地文案已在屏 |
| `/finish` | ≤ 8s | 8s | 规则模板拼接评语 |
| `/health` | < 100ms | 1s | — |

缓存 `key = sha1(stepIndex|question|errorType)`，TTL 10 min，LRU 200；单飞信号量保证同一时刻最多 1 个在途 LLM 请求；客户端 1.5s 去重。`warmup.py` 在启动时预热模型，避免冷启动 20s+。

---

## 6 技术方案与选型论证

### 6.1 技术栈总表

| 层 | 选型 | 版本/说明 |
|---|---|---|
| 引擎 | Unity | 2022.3.62f3c1（现有工程） |
| 渲染管线 | URP（建议）/ Built-in（现有） | 主线不强求迁移；**仅当启用网页路线时**，WebXR Export ≥0.20.0 要求 URP，见 §6.2 |
| 构建平台（已拍板） | **PC VR：Windows Standalone x64** | 附录 F 第 7 项已定；产物为 `.exe` + `<Name>_Data/`；不构建 Android / PICO APK |
| XR 接入（主线） | **XR Plug-in Management + OpenXR provider（SteamVR 运行时）+ XR Interaction Toolkit** | Unity 2022.3 官方支持；Standalone 平台勾选 OpenXR，loader 列表仅保留 OpenXR；provider 与 XRI 版本写入 `packages-lock.json`，W1 空场景验证 |
| ★ 网页桥接（可选） | `com.de-panther.webxr` + `webxr-interactions` | 仅附加路线启用时安装；OpenUPM，Apache-2.0，实验性 |
| 交互框架 | **XR Interaction Toolkit（XRI）** | 与自写 `GrabbablePart` / `AssemblySocket` 组合；桌面降级共用同一判定路径 |
| 模型导入 | glTFast 6.14.1（已装） | 原生平台异步加载；★ 网页路线另需处理进度与跨域 |
| UI | UGUI + World Space Canvas | VR 下比 UI Toolkit 稳；桌面模式复用同一 Canvas |
| JSON | Newtonsoft.Json | `JsonUtility` 不支持字典/嵌套数组 |
| 网络 | `UnityWebRequest` + `ServerConfig.BaseUrl` | 可配置、可关闭；★ 网页路线强制同源相对路径 |
| ★ 静态服务（可选） | nginx | HTTPS 终结 + 安全头 + `/api` 反代，仅附加路线 |
| 后端 | Python 3.11 + FastAPI + uvicorn + Pydantic v2 + httpx | `.gitignore` 已预留 Python 段 |
| 推理 | Ollama `/api/chat`，`qwen2.5:7b-instruct`（主）/ 3b（低配） | 仅监听 127.0.0.1:11434 |
| 存储 | 无数据库；内存 dict + `logs/*.jsonl` | 会话量极小 |
| ★ 证书（可选） | 校内域名证书 / Let's Encrypt | 仅附加路线；自签证书不用于答辩 |

### 6.2 关键选型对比（答辩论证表）

| 决策点 | 候选 A | 候选 B | 选定 | 理由 |
|---|---|---|---|---|
| 主 VR 形态 | Unity 原生 XR（OpenXR + XRI） | 改用 Three.js / Babylon.js 重写网页 VR | **A** | 课程要求是**在 Unity 上做 VR 游戏**；保留现有工程、C# 规则引擎与 glb 资产，B 需全量重写且脱离 Unity |
| 目标设备 | **PC VR（Windows / OpenXR + SteamVR）** | 一体机（Android / PICO SDK，独立 APK） | **A（2026-12-03 组内拍板）** | ① 现有 `client/` 即 Windows / Unity 2022.3 工程，OpenXR 是官方支持路径，W1 空场景即可验证，无需 Android 构建环境与厂商 SDK；② B 受移动算力与散热预算约束，须重做减面、烘焙与分辨率方案，还要额外维护设备分发与 `adb` 调试链路；③ PC VR 自带桌面降级，答辩现场借不到头显仍可完整演示（R-01 / R-14）；④ 一体机移入 §13 扩展预留，不占本期排期 |
| 网页发布 | 启用 WebGL / WebXR 附加路线 | 整体放弃 | **待 W2 末 Go/No-Go** | 网页是附带演示通道，不是项目目标；Unity 官方不支持 WebXR、社区包实验性，主线进度紧张即放弃，不影响验收 |
| 渲染管线 | URP | Built-in | **主线保留 Built-in；启用网页路线时迁 URP** | 桥接包硬性要求只约束可选路线，不倒逼主线改造 |
| AI 接入 | `ServerConfig.BaseUrl` 可配置直连 | 浏览器同源 `/api` 反代 | **A（主线）；B 仅附加路线** | 原生客户端无 Mixed Content / CORS 约束，配置更简单 |
| AI 部署 | 校内服务器 Ollama | 云端大模型 API | **本地 Ollama** | 数据不出校内网；无密钥泄露；答辩亮点 |
| TTS | 本地预录语音 / 后端合成 | 浏览器 SpeechSynthesis | **A（P1）** | 主线不依赖浏览器能力；B 仅在网页路线启用时考虑 |
| ★ 压缩（可选） | Brotli | Gzip | **Brotli（nginx 支持时）** | 仅网页路线；须正确配 `Content-Encoding` |

### 6.3 现有资产盘点

- `resource/` 下 10 个 glb：`pc-case` `motherboard` `cpu` `cpu-cooler` `graphics-card` `power-supply-unit` `ssd` `ethernet-cable` `gaming-pc` `mouse-pad`，合计约 17 MB。
- **性能与优化约束**：主线按 VR 实时渲染预算执行（单件 ≤ 8k 面、机箱 ≤ 15k、合并材质、烘焙光照、纹理 ≤ 1024）；★ 若启用网页路线，额外受 WASM 堆内存限制，需把产物压到 ≤ 80 MB（gzip 后），见 §10.2。
- 缺口：内存条（RAM）需 B 自制；pivot/朝向需统一到插入点、`+Z` 朝插入方向。
- 现有 `client/Assets/` 只有 `Scenes/` 与 `resources/`，无脚本；`client/Assets/_Project/Scripts/{Net,Assistant,Debug}` 已由 C 在 `c/server` 分支提交。
- `server/` 在 `main` 分支仅有占位 `server.md`；完整后端在 `c/server` 分支（9 个提交、48 文件）。

### 6.4 性能预算（主线 VR；★ 网页路线见 §10.2）

| 项 | 预算 | 手段 |
|---|---|---|
| 帧率 | 头显 ≥ 72fps（最低 60fps）；桌面 ≥ 60fps | 减面、静态合批、GPU Instancing、关闭后处理 |
| Draw Call | ≤ 120 | 材质合并 |
| 三角面 | ≤ 150k 全场景 | 单件 ≤ 8k |
| 实时灯光 | 0 | 烘焙 + Light Probe + 假阴影 |
| 内存 | 峰值 ≤ 2GB（原生）；★ WebGL 初始堆 ≤ 512MB | 关闭 Development Build、资源按需加载 |
| 单帧 GC | 0 Alloc | 对象池、缓存 Transform、避免 LINQ |
| 并发 LLM 请求 | 1 | 单飞队列 |

> 帧率目标按目标头显刷新率设定；桌面降级按 60fps 验收。**★ 网页路线若帧率不达标，直接放弃该路线，不倒逼主线降画质**（R-04）。

### 6.5 安全与合规设计

| 项 | 措施 |
|---|---|
| 传输 | 主线：客户端 ↔ 后端走本机 / 局域网 HTTP，可不联网；★ 附加路线：全站 HTTPS，80 → 301 → 443 |
| 端口 | 仅 443 对外；8000 / 11434 绑定 `127.0.0.1` |
| 模型接口 | 不设 `OLLAMA_HOST=0.0.0.0`；不经 nginx 暴露 |
| 密钥 | 无第三方 API Key；`.env` 不进仓库 |
| 提示词 | 仅存服务端，不随客户端产物下发 |
| 日志 | `logs/*.jsonl` 不采集姓名/学号等个人信息；不进仓库 |
| 许可 | 主线依赖（XRI / glTFast / Ollama）许可声明随交付物保留；★ 网页路线另需 WebXR Export（Apache-2.0） |
| 隐私 | 语音录音仅在内存中转写，不落盘、不出校内网 |

---

## 7 项目组织与分工

### 7.1 角色定义

> 沿用仓库既有 A / B / C 代号与分支名（`a/client` / `b/art` / `c/server`），避免改名成本；但按本次要求**明确区分程序、美术、交互与部署**三条职能线，并写清边界。

| 代号 | 职能线 | 一句话职责 | 主战场 | 分支 |
|---|---|---|---|---|
| **A** | **程序（客户端 / 引擎）** | 手能抓住、能对准、判得对、跑得动 | `Scripts/Core` `Scripts/UI` `Scripts/Core/Input` `ProjectSettings/XR*` | `a/client` |
| **B** | **美术（资产 / 表现）** | 场景像真工作台、机器人有人格、数值达标 | `Art/` `Prefabs/` `Audio/` `Scenes/` 视觉 | `b/art` |
| **C** | **交互设计 / AI 助教 / 集成构建** | 交互规格与助教会说话，且构建包在答辩现场一定跑得起来 | `Scripts/Assistant` `Data/Fallback` `server/` `scripts/` `docs/` | `c/server` |

**边界划分原则**：按"**是否涉及网络与构建发布**"切分——所有 HTTP 请求、API 契约、后端、构建脚本与服务器配置归 C；所有本地判定与场景逻辑归 A；所有视觉与音频资产归 B。A 只调用 `AIChatClient` 的方法，不关心其内部实现。★ 网页附加路线由 C 牵头、A 提供输入抽象，但不改变主线边界，也不因附加路线调整 A 的排期。

### 7.2 RACI 责任矩阵

| 工作项 | A 程序 | B 美术 | C 交互/部署 |
|---|---|---|---|
| XR 接入与输入抽象（主线） | **R/A** | C | C |
| 抓取/吸附/碰撞/规则引擎 | **R/A** | I | I |
| 8 步状态机与 `stepIndex` 契约 | **R** | I | **A**（契约校验） |
| 零件模型、场景、机器人形象、音效 | I | **R/A** | C |
| HUD/菜单/结算视觉稿 | C | **R** | I |
| 交互规格与人体工学尺寸表 | C | C | **R/A** |
| AI 助教前端面板与机器人状态驱动 | I | C | **R/A** |
| FastAPI / Ollama / 知识库 / 评测 | I | I | **R/A** |
| 原生构建、启动脚本与证据归档（主线） | C | I | **R/A** |
| ★ WebXR 适配 / HTTPS / 安全头 / 网页发布（可选） | R | I | **R/A（仅附加路线启用时）** |
| 测试用例与验收执行 | R | R | **A**（汇总） |
| 答辩 PPT / 演示视频 / 实验报告 | C | C | **R/A** |

> R=执行，A=最终负责，C=被咨询，I=被告知。

### 7.3 每人产出物清单（**逐项可验收**）

#### A · 程序（`a/client`）

| 编号 | 产出物 | 格式 / 路径 | 验收标准 |
|---|---|---|---|
| DEL-A-01 | XR 配置与目标平台工程 | `client/ProjectSettings/` `Packages/manifest.json` | 工程在 Windows Standalone x64 0 error 构建；`packages-lock.json` 锁定 XRI / OpenXR 版本 |
| DEL-A-02 | XR 接入与运行模式 | `Scripts/Core/Input/` + XR Plug-in 配置 | 至少 1 款头显通过 TC-01；桌面降级通过 TC-03 |
| DEL-A-03 | `XRInputBridge` + `IXRInputSource` | `Scripts/Core/Input/` | TC-04/05 通过；业务代码零具体 SDK / 浏览器 API 引用 |
| DEL-A-04 | `GrabbablePart` / `AssemblySocket` / `CableConnector` | `Scripts/Core/Interaction/` | TC-06~09、TC-20~25 通过 |
| DEL-A-05 | `AssemblyFlowController` + `ValidationService` | `Scripts/Core/Assembly/` | 8 步状态机迁移全覆盖；判定单元测试分支覆盖率 100% |
| DEL-A-06 | `PostCheckService` + `ScoringSystem` | `Scripts/Core/Assembly/` | TC-31/32 通过；断网下判定正常 |
| DEL-A-07 | HUD / 主菜单 / 结算程序实现 | `Scripts/UI/` | FR-S-01/02 验收通过 |
| DEL-A-08 | 桌面降级输入 | `Scripts/Core/Input/DesktopInput.cs` | TC-03/26 通过，判定结果与 XR 一致 |
| DEL-A-09 | 核心模块单元测试集 | `client/Tests/EditMode/` | ≥ 30 用例，全绿，附覆盖率报告 |

**A 的排他范围**：不改 `server/`、不改 `Scripts/Assistant/`、不改 `Art/`。

#### B · 美术（`b/art`）

| 编号 | 产出物 | 格式 / 路径 | 验收标准 |
|---|---|---|---|
| DEL-B-01 | 8 类零件预制体（含自制 RAM） | `Art/Parts/*.prefab` + `.meta` | pivot 在插入点、`+Z` 朝插入方向；单件 ≤ 8k 面；Collider 齐全；材质与目标渲染管线一致；目标平台构建后无粉材质 |
| DEL-B-02 | 工作台场景 | `Art/Scenes/` `Prefabs/Art_Workbench.prefab` | 尺寸符合 §5.3.1；DC ≤ 120；不遮挡正视 60° 视锥 |
| DEL-B-03 | 烘焙光照 + 假阴影 + Reflection Probe | `Art/Lighting/` | 实时灯光 0 个；头显 ≥ 60fps |
| DEL-B-04 | AI 机器人模型 + 三态动效 | `Art/Robot/` | 三态可事件驱动切换；≤ 8k 面、≤ 2 材质；TC-33 通过 |
| DEL-B-05 | 音效 8 组 | `Art/Audio/` | 抓/放、吸附、卡扣、错误、风扇、POST、环境、完成演出齐备；目标平台播放无延迟、无爆音 |
| DEL-B-06 | 完成演出 | `Art/VFX/` | 侧板合上→风扇转→RGB 渐亮→Logo，与 FR-L-04 联动 |
| DEL-B-07 | UI 视觉稿与尺寸配色规范表 | `docs/design/UI_Spec.md` | 0.5m 距离可读（≥24px 等效）；交付 A / C 实现 |
| DEL-B-08 | 资产优化报告 | `docs/design/Asset_Budget.md` | 记录减面前后面数、纹理压缩格式与产物体积 |

**B 的排他范围**：不改脚本逻辑（发现 bug 提交给 A）、不改 UI 程序。

#### C · 交互设计 / AI 助教 / 集成部署（`c/server`）

| 编号 | 产出物 | 格式 / 路径 | 验收标准 |
|---|---|---|---|
| DEL-C-01 | **交互规格说明书**（人体工学、容差、状态、话术） | `docs/design/Interaction_Spec.md` | 覆盖 §5.3.1 全部尺寸与 §5.2.3 容差；A/B 签字确认 |
| DEL-C-02 | **W1 Mock Server + 冻结 API 契约** | `server/` + `docs/api/README.md` | Mock 模式一条命令起服务，A 当天可联调；契约冻结后只加字段 |
| DEL-C-03 | FastAPI 服务（4 个 P0 端点） | `server/app/` | Pydantic v2 校验 `stepIndex` 1–8；`/docs` 可打开；TC-30 通过 |
| DEL-C-04 | Ollama 接入与工程能力 | `server/app/services/` | httpx 超时/重试/`keep_alive`/预热；TTL+LRU 缓存；单飞；JSONL 日志 |
| DEL-C-05 | 知识库与意图路由 | `server/app/knowledge/*.json` | 8 步骤 + 33 错误 + 11 FAQ；越界 100% 拒答；24 题自动评测 + 人工评分表 |
| DEL-C-06 | 助手前端 | `Scripts/Assistant/` `Scripts/Net/` | 面板、打字机、机器人三态驱动、离线角标、1.5s 去重；FR-A-01/04/07 通过 |
| DEL-C-07 | ★ jslib 桥（可选网页路线） | `Assets/Plugins/WebGL/*.jslib` | **仅附加路线启用时交付**；中文输入 / 麦克风 / TTS 桥接，TC-39 通过 |
| DEL-C-08 | 兜底话术单一数据源 | `Data/Fallback/` + 导出脚本 | 前后端文案字符串比对 100% 一致（TC-34） |
| DEL-C-09 | **原生构建脚本与参数表（主交付）** | `scripts/build_native.*` `docs/deploy/` | 单命令产出 Windows Standalone x64 构建包；构建 0 error、0 `Missing Script`；`build-info.json` 含版本号与 commit hash |
| DEL-C-10 | ★ nginx 配置 + HTTPS 证书 + 安全头（可选） | `deploy/nginx.conf` | **仅附加路线**；TC-43 全部头正确 |
| DEL-C-11 | ★ 同源反代与端口隔离（可选） | `deploy/nginx.conf` | **仅附加路线**；TC-44/45 通过 |
| DEL-C-12 | 版本记录与回滚 | `deploy/releases.json` | **主线**：构建包版本与 commit 可追溯；★ 网页路线：2 分钟内回滚 |
| DEL-C-13 | 测试计划执行报告与缺陷清单 | `docs/test/Report.md` | §9 全部用例执行记录 + 准出结论 |
| DEL-C-14 | 课程材料 | `docs/final/` | 演示视频、答辩 PPT、实验报告、答辩问答预案 |

**C 的排他范围**：不改 `Scripts/Core/`（问题提交 A）、不重做模型、不修改 `Workbench.unity` 主场景结构。

### 7.4 协作约束

1. **Mock 先行**：C 在 W1 第 2 天交付 Mock Server + 冻结 API 契约，A 不必等真实模型。
2. **场景不并行改**：`Workbench.unity` 只有 A 提交结构；B 在 `Art_Workbench.prefab`，C 在 `Assistant_UI.prefab`，由 A 挂进主场景。
3. **目录即边界**：见 §4.3，不跨目录改代码。
4. **兜底文案单一来源**：`Data/Fallback/` 由 A 维护结构、C 维护内容并导出到后端，避免两边说法不一致。
5. **每日 10 分钟站会**，`main` 每天至少一次可运行提交；PR 至少一人 Approve（答辩时的协作实证）。

---

## 8 进度计划（6 周）

| 周 | A 程序 | B 美术 | C 交互/AI/部署 | 里程碑与准出 |
|---|---|---|---|---|
| **W1** | **XR 空场景跑通**（OpenXR + XRI，真机或 Device Simulator）；输入抽象与桌面降级骨架 | glb 减面方案验证；工作台灰盒 | **Mock Server + API 契约冻结**；Ollama 实测 tok/s | **M1 门禁**：Unity 原生 XR 可进沉浸 + Windows Standalone x64 构建 0 error + Mock 可用。失败启动 R-01 |
| **W2** | `XRInputBridge`、抓取/吸附/碰撞、8 步状态机骨架 | 8 类零件预制体（pivot/碰撞/材质） | `/ask` `/explain` 真实接入；提示词 v1；缓存/单飞 | **M2**：端到端"抓取→判定→AI 解释"打通；`stepIndex` 契约核对；**W2 末网页路线 Go/No-Go 评估并登记 EXT-01** |
| **W3** | 方向/依赖/顺序校验、错误反馈、HUD、桌面降级 | 场景美术、烘焙光、音效、机器人模型与三态 | 助手面板、打字机、`/finish`、检索意图路由 | **M3**：完整 8 步装机 + AI 助教可用 |
| **W4** | 性能优化（DC/面数/GC）、输入兼容、单元测试补齐 | 完成演出、资产终稿 | **原生构建包 + 一键启动脚本定稿**；24 题评测；★ 若 W2 决策启用网页路线，此周完成 WebGL + nginx + 安全头 | **M4 功能冻结**：主线功能全通、构建包可现场运行（Feature Freeze） |
| **W5** | 帧率与稳定性优化、真机兼容 | 资产再优化 | 全量用例执行、p95 达标、**断网演练**、目标设备兼容矩阵；★ 网页路线冒烟 | **M5**：帧率/延迟达标、Bug 收敛、降级验证通过 |
| **W6** | 修 Bug 支援 | 素材终稿 | 视频/PPT/报告、答辩预演、构建包复现与证据归档 | **M6 交付** |

**三个不可退让节点**：W1 末原生 XR 门禁、W2 末端到端打通（含网页路线取舍决策）、W4 末功能冻结（之后只修不增）。**网页路线不设 W1 门禁**，避免把非主线的技术不确定性提前变成全局阻塞。

---

## 9 测试计划

### 9.1 测试层次与准出

| 层次 | 范围 | 执行者 | 准出标准 |
|---|---|---|---|
| L1 单元测试 | 判定函数、状态机迁移、评分公式、检索与缓存 | A（核心）/ C（后端） | 分支覆盖率 100%（判定），pytest ≥ 19 用例全绿 |
| L2 集成测试 | Unity ↔ 后端 API、离线降级、`BaseUrl` 配置切换 | C | 4 端点契约通过；服务停止时教学闭环不中断 |
| L3 系统测试 | UC-01~UC-07 全流程（UC-08 为可选） | A + C | 全部主成功流程 + 备选流通过 |
| L4 兼容测试 | 环境矩阵 §9.2 | C | 每类设备至少 1 款通过 UC-01~UC-05 |
| L5 性能测试 | NFR-01~06 | A | 帧率/加载/GC/DC 达标 |
| L6 部署与兼容测试 | 目标设备真机、构建包、本机服务；★ TC-43~47 仅附加路线 | C | 主线：构建包可运行、端口不外泄；★ 附加路线：响应头/证书/回滚 |
| L7 验收测试 | 5 名未接触过的同学试玩 | 全组 | 首次装机成功率 ≥ 80%；教师按 §12 主线 18 项逐条打勾 |

### 9.2 测试环境矩阵

| 编号 | 设备 | 运行环境 | 输入 | 网络 | 覆盖用例 |
|---|---|---|---|---|---|
| E1 | Windows PC + PC VR 头显（SteamVR，型号见附录 F 第 2 项） | Windows Standalone x64 构建 / Editor Play | 6DoF 双手柄 | 本机或局域网 | UC-01~05、TC-01/02/04/05 |
| E2 | Windows PC（无头显） | 同一构建，桌面降级模式 | 键鼠 | 本机 | UC-02~07、TC-03/26 |
| E3 | Unity Editor | XR Device Simulator | 模拟手柄 | 本机 | 开发期回归、TC-06~09 |
| E4 | 服务器 / 本机 | FastAPI + Ollama / Mock | — | 回环 | TC-30/37/40/41 |
| ★ E5 | 头显浏览器 / PC 浏览器 | **仅附加路线**：WebGL + HTTPS | 6DoF / 键鼠 | 校园网 HTTPS | UC-08、TC-42~47 |

> E1 真机若现场不可用，须在实验报告中记录"以 XR Device Simulator + 桌面降级模式替代"，不得虚报通过。★ E5 在网页路线未启用时不执行。

### 9.3 核心测试用例表（共 38 条；完整追溯矩阵见附录 E）

| 编号 | 关联 FR | 用例名 | 前置 | 步骤 | 预期结果 | 优先级 | 责任 |
|---|---|---|---|---|---|---|---|
| TC-01 | FR-V-01 | 原生 XR 初始化 | E1、Windows x64 构建 | 启动应用，检查设备激活与双眼渲染 | `XRSettings.isDeviceActive=true`；双眼画面正常、无黑屏 | P0 | A |
| TC-02 | FR-V-01 | 进入/退出沉浸与断连恢复 | TC-01 通过 | 进入 VR → 断开设备 → 重新进入 | 状态切换 ≤2s；Console 0 条 Error；自动回桌面模式 | P0 | A |
| TC-03 | FR-V-05 | 无头显自动降级 | E2 | 无设备启动 | 自动进桌面模式，UC-02~05 全部可完成 | P0 | A |
| TC-04 | FR-V-02 | 手柄输入映射 | E3 | 依次按抓握/扳机/摇杆 | 左右手不互换，事件 ≤1 帧 | P0 | A |
| TC-05 | FR-V-02 | 头部位姿与震动 | E3 | 转头 + 触发手柄震动 | 无拖影（60fps 录屏逐帧核对）；不支持震动时静默跳过 | P0 | A |
| TC-06 | FR-V-03 | 抓取绑定与稳定性 | E1 | 抓起零件并保持 10s，移动手臂 | 无抖动、无穿模、无错位；单次抓放 0 GC Alloc | P0 | A |
| TC-07 | FR-V-03 | 释放与已装零件拆除 | 已有吸附零件 | 抓起重装 → 拆除 | 拆除后 Socket 回到 `empty`，依赖状态同步回退 | P0 | A |
| TC-08 | FR-V-03 | 抓取成功率 | E1/E3 | 连续抓取 20 次 | 成功 ≥19 次（≥95%） | P0 | A |
| TC-09 | FR-V-04 | 吸附反馈完整性 | 步骤 1 | 合法放置一次 | 150ms Lerp + 咔哒音 + 震动 + 缩放回弹四者齐备 | P0 | A |
| TC-20 | FR-L-02 | 插错槽拦截 | 步骤 2 | 把内存插到非目标槽 | 拒绝吸附，红闪+错误音+文字，错误计数 +1 | P0 | A |
| TC-21 | FR-L-02 | 方向反拦截 | 步骤 1 | CPU 旋转 180° 放入 | 拒绝，`reason=orientation` | P0 | A |
| TC-22 | FR-L-03 | 跳步拦截 | 步骤 1 未完成 | 直接装散热器 | 拒绝，`reason=dependency/order`，提示缺哪步 | P0 | A |
| TC-23 | FR-L-04 | 漏装即开机 | 8 步中漏 1 件 | 按电源键 | 判定失败，蜂鸣并高亮漏装件 | P0 | A |
| TC-24 | FR-V-04 | CPU 角度边界 | 步骤 1 | 分别以 14° / 16° 放置 | 14° 接受、16° 拒绝 | P0 | A |
| TC-25 | FR-V-04 | 碰撞体覆盖 | 全零件就绪 | 逐件与机箱/主板做接触测试 | 8 类零件均不穿透，Collider 齐全 | P0 | A / B |
| TC-26 | FR-V-05 | 桌面/沉浸判定一致性 | E1 + E3 | 同一输入序列在两种模式各跑一次 | `PlaceResult.reason` 逐条一致 | P0 | A |
| TC-27 | NFR-13 | 数据驱动扩展 | — | 仅新增一个 `PartDefinition` 数据项，不改代码 | 新零件可被识别与抓取 | P0 | A |
| TC-28 | FR-L-02 | 判定确定性与耗时 | 单元测试环境 | 同一输入重复 100 次并计时 | 结果 100% 一致；p95 ≤ 2ms | P0 | A |
| TC-29 | FR-L-03 | 依赖未满足提示 | CPU 未装 | 尝试装散热器 | 100% 拒绝，提示明确指出缺少步骤 1 | P0 | A |
| TC-30 | NFR-14 | `stepIndex` 契约一致性 | 前后端就绪 | 比对 `steps.json`/`errors.json`/`faq.json` 与 `StepDefinition`；发 `stepIndex=9` | 三处编号完全一致；9 被 422 拒绝 | P0 | C |
| TC-31 | FR-L-04 | 成功演出与结算 | 8 步全对 | 按电源键 | 侧板合上→风扇转→RGB 渐亮→Logo；生成结算页 | P0 | A / B |
| TC-32 | FR-L-05 | 评分可复现与重玩归零 | 结算页 | 用 3 组基准输入手算比对；点重玩 | 评分与手算一致；Socket 全 `empty`、计数归零、回到步骤 1 | P0 | A |
| TC-33 | FR-A-01 | 机器人三态 | 助手就绪 | 依次触发待机/思考/说话 | 切换 ≤1 帧；不遮挡正视视锥；目标平台构建无粉材质 | P0 | B / C |
| TC-34 | FR-A-02 | 兜底文案一致性 | — | 字符串比对前后端话术库 | 100% 一致 | P0 | C |
| TC-35 | FR-A-03 | 渐进增强时序 | 服务在线 | 故意插错，观察时间线 | 0ms 本地文案先出；AI 解释 ≤3s 追加；超时静默无弹窗 | P0 | C |
| TC-36 | FR-A-04 | 中文输入 | E1/E2 | 用原生输入 / 虚拟键盘输入"内存插哪两个槽" | 无乱码丢字，问题完整发出 | P0 | C |
| TC-37 | FR-A-04 | 24 题评测集 | 服务预热 | 自动跑 `tools/eval.py` + 2 人独立评分 | 自动 24/24；人工可用率 ≥85%；越界拒答 100%；0 条硬性事实错误 | P0 | C |
| TC-38 | FR-A-05 | TTS 与静音降级 | E1 | 播报指引、关静音、模拟不支持 TTS | 首字 ≤500ms；静音生效；不支持时纯文字无异常 | P1 | C |
| TC-39 | FR-A-06 | 语音与平台限制检查 | E1 | 授权/占用/拒绝麦克风；扫描生产代码 | 拒绝授权回退文字；★ 网页路线构建 0 处 `Microphone` | P1 | C |
| TC-40 | FR-A-07 / NFR-08 | **断网演练** | 全流程可运行 | 停掉 FastAPI，重走 UC-02~07 | 装机完整可完成；错误提醒正常；0 弹窗；无并发请求 | P0 | C |
| TC-41 | FR-A-07 | 单飞与去重、恢复 | 服务在线 | 连点提问 5 次；恢复服务 | 仅 1 个在途请求；恢复后无需刷新自动回在线 | P0 | C |
| ★ TC-42 | FR-W-01（可选） | WebGL 构建产物 | 附加路线已启用 | 构建并检查产物 | 0 error；头/编码正确；≤80MB；含 WebXR 模板 | **P2** | C |
| ★ TC-43 | FR-W-02（可选） | 安全响应头 | ★ E5/E6 | `curl -I` + 控制台 `crossOriginIsolated` | 全部头值精确；`=== true`；证书有效 | **P2** | C |
| ★ TC-44 | FR-W-03（可选） | 无明文绝对地址 | 附加路线已启用 | 静态扫描前端代码 | 0 处 `http://`（生产构建） | **P2** | C |
| ★ TC-45 | FR-W-03（可选） | 端口隔离 | E6 | 校外尝试连 8000/11434 | 不可达；Ollama 仅回环监听 | **P2** | C |
| ★ TC-46 | FR-W-04（可选） | 校内多设备访问 | ★ E5 | 3 台设备打开链接完成装机 | 全部通过；首屏 ≤15s；无预装依赖 | **P2** | C |
| ★ TC-47 | FR-W-05（可选） | 发布与回滚 | E6 | 发布 v2 → 回滚 v1 | 2 分钟内生效；`releases.json` 有记录 | **P2** | C |
| TC-48 | NFR-07 | 长稳 | E1/E3 | 连续运行 20 min | 无崩溃、内存无持续增长 | P0 | A |

> ★ TC-42~47 为**可选附加路线**用例，未启用时不执行、不计入 P0 准出；主线 P0 用例为其余全部条目。

> `TC-49 ~ TC-99` 为后续新增需求的预留编号，见 §13.1。

### 9.4 缺陷管理

| 等级 | 定义 | 处理时限 |
|---|---|---|
| S1 阻断 | 无法进入 VR / 无法完成装机 / 构建包无法启动 | 当日修，阻塞里程碑 |
| S2 严重 | 判定错误、AI 越界不拒答、帧率不达标 | 2 日内 |
| S3 一般 | 文案、视觉、非关键音效 | W6 前 |
| S4 建议 | 体验优化 | 记入扩展预留 |

缺陷记录在 `docs/test/Issues.md`，字段：编号、复现步骤、环境、等级、责任人、状态、关联 FR/TC、修复 commit。**准出条件**：S1/S2 全部关闭，P0 用例 100% 通过。

---

## 10 打包与发布流程（主线：Unity 原生；★ 可选：网页路线）

> **本章阅读规则**：§10.0 是**主线必做**；§10.1~10.7 全部属于**可选附加路线（OW）**，仅当 W2 末 Go/No-Go 评估通过后执行。其编号保留，以便与 v2.0、附录与其它章节的引用对齐；未启用时整章后半部分不执行、不验收、不排期。

### 10.0 主交付：Unity 原生构建与运行（P0）

| 项 | 内容 |
|---|---|
| 目标平台 | **已拍板（附录 F 第 7 项，2026-12-03）：PC VR = Windows Standalone x64 + OpenXR（SteamVR 运行时）**；同一构建内含桌面降级保底模式，保证任何设备条件下都有可交付物。**不构建 Android / PICO APK**，一体机路线移入 §13 扩展预留 |
| 构建前检查 | ① XR Plug-in Management 中 **Standalone 平台勾选 OpenXR**，PC 端 SteamVR 已安装并设为 OpenXR 运行时，loader 列表仅保留 OpenXR；② `Workbench.unity` 已加入 Build Settings 且为首个场景；③ 所有 `.meta` 已提交；④ `packages-lock.json` 锁定 XRI / OpenXR 版本；⑤ `ServerConfig.BaseUrl` 指向可用后端或设为离线；⑥ Development Build 关闭、日志级别收敛 |
| 构建参数 | `File → Build Settings → Platform = PC, Mac & Linux Standalone`，`Target Platform = Windows`，`Architecture = x64`；`Color Space = Linear`（与美术规范一致）；`Scripting Backend = Mono`；`Managed Stripping = Low`；`Development Build = Off`。**IL2CPP / Android 选项本期不适用** |
| 产物结构 | `builds/<版本>/win-x64/`：`<Name>.exe` + `<Name>_Data/` + `UnityPlayer.dll` + `build-info.json`（版本号、commit hash、Unity 版本、构建人、构建时间、目标平台） |
| 启动与联调 | ① 本机运行 `server\run.bat`（或 `MOCK_MODE=true`）；② 启动构建包；③ 启动 SteamVR 并连接头显，或切桌面降级模式；④ 完成一次 8 步装机并核对 `logs/*.jsonl`；⑤ 停掉后端再跑一次，确认离线闭环（TC-40） |
| 验收 | AC1：Windows Standalone x64 构建 0 error、0 `Missing Script`；AC2：构建包在**未安装 Unity 的 Windows 机器**上可启动（SteamVR 已装）；AC3：头显与桌面两种模式均可完成 UC-02~UC-05；AC4：断网仍可完成全流程；AC5：`build-info.json` 可追溯到发布分支的 commit hash |
| 责任 | C（构建与发布）/ A（平台配置与场景）/ B（资产与材质平台一致性） |

### ★ 10.1 构建前检查清单（仅可选网页路线）

- [ ] Unity 已切换 **WebGL** 平台；URP 已生效
- [ ] `Project Settings → XR Plug-in Management` 勾选 WebXR Export provider
- [ ] `Player → Resolution and Presentation → WebGL Template = WebXR`
- [ ] Development Build **关闭**；压缩格式选定且与 nginx 配置一致
- [ ] Newtonsoft.Json 已引用；生产代码无 `Microphone` / `http://` / `Socket`
- [ ] `AIChatClient` 使用同源相对路径 `/api/v1/...`
- [ ] 所有 `.meta` 已提交；`packages-lock.json` 已锁定
- [ ] 资源已减面、材质已转 URP、光照已烘焙
- [ ] `run.bat` 与 `MOCK_MODE` 开关在服务端侧，不影响前端构建

### ★ 10.2 Unity WebGL 构建参数表（仅可选网页路线）

| 设置 | 值 | 原因 |
|---|---|---|
| Platform | WebGL | 目标平台 |
| WebGL Template | `WebXR` | 提供 immersive-vr 会话入口 |
| Compression Format | Brotli（nginx 支持时）/ Gzip | 体积；须配 `Content-Encoding` |
| Development Build | 关闭 | 体积与性能 |
| Exceptions | Explicitly Thrown Exceptions Only（验收后） | 减小 WASM |
| Initial Memory Size | ≤ 512 MB | 头显浏览器内存预算 |
| Enable Threads | 关闭（P0）；开启需 COOP/COEP 并回归测试 | 稳定性优先 |
| Data Caching | 开启 | 二次加载提速 |
| Linker Target | Wasm | 默认 |
| Color Space | Linear（URP 一致） | 与美术规范统一 |

### ★ 10.3 产物结构（WebGL，可选）

```
dist/webgl/
├── index.html                 # WebXR 模板生成
├── TemplateData/              # 样式、加载图、进度条
└── Build/
    ├── webgl.framework.js.br
    ├── webgl.wasm.br
    ├── webgl.data.br
    └── webgl.loader.js
```

### ★ 10.4 本地 HTTPS 验证（附加路线启用后必做）

> ★（仅附加路线）Unity 自带 "Build And Run" 启动的是 HTTP 服务，WebXR 沉浸会话在其中不会生效；启用网页路线时须用本地 HTTPS 服务验证。

```
方式一（推荐）：mkcert 生成本地受信任证书 + nginx / python http.server 包装
方式二：ssh 端口转发到已配证书的校内测试机
验证：Chrome 打开 https://localhost:8443 → 控制台 navigator.xr !== undefined
```

**★ 附加路线验证脚本**（启用后执行，**不占 W1 主线门禁**）：`scripts/check_webxr_env.sh` 检查证书、`navigator.xr`、COOP/COEP、`crossOriginIsolated` 四项；全绿才继续，不全绿即按 R-16 放弃网页路线，主线照常进入 W2。

### ★ 10.5 nginx 参考配置（可选）

```nginx
server {
    listen 80;
    server_name vr.example.edu.cn;
    return 301 https://$host$request_uri;
}

server {
    listen 443 ssl http2;
    server_name vr.example.edu.cn;

    ssl_certificate     /etc/ssl/certs/vr.example.edu.cn.pem;
    ssl_certificate_key /etc/ssl/private/vr.example.edu.cn.key;
    ssl_protocols       TLSv1.2 TLSv1.3;

    root /var/www/vr-build/current;
    index index.html;

    # ---- WebXR / 跨源隔离 / WASM 所需安全头 ----
    add_header Cross-Origin-Opener-Policy   "same-origin"        always;
    add_header Cross-Origin-Embedder-Policy "require-corp"       always;
    add_header Cross-Origin-Resource-Policy "same-origin"        always;
    add_header Permissions-Policy "xr-spatial-tracking=(self), microphone=(self)" always;
    add_header Content-Security-Policy "default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; connect-src 'self'; img-src 'self' data:; style-src 'self' 'unsafe-inline'" always;

    # ---- Unity 压缩产物 ----
    location ~* \.br$ {
        add_header Content-Encoding br always;
        add_header Cache-Control "public, max-age=31536000, immutable" always;
        types { application/wasm wasm.br; application/javascript js.br; application/octet-stream data.br; }
    }
    location ~* \.wasm(\.br)?$ { add_header Content-Type application/wasm always; }
    location = /index.html  { add_header Cache-Control "no-cache" always; }
    location ^~ /TemplateData/ { add_header Cache-Control "public, max-age=86400" always; }

    # ---- 同源 API 反向代理：消除 Mixed Content 与 CORS ----
    location /api/ {
        proxy_pass http://127.0.0.1:8000;
        proxy_set_header Host $host;
        proxy_set_header X-Real-IP $remote_addr;
        proxy_read_timeout 30s;
        proxy_buffering off;   # 为 P1 流式输出预留
    }

    # ---- 禁止外部直连模型/后端（仅回环监听之外的兜底）----
    location ~ ^/(11434|8000)/ { deny all; }
}
```

> **COEP 注意**：`require-corp` 会阻断没有 CORP/CORS 的跨域子资源。本项目全部资源自托管，天然规避；若后续引入 CDN 字体或统计脚本，必须改 `credentialless` 或自托管，见 §13 扩展约束。

### ★ 10.6 发布与回滚流程（可选）

```
① 本地构建 → dist/webgl/（校验产物、体积、模板）
② 生成版本号 vYYYYMMDD-N + commit hash，写入 deploy/releases.json
③ 上传到服务器 /var/www/vr-build/releases/<版本>/
④ 校验：curl -I 检查 6 个安全头 + /api/v1/health
⑤ 切换软链 current → 新版本（原子操作，停服 < 10s）
⑥ 冒烟：★ E5（PC 浏览器 / 头显浏览器）打开链接完成 UC-02 与 UC-01
⑦ 失败 → 软链指回上一版本（≤2min），记录缺陷
```

后端启动（服务器端）：

```bash
cd server
python -m venv .venv && .venv/Scripts/activate      # Windows 用 Scripts
pip install -r requirements.txt
copy .env.example .env                              # MOCK_MODE=false
uvicorn app.main:app --host 127.0.0.1 --port 8000
python tools/warmup.py                              # 答辩前 10 分钟预热
ollama pull qwen2.5:7b-instruct                     # 或 3b（低配）
```

### ★ 10.7 部署验收命令（可选）

```bash
curl -I https://vr.example.edu.cn/                 # 检查 COOP/COEP/CORP/CSP/Permissions-Policy
curl -s  https://vr.example.edu.cn/api/v1/health  # 检查模型状态、promptVersion
# 浏览器控制台：self.crossOriginIsolated === true
# 浏览器控制台：await navigator.xr.isSessionSupported('immersive-vr')
```

---

## 11 风险分析

### 11.1 风险矩阵

| 等级 | 判定 | 数量 |
|---|---|---|
| 高 | 概率 中/高 × 影响 高 | R-01 ~ R-05 |
| 中 | 概率 中 × 影响 中 | R-06 ~ R-12 |
| 低 | 概率 低 × 影响 低 | R-13 ~ R-15 |

### 11.2 风险登记表

| ID | 风险 | 概率 | 影响 | 触发信号 | 缓解措施 | **应急预案（Plan B）** | 责任 |
|---|---|---|---|---|---|---|---|
| **R-01** | **PC VR 头显 / SteamVR / OpenXR provider 不可用或版本不兼容（主线最大风险）** | 中 | **高** | W1 空场景无法进沉浸会话；Windows Standalone x64 构建报错 | W1 锁定 SteamVR 与 OpenXR / XRI 版本；先跑官方 XRI Sample；业务依赖 `IXRInputSource` 抽象；准备 XR Device Simulator | **降级为桌面模式 + Editor Simulator 演示**：UC-02~07 仍 100% 可完成，主线验收不受影响；同步在附录 F 第 2 项登记头显型号变更 | A / C |
| **R-02** | **★ 网页路线与本地 AI 后端架构冲突（仅附加路线）** | 高 | 中 | 部署后问答全部失败 | 强制同源 `/api` 反代；TC-44 静态扫描 | **直接放弃网页路线**（Go/No-Go 判定），主线改用本机 / 局域网 `BaseUrl`，零影响 | C |
| R-03 | **★ COEP 开启后跨域资源被拦 / 头配置错误（仅附加路线）** | 中 | 中 | `blocked by COEP`、`crossOriginIsolated=false` | 全部资源自托管；`curl -I` 验收 | `COEP: credentialless` / `coi-serviceworker` 兜底；仍失败则放弃网页路线 | C |
| **R-04** | **VR 帧率不达标（主线）；★ WebGL 帧率不达标（附加）** | 中 | **高** | W5 实测 < 60fps | 减面、烘焙光、0 实时灯、关后处理、对象池、合并材质 | 分级验收：保 PC VR 头显 60fps；降渲染分辨率 / 关 MSAA；**★ 网页路线直接放弃，不为网页倒逼主线降画质** | A / B |
| R-05 | **中文输入 / 语音在目标平台不可用（主线 P1）；★ WebGL 限制（附加）** | 中 | 中 | IME 丢字、麦克风被占用 | 主线：虚拟键盘 + 快捷问题 + 麦克风异常回退；★ 网页路线：jslib 桥 | 文字类改用 4 个快捷问题；语音 P1 整体砍，不影响 P0 | C |
| R-06 | Ollama 冷启动 20s+ / 显存不足 | 中 | 中 | p95 远超 3s | `keep_alive=30m` + `warmup.py` + 备 3B + `num_predict≤160` | 自动降级到离线话术库 | C |
| R-07 | 模型幻觉给出错误装机建议 | 中 | 中 | 评测出现硬性事实错误 | 判定与讲解分离 + 知识库锚定 + 限长 60 字 + 越界拒答 | 关闭 AI 讲解，仅保留本地文案 | C |
| R-08 | `stepIndex` 前后端编号不一致导致答非所问 | 中 | 中 | 问内存答散热器 | 契约冻结 + 三处数据源比对 + 后端 1–8 强校验 + TC-30 | 以客户端 `StepDefinition` 为准统一重编号 | A / C |
| R-09 | glb pivot / 朝向不规范、原生平台内存超限 | 中 | 中 | 穿模、吸附错位、OOM | 统一 pivot 规范；减面；资源按需加载 | 逐件重做；拆分异步加载 | B |
| R-10 | 三人 Git 冲突（场景/prefab） | 中 | 中 | merge 冲突 | 目录即边界、场景单一所有者、YAMLMerge、PR 评审 | 放弃本地场景改动，在 Unity 内重做 | 全组 |
| R-11 | ★ 校园网证书 / 域名审批延迟（仅附加路线） | 中 | 低 | W4 拿不到证书 | 启用后再申请 | **放弃网页路线**，不影响主线 M4 | C |
| R-12 | 期末周撞车、进度滑坡 | 中 | 中 | W4 未冻结 | W4 功能冻结；P1 可整体砍 | 砍 FR-A-05/06、FR-S-04/05/06，保 P0 | 全组 |
| R-13 | 内存条模型缺失 | 低 | 低 | 资产盘点 | B 自制（长方体+金手指+散热片） | 用 ssd.glb 临时替代造型 | B |
| R-14 | 答辩现场无头显设备 | 中 | 中 | 设备借不到 | 桌面降级模式 + XR Device Simulator 可完整演示（E2/E3） | 用桌面录屏 + 头显录屏素材，报告中如实说明 | C |
| R-15 | 自动评测"自己考自己"被评委质疑 | 中 | 中 | 只报 24/24 | 报告主动声明规则评测局限，附 2 人独立人工评分表 | 现场随机抽 3 题人工验证 | C |
| **R-16** | **网页附加路线半途投入过多，挤占主线工期** | 中 | **高** | W2 后仍在调 WebXR / 安全头而主线功能未冻结 | W2 末强制 Go/No-Go；网页代码放独立目录与分支；网页项不进主验收 | **立即整体放弃网页路线**，在实验报告与 `EXT-01` 中如实说明技术原因，剩余时间全部回补主线 | 全组 / C |

### 11.3 最高风险专题：R-01 的 W1 门禁设计

W1 第 1 天必须在**空场景**上完成以下验证，再动业务代码：

1. 按已拍板结论配置 **PC VR（附录 F 第 7 项）**：安装 XR Plug-in Management + OpenXR provider，PC 端安装 SteamVR 并设为 OpenXR 运行时；头显型号按第 2 项当场确认；
2. 导入 XR Interaction Toolkit 官方 Sample Scene 并在 Editor 内跑通；
3. 切换到 Windows Standalone x64 构建一次，0 error；
4. 真机运行，头显双眼渲染 + 双手柄可见；
5. 拔掉设备，确认自动降级桌面模式不报错。

任一失败 → 立即切换"桌面模式 + XR Device Simulator"预案，不在设备适配上耗时间，**也不因此启动网页路线绕路**。这是 6 周排期里最关键的一道止损线。

> **网页路线不在 W1 设门禁**：§3.7 的 WebXR / HTTPS 验证推迟到 W2 末一次性评估，避免把非主线的技术不确定性提前变成全局阻塞（R-16）。

---

## 12 验收标准总表（教师逐条勾选）

| # | 验收项 | 关联 | 判定方式 |
|---|---|---|---|
| 1 | Unity 工程可在 Editor 与 Windows Standalone x64 运行，构建包 0 error | §10.0 | 构建日志 + 现场启动 |
| 2 | PC VR 头显（SteamVR / OpenXR）可进入沉浸式 VR，双眼渲染正常 | FR-V-01 | TC-01/02 |
| 3 | 无头显 / 设备断连时自动降级桌面模式且闭环完整 | FR-V-05 | TC-03/26 |
| 4 | 8 步装机完整走通，顺序与冻结表一致 | FR-L-03 | TC-29/30 |
| 5 | 4 类错误 100% 拦截并有本地反馈 | FR-L-02 | TC-20~23 |
| 6 | 漏装 / 错装时开机自检失败并定位 | FR-L-04 | TC-23/31 |
| 7 | 评分可手算复现，重玩状态归零 | FR-L-05 | TC-32 |
| 8 | AI 机器人三态、文字指引、错误讲解可用 | FR-A-01~03 | TC-33~35 |
| 9 | 中文知识问答可用率 ≥85%、越界拒答 100%、p95 ≤3s | FR-A-04 | TC-36/37 + 人工评分表 |
| 10 | **停掉 AI 服务后全流程仍可完成，不弹窗** | FR-A-07 | TC-40（重点演练） |
| 11 | PC VR 头显 ≥60fps、桌面 ≥60fps 均达标 | NFR-01/02 | Profiler / 设备帧率工具 |
| 12 | 20 分钟长稳无崩溃、单帧 0 GC Alloc | NFR-04/07 | TC-48 / Profiler |
| 13 | 中文输入与语音（P1）在目标平台可用，异常可回退 | FR-A-04/06 | TC-36/38/39 |
| 14 | 音效 8 组与完成演出齐备 | FR-S-03 / DEL-B-05 | 现场演示 |
| 15 | 三人分工与产出物齐备，Git 历史有 PR 评审记录 | §7 | 仓库与协作规范核对 |
| 16 | 5 名陌生同学首次装机成功率 ≥80% | L7 | 用户测试记录 |
| 17 | 演示视频、PPT、实验报告、答辩问答预案齐备 | DEL-C-14 | 文件核对 |
| 18 | 构建包版本可追溯到 commit hash，含一键启动脚本与说明 | §10.0 / DEL-C-09 | 文件与日志核对 |

### 12.1 ★ 加分项（可选附加路线；未启用不扣分）

| # | 加分项 | 关联 | 判定方式 |
|---|---|---|---|
| A1 | WebGL 产物 0 error、≤80MB、含 WebXR 模板 | FR-W-01 | TC-42 |
| A2 | 6 个安全响应头正确、`crossOriginIsolated=true` | FR-W-02 | TC-43 |
| A3 | 前端零 `http://` 绝对地址、后端 / 模型端口不对外 | FR-W-03 | TC-44/45 |
| A4 | 校内 HTTPS 链接可在 3 台设备打开并完成装机 | FR-W-04 | TC-46 |
| A5 | 头显浏览器可进入 immersive-vr 会话 | FR-V-01（OW） | TC-01/02（OW 环境） |
| A6 | 发布与回滚 2 分钟内生效 | FR-W-05 | TC-47 |

> **裁剪声明**：A1~A6 全部为附加项。任一失败，或 W2 末 Go/No-Go 评估不通过，均可**整体放弃**并在实验报告中说明原因；**不参与上表 18 项主线判定，不影响及格与主线评分**。

---

## 13 扩展预留（后续追加需求的位置）

> 本章为**占位与设计约束**，不实现。后续每新增一条需求，按 §13.3 流程登记，并占用一个预留编号；P0 范围不因此自动扩张。

### 13.1 编号预留

| 编号段 | 用途 | 状态 |
|---|---|---|
| `FR-V-06 ~ FR-V-19` | VR 交互新增（手部追踪、力反馈、多工具） | **预留** |
| `FR-L-06 ~ FR-L-19` | 装机逻辑新增（更多零件、兼容性检查、真实螺丝） | **预留** |
| `FR-A-08 ~ FR-A-19` | AI 助教新增（多轮追问、流式输出、多语种） | **预留** |
| `FR-W-06 ~ FR-W-19` | **可选发布路线（OW）** 新增（CDN、统计、离线 PWA）；网页路线本身登记为 `EXT-01` | **预留** |
| `FR-S-07 ~ FR-S-19` | 系统新增（账号、成绩单导出、排行榜） | **预留** |
| `FR-X-01 ~` | **全新功能域**（如多人协作、考核模式）在此开新前缀 | **预留** |
| `TC-49 ~ TC-99` | 新增测试用例 | **预留** |
| `R-17 ~ R-29` | 新增风险（R-16 已用于"网页路线挤占主线"） | **预留** |
| `EXT-01 ~ EXT-20` | 扩展需求登记位 | **预留** |

### 13.2 已识别的扩展接口点（开闭点）

| 扩展点 | 当前设计如何支持 | 新增需求时允许改动 |
|---|---|---|
| 新增零件 | `PartDefinition` 数据驱动，规则代码不识别具体 ID | 只加数据 + 预制体 + 知识条目 |
| 新增步骤 | `StepDefinition` 配置，状态机按表驱动 | 加数据 + 同步 `stepIndex` 三处编号 + 跑 TC-30 |
| 新增错误类型 | `errorType` 枚举 + `errors.json` 条目 | 加枚举值 + 知识条目 + 兜底文案 |
| 新增 AI 能力 | 端点契约"只加字段不删改"；`source` 枚举可扩展 | 加端点或字段，保持旧字段语义 |
| 新增输入设备 | `IXRInputSource` 抽象 + Input Action 绑定 | 加实现类，不改业务层 |
| 新增运行平台 | 会话状态机已有 `Immersive` / `Desktop` 双分支 + `IXRInputSource` 抽象 | 加 provider / 状态与迁移，不改判定逻辑；网页路线是其中一个可插拔分支 |
| 新增部署环境 | `ServerConfig.BaseUrl` 可配置 | 加配置项，不改业务代码；★ nginx 反代仅附加路线 |
| 新增第三方资源 | 全部资源自托管 | ★ 仅附加路线须评估 COEP |

### 13.3 变更登记流程

1. 提出人填写下表一行，占用一个 `EXT-xx` 编号；
2. C 评估对 P0 范围、进度、`stepIndex` 契约、安全头的影响；
3. 全组确认优先级（默认 P2，不挤占 P0）；
4. 更新 §3 需求、§3.11 追溯矩阵、§9 测试用例、§11 风险表四处；
5. 在变更记录表追加一行，注明版本与 commit hash。

### 13.4 扩展需求登记表（**空白，供后续填写**）

| EXT 编号 | 提出日期 | 提出人 | 需求描述 | 目标功能域 | 优先级 | 影响评估 | 关联 FR/TC/R | 状态 |
|---|---|---|---|---|---|---|---|---|
| EXT-01 | 2026-12-03 | 组内 | WebGL / WebXR 网页发布（附带演示通道，W2 末 Go/No-Go） | FR-W（OW） | **P2** | 不影响主线；失败可整体放弃 | FR-W-01~05、TC-42~47、R-16 | 待 W2 末决策 |
| EXT-02 | | | | | | | | 待评估 |
| EXT-03 | | | | | | | | 待评估 |
| EXT-04 | | | | | | | | 待评估 |
| EXT-05 | | | | | | | | 待评估 |

---

## 14 结论与展望

本项目在 6 周、3 人约束下，以 **Unity 原生 XR（PC VR / Windows Standalone x64 / OpenXR + SteamVR）** 为实现路径，构建一个可戴头显完成 8 步装机、可判定、可讲解、可评分的 VR 教学游戏。目标设备已于 2026-12-03 由组内拍板为 PC VR，本期不构建一体机 APK（附录 F 第 7 项已关闭）。核心设计取舍是：用确定性规则保证判定可信，用可降级 AI 保证讲解灵活，用输入抽象与桌面降级保证任何设备条件下都能演示，用本地 / 局域网可配置服务保证断网也能玩完。

**网页发布是附带的加分通道而非项目目标**：v2.0 曾把浏览器访问写成主交付，本版已纠正。若 W2 末评估通过，可复用 §3.7、§10.1~10.7 的 WebGL / WebXR 设计追加一条 HTTPS 演示链接；若社区桥接包、URP 迁移或 WebGL 平台限制导致成本过高，则按 R-16 整体放弃，主线功能、验收与进度均不受影响。这种"主线与附加路线解耦"的安排，比把全局排期押在实验性依赖上更稳健，也更符合课程作业"先把 VR 游戏做出来"的要求。

主要技术风险集中在**PC VR / SteamVR 环境可用性（R-01）**与**网页路线挤占工期（R-16）**两处，分别通过 W1 空场景门禁与 W2 末 Go/No-Go 决策控制。后续工作按 §13 扩展机制追加，候选方向包括：手部追踪、流式 AI 输出、多轮追问、成绩单导出与考核模式；网页发布作为 `EXT-01` 保留登记。

---

## 附录 A 术语表

| 术语 | 说明 |
|---|---|
| 主线（P0） | Unity 原生 VR 游戏及其工程、规则、AI、评分与构建包；本项目唯一必交付部分 |
| 可选附加路线（OW） | WebGL / WebXR 网页发布，P2，W2 末 Go/No-Go，可整体放弃 |
| Go/No-Go 评估 | W2 末三人共同决定是否启用网页路线的单次决策，结果登记进 `EXT-01` |
| OpenXR / XR Plug-in Management | Unity 官方 XR 运行时与 provider 注册机制，主线 6DoF 输入来源 |
| PC VR | 由 Windows 主机驱动头显的运行形态；本项目主交付目标设备，构建目标为 Windows Standalone x64 |
| SteamVR | PC 端 OpenXR 运行时实现，负责头显与手柄设备接入；与 OpenXR provider 版本一同锁定 |
| ★ WebXR Device API | ★ 仅附加路线：W3C 浏览器沉浸式 VR/AR 标准接口；要求 secure context |
| secure context | HTTPS 或 localhost 等浏览器认定为安全的上下文，`navigator.xr` 仅在此可用 |
| 跨源隔离 | COOP + COEP 共同达成的状态，`self.crossOriginIsolated === true` |
| COOP / COEP / CORP | `Cross-Origin-Opener-Policy` / `Cross-Origin-Embedder-Policy` / `Cross-Origin-Resource-Policy` |
| Mixed Content | HTTPS 页面请求 HTTP 资源，浏览器主动拦截 |
| 同源反代 | 由同一域名下的 nginx 将 `/api` 转发到本机后端，前端只用相对路径 |
| WebXR Export | ★ 仅附加路线：De-Panther 维护的 Unity WebXR 桥接包（OpenUPM，Apache-2.0，实验性） |
| ★ jslib | ★ 仅附加路线：Unity WebGL 的 JavaScript 插件，用于 JS ↔ C# 互操作 |
| `stepIndex` | 客户端与后端之间唯一的位置约定，取值 1–8 |
| 渐进增强 | 本地反馈 0ms 先出，AI 结果异步追加，服务不可用时功能不缺失 |
| 单飞（SingleFlight） | 同一时刻只允许 1 个在途 LLM 请求，防并发打爆显存 |

## 附录 B 零件清单

| partId | 资产 | 面数目标 | 备注 |
|---|---|---|---|
| `case` | pc-case.glb | ≤15k | 侧板可开合 |
| `mb` | motherboard.glb | ≤10k | 标出铜柱位 |
| `cpu` | cpu.glb | ≤2k | 三角标记清晰 |
| `cooler` | cpu-cooler.glb | ≤6k | 风扇可转 |
| `ram_1 / ram_2` | **B 自制** | ≤1k | 缺口 + 卡扣造型 |
| `ssd` | ssd.glb | ≤2k | M.2 形态 |
| `gpu` | graphics-card.glb | ≤8k | 金手指 + 挡板 |
| `psu` | power-supply-unit.glb | ≤4k | 24pin / 8pin |
| `cable_24p / cable_8p` | ethernet-cable.glb 改造 | ≤1k | 简化为固定曲线，两端吸附 |
| `mouse_pad` / `gaming-pc` | 参考/装饰 | — | 完成态对照 |

## 附录 C 答辩问答预案（节选）

| 追问 | 回答要点 |
|---|---|
| 你们为什么不做成网页？Unity 不是不支持 WebXR 吗？ | 课程重点是**在 Unity 上做 VR 游戏**，网页只是附带的演示通道。主线走 Unity 官方 OpenXR + XRI，官方支持、风险可控；网页路线需社区 `WebXR Export`（实验性、要求 URP）+ HTTPS + 安全头，成本与不确定性都高。我们把它降为 P2 并在 W2 末做 Go/No-Go 评估，做不出就整体放弃，不影响主线验收（R-16）。 |
| 为什么主交付选 PC VR 而不是 PICO 一体机？ | 三点：① 现有 `client/` 是 Windows / Unity 2022.3 工程，OpenXR + SteamVR 是官方支持路径，W1 空场景即可验证，无需 Android 构建环境与厂商 SDK；② 一体机受移动算力与散热限制，须重做减面、烘焙与分辨率预算，还要维护设备分发与 `adb` 调试链路，六周内会挤占教学逻辑与 AI 助教的排期；③ PC VR 天然带桌面降级，答辩现场即使借不到头显也能完整演示（R-01 / R-14）。一体机作为 §13 扩展方向登记，不占本期范围。 |
| ★ 如果启用网页路线，为什么必须 HTTPS？配了哪些头？ | 仅附加路线：WebXR 要求 secure context；COOP/COEP 用于跨源隔离与 WASM 线程，CORP 配合 COEP，Permissions-Policy 放行 `xr-spatial-tracking`，CSP 放行 `wasm-unsafe-eval`。用 `curl -I` 与 `crossOriginIsolated` 验收。 |
| AI 后端部署在哪？学生能直接连吗？ | 默认本机 / 局域网（`ServerConfig.BaseUrl` 可配置），也可整体关闭走离线话术库；★ 仅当启用网页路线时改为 nginx 同源 `/api` 反代并收敛到 443。演示侧零网络配置。 |
| AI 会不会判错？ | 判定完全由 C# 规则引擎（坐标/角度/依赖）完成，AI 只做讲解。判定有 100% 分支覆盖的单元测试；AI 用知识库锚定 + 限长 + 越界拒答控幻觉。 |
| 断网/后端挂了怎么办？ | 本地话术库 0ms 先出，AI 结果异步追加；超时 3s 静默放弃；HUD 只显示一次"离线模式"角标。TC-40 全流程演练，装机闭环 100% 可完成。 |
| 24/24 评测是不是自己考自己？ | 是。自动评测用同一套标签打分，只能证明没答错人，不能证明答得好；报告已声明局限并附 2 人独立人工评分表（可用率 ≥85%）。 |
| 为什么 8 步顺序和常见教程不同？ | 按真实装机物理顺序：大件先在机箱外预装再入箱。这是教学正确性修正；`stepIndex` 为前后端契约，三处数据源强制一致并跑 TC-30。 |
| 为什么不做螺丝？ | 主流 VR 手柄无力矩反馈，多圈旋转体验差且挫败；改卡扣/免工具，信息卡说明真实情况，教学目标不损失。 |
| 三人怎么分工？ | A 程序（规则与桥接）、B 美术（资产与表现）、C 交互设计 + AI 助教 + 集成部署；目录即边界，RACI 与产出物清单见 §7，Git 历史与 PR 评审记录可作证。 |
| 网页发布放弃了会不会扣分？ | 不会：§12 把网页项列为 A1~A6 加分项，主线 18 项独立判定；放弃时按 §13 `EXT-01` 与实验报告如实说明技术原因，属于范围管理而非缺陷。 |

## 附录 D 参考文献与资料

| # | 资料 | 说明 | 访问日期 |
|---|---|---|---|
| 1 | W3C, *WebXR Device API* | immersive-vr 会话与 secure context 要求 | 2026-12-03 |
| 2 | MDN, *Cross-Origin-Opener-Policy / Cross-Origin-Embedder-Policy / crossOriginIsolated* | 跨源隔离条件与调试方法 | 2026-12-03 |
| 3 | De-Panther, *unity-webxr-export* (GitHub / OpenUPM) | WebXR Export 与 WebXR Interactions，Apache-2.0，Unity 2020.3–6 支持、0.20.0 起移除 Built-in 支持、浏览器兼容列表 | 2026-12-03 |
| 4 | Unity Manual, *WebGL platform / WebGL build settings / WebGL browser compatibility* | 平台限制、压缩、模板、内存 | 2026-12-03 |
| 5 | Unity Manual, *XR Plug-in Management* | provider 注册机制 | 2026-12-03 |
| 6 | MDN, *Mixed content / Permissions-Policy / Content-Security-Policy* | 安全头语义 | 2026-12-03 |
| 7 | nginx Documentation, *ngx_http_proxy_module / ngx_http_headers_module* | 反代与响应头配置 | 2026-12-03 |
| 8 | Ollama Documentation, *API / keep_alive* | 本地推理接口 | 2026-12-03 |
| 9 | FastAPI / Pydantic Documentation | 接口校验与 OpenAPI | 2026-12-03 |
| 10 | Steam, *PC Building Simulator* | 对标产品功能分析 | 2026-12-03 |
| 11 | 组内《协作开发与配置管理规范 v2.1》 | 分支、评审、构建与发布流水线 | 2026-12-03 |
| 12 | Unity Manual, *XR Plug-in Management / OpenXR / XR Interaction Toolkit* | 主线 XR 接入依据 | 2026-12-03 |
| 13 | Unity Manual, *XR Device Simulator* | 无真机时的开发与演示证据 | 2026-12-03 |

> ★ 社区包版本仅在启用网页路线时锁定；**主线锁定 XRI / OpenXR 版本**并写入 `Packages/packages-lock.json`，在变更记录中补记。

## 附录 E 需求追溯矩阵（完整表另附 `docs/test/Traceability.md`）

见 §3.11 节选；完整矩阵由 C 在 W2 前生成并随每次 PR 更新，字段：`FR / 模块 / 责任 / 优先级 / 测试用例 / 里程碑 / 状态`。

## 附录 F 待确认事项与已拍板决议

> **已拍板决议（2026-12-03，组内）**：主交付目标设备 = **PC VR（Windows Standalone x64 + OpenXR / SteamVR）**，不构建 Android / PICO 一体机 APK。该结论对应原第 7 项，状态为「已关闭」；其决定的 §10.0 构建平台、provider、E1 测试环境与 W1 门禁已同步写入正文。**仍待确认**：第 2 项头显具体型号、第 4 项 `stepIndex` 顺序等。

| # | 事项 | 影响 | 建议截止 |
|---|---|---|---|
| 1 | ★（仅网页路线）校内 HTTPS 域名与证书由谁提供 | 阻塞加分项 A2~A4，**不阻塞主线** | W2 末启用后再议 |
| 2 | 现场可用 PC VR 头显型号 | 决定 E1 环境与 SteamVR / OpenXR 兼容性验证（provider 已由第 7 项锁定）；关联 R-01 | W1 第 1 天 |
| 3 | 服务器是否有 ≥8GB 显存（决定 7B / 3B） | 影响 p95 延迟 | W1 |
| 4 | `stepIndex` 采用 v2.0 物理顺序还是 v1.1 顺序 | **阻塞 A 与 C 联调** | W2 前 |
| 5 | P1 语音（ASR/TTS）是否纳入评分"创新性" | 决定是否提优先级 | W3 |
| 6 | 是否要求手机端 / 网页访问（若否，网页路线直接不启用） | 影响 Go/No-Go 决策 | W2 |
| 7 | ✅ **已拍板（2026-12-03）：主交付目标设备 = PC VR（Windows Standalone x64 / OpenXR + SteamVR）** | 已定：§10.0 平台 = Win x64；provider = OpenXR（SteamVR 运行时）；E1 = Windows PC + PC VR 头显。**一体机 / PICO / Android APK 不再评估**，移入 §13 扩展预留 | 已关闭 |
| 8 | **网页附加路线是否启用（Go/No-Go）** | 决定 §3.7 / §10.1~10.7 / A1~A6 是否执行；不启用即关闭 `EXT-01` | W2 末 |
| 9 | 答辩现场是否有可用头显与运行环境 | 决定 E1/E2 取证方式与 R-14 预案 | W5 |
