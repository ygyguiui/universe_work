# 星隙装机工坊 · STARFORGE

第一人称“把鼠标当手柄”的写实装机模拟器：穿过太空工作室的传送门，到霓虹集市五家精品店挑选 CPU、显卡、内存、硬盘和主板；回到工坊后，亲手把配件从桌上拿起来、走到机箱旁，对准插槽一件件放进去，最后点击实体电源键点亮主机。

**Unity 2022.3.62f3c1 · Built-in RP · 主体 3D 世界已烘焙为 `Main.unity` 中可编辑、可保存的静态场景与持久化资源；无外部付费资源包。**

![工坊初始画面：右侧是新增的配件待装台](Docs/Screenshots/01_studio_initial.png)

## 最新布局调整（机箱竖立、玻璃/主板面正对玩家 + 双桌并拢）

![Play 初始视角：主机竖立，侧透面朝向玩家，显示器桌与主机桌相邻](Docs/Screenshots/17_upright_case_play_layout.png)

- **主机竖立、安装面正对玩家**：`AURORA-X // Host Rig` 根节点位置为 `(1.300, 1.305, 2.880)`，Euler 为 `(0, -72, 0)`。机箱保持正常立式放置，**烟熏钢化玻璃所在一侧（也就是主板安装面）转向玩家出生方向**，不再是只露出窄侧面的斜放。靠近主机时可以直接看到机箱内竖直的安装平面与 5 个全息靶心；拿取配件后走到桌前，对准插槽点左键 / `E`，CPU 散热器、GPU、两条 DDR5 内存、NVMe SSD、主板会分别装入竖直对应的位置。玻璃透明度降为约 3%，不遮挡内部观察。
- 机箱内部 `Mounted Hardware Frame`、桌面待装台交互与 16 个预制体无需改动；它们随 `AURORA-X // Host Rig` 根节点新朝向自动生效；`CaseController.GetBayMarkerWorld()`、手持对位、实体电源键焦点和安装判定全部使用同一世界坐标。
- **显示器桌向主机桌靠拢 0.72m（保留）**：`Monitor Desk` 与上面的全部桌面物品（超宽主屏、竖屏遥测、两只音箱、数位板、粉色桌垫、笔筒/触控笔）统一右移；显示屏和文字叠层挂在 `Monitor Desk // Display and Accessories` 这个可整体移动的静态节点下。显示器桌右边缘现在约在 `x=-0.51`，主机桌左边缘约在 `x=-0.415`，两桌间隔只有约 **9.5cm**，视觉上紧邻同一排工作台。玩家出生点仍在两桌正前方的 `(0, 0.035, -0.88)`，开场即可看到左侧双屏桌、中间竖立且玻璃朝向自己的主机和右侧待装台。

![Edit Mode：竖立的机箱、正对玩家的玻璃面与并拢后的双桌均为可编辑静态对象](Docs/Screenshots/18_upright_case_edit_mode.png)

## 真实装机规则与无结算开机流程（最新）

五件硬件放入并不等于可以立刻开机。现在流程增加两道实际装机约束：

1. **必须先把主板装入机箱**。主板是整机骨架；CPU、显卡、内存、SSD 任何一件在主板安装前都不能入箱。拿在手里靠近机箱时会明确提示“还装不进去 · 主板是整机的骨架，必须先把主板固定到机箱里”，不会消耗配件、不会误装；左上目标箭头优先指向待装台上的主板。主板装好后其余四件可任意顺序安装，仍然只用第一人称准星、左键 / E。
2. **五件硬件全部就位后，还要连接两根真实供电线**：
   - `24-PIN ATX`：主板 24-pin 主供电接头，位于机箱内左下（青蓝色发光环与 `24-PIN ATX` 标签）。
   - `8-PIN CPU`：CPU 8-pin 供电接头，位于机箱内右上（琥珀色发光环与 `8-PIN CPU` 标签）。
   - 拿准星对准接头，点击左键 / 按 `E` 才会“锁紧”。每接好一根，发光环变成绿色对勾 `OK`，HUD 目标自动指向下一根未接的线。
   - **若在供电线未接齐时按红色电源键，主机不会启动**：只播放错误音并提示“按电源键没有反应 · 主板 24-pin 与 CPU 8-pin 供电线都还没接”。即使只接了一根也不能开机。重置或更换已安装硬件会断开供电线，需要重新接。
3. **取消 SYSTEM ONLINE 结算弹窗与开机运镜**：按下电源键后**没有任何镜头动画、自动转场、自动站位或 HUD 隐藏**，不弹出任何评分/结算面板，不释放鼠标，不暂停玩家控制。玩家仍保持按下电源键时的位置与视角，HUD 清单五项变为“运行”，左上提示“主机已通电 · Orbital OS 正在启动”；**当场用 `WASD` / 鼠标就能自由走动、转头，走到左侧双屏前观看开机过程**。屏幕在后台自行播放 POST → 启动标志 → 欢迎 → 桌面，约 2.5 秒后 HUD 提示“装机完成 · SYSTEM ONLINE”。评分/参考价仍只作为右上 HUD 装配清单的参考信息，不再作为阻断操作的结算页。
4. 按 `F2` 仍可随时清空重开；重置同时复位主板顺序、两根供电线、电源与屏幕状态。
5. **拿取可取消，配件放回原位**：在待装台拿起任意配件后，只要暂时不能合法装入（还没对准正确的机箱插槽，或虽然对准但因主板尚未安装而被前置规则拦截），**再次点击鼠标左键（或按 `E`）就会把它放回待装台原来的料位**，桌面模型恢复显示，可重新拿起，不会误装；底部提示会显示“手中：型号 · 再次点击左键可放回”。只有靠近机箱、对准正确靶心且满足前置规则时，左键 / `E` 才是装入。

![五件硬件装好但还没接供电线：两个发光接头出现，目标提示还不能开机](Docs/Screenshots/19_cables_required_before_boot.png)

![两根供电线锁紧后出现绿色对勾，目标才切换到按下红色电源键](Docs/Screenshots/20_power_leads_connected.png)

## 快速开始

1. 用 Unity Hub 打开 `D:\unity hub\Project\My project (16)`（编辑器版本 2022.3.62f3c1）。
2. 打开入口场景 `Assets/Scenes/Main.unity`（Build Settings 第 0 项），点击 **Play**。
3. 点击 Play，等待约 1 秒开场淡入完成后，用鼠标点击一次 Game 视图捕获指针；右下角 HUD 是装机清单，左上是当前目标与方向箭头。

## 可编辑静态场景（重要）

`Assets/Scenes/Main.unity` 现在不是空壳：它是约 **5.99 MB、2711 个 GameObject、2331 个 MeshRenderer、22 盏 Light** 的真实场景文件。在 **Edit Mode（不按 Play）** 下就能直接看到、展开、选择和移动物体。

![Edit Mode：真实层级、PartsBenchController 参数面板与场景可见](Docs/Screenshots/15_edit_mode_static_scene.png)

- 顶层仍是 `STARFORGE Runtime`，展开后是 6 个子树：`Deep Space // Orbital Vista`、`STUDIO // Orbital Workshop`（含 PC 桌、机箱、双屏、配件待装台与传送门）、`MARKET // Neon Bazaar`（默认未激活，勾选 Hierarchy 中该物体临时显示，或进入 Play 穿过传送门查看；运行时 Awake 会保持它关闭）、`Global // Cool Celestial Key`、`Main Camera // First Person`、`Player // First Person Explorer`。
- 这是**普通 Unity 场景**：每个墙面、灯带、桌子、显示器、机箱外壳、灯、店内招牌、展品模型都是独立的 GameObject/Transform/MeshRenderer，可直接在 Inspector 改 Position/Rotation/Scale、颜色材质、灯光强度等；按 `Ctrl+S` 会保存。若 Scene 视角没有对准目标，在 Hierarchy 中双击物体或选中后把鼠标移到 Scene 视图按 `F` 聚焦。
- **持久化资源**在 `Assets/Generated/StaticWorld/`：`Materials/`（320 个材质 `.mat`，含预制体共享材质与新增两个供电接头材质）、`Meshes/`（84 个自定义圆环/弧/星场网格 `.asset`）、`Textures/`（25 个 PCB、拉丝金属、墙地顶、行星/星云、POST/开机屏幕等贴图 `.asset`）。MeshRenderer 直接引用这些资源，可换材质、复制/另存改单资产；注意同一共享材质被多处使用时修改会影响全部引用处。静态 TextMesh 标签用 `StaticWorldFontBinding` 在编辑/运行时恢复系统动态字体。
- **数据层可调**：选中 `PARTS BENCH // Staging Table` 的 `PartsBenchController` 可在 Inspector 看到并编辑 `WorkLightIntensity` 等序列化字段；场景内 22 盏 Light 的强度/颜色/范围、材质发光、Transform 都可直接调。若要改**下一次选择配件时的动态生成外观**（桌上有五件料位的默认实体位置虽已烘焙但仍由控制器按状态实例化），对应参数/结构在 `Assets/Scripts/World/PartsBenchController.cs` 与 `HardwareModels.cs`。
- **仍为状态驱动、不在静态场景里的部分**：HUD/Canvas（`GameUI` 运行时创建，文字和布局随目标、商店动态更新；评分结算面板已移除）；玩家选中后放到桌上的五件实体模型、手中模型与装入机箱的五件模型（由 `PartsBenchController.RefreshFromState()` / `CaseController.RefreshFromState()` 按 `GameState` 和型号生成/移除）；运行时合成音效。两个供电接头、发光环、连接后的对勾标记都作为 `AURORA-X // Host Rig` 的静态子物体烘焙保存在场景中，可在 Hierarchy 展开和编辑。
- **只烘焙一次即可**：菜单 `STARFORGE > Bake Static World (rebuilds Main scene)` 是重生成工具（`Assets/Editor/StarforgeStaticBaker.cs`）；它会把程序化生成结果重新写成静态场景并**覆盖手工编辑**。现在交付的 `Main.unity` 已烘焙完成，日常微调请直接在 Unity 中改并保存，不要再次运行该菜单。
- 运行时 `CyberForgeApp.Awake()` 不再调用 `SpaceEnvironment.BuildDeepSpace` / `StudioWorld.Build` / `MarketWorld.Build` / `BuildCameraAndPlayer`，而是绑定上面这些已序列化引用，并从场景收集 `Interactable`，从已保存的 `portalZones` 读取传送范围；只创建短暂的 HUD、音频和输入控制逻辑。未来升级 VR 时，可直接沿用这个静态场景，把 PC 相机/输入控制器替换为 XR Rig 即可，不需要重做场景资产。

## 本轮强化：可复用配件预制体、机箱细节与真实开机屏幕

### 1. 配件预制体（`Assets/Prefabs/Hardware/`，16 个）

- **15 个可选配件预制体**：`CPU_*` ×3（i5-13600K / i7-14700K / i9-14900K）、`GPU_*` ×3（RTX 4060 / RTX 4070 SUPER / RTX 4090）、`RAM_*` ×3（16GB DDR4 / 32GB DDR5 / 64GB DDR5）、`Storage_*` ×3（1TB SATA / 2TB NVMe / 4TB Gen5）、`Motherboard_*` ×3（B760M / Z790 / Z790 PRO）。每个预制体都是可直接拖入场景、在 Prefab Mode 继续编辑的独立模型：完整写实几何、`HardwareDynamic`（灯效、风扇转子）、共享持久材质/网格/贴图。
- **1 个独立 CPU 散热器预制体**：`CPU_AURORA_TowerCooler.prefab`，仅在 CPU 装入机箱时作为子物体挂载，带独立风扇转子/灯效；在待装台/手中仍是 CPU 芯片本体。
- 运行时 `PartsBenchController`（桌面待装）、`CaseController`（机箱内安装）和 `AssemblyDragController`（手持）完全改用 `HardwareModels.InstantiateHardware()` 从预制体实例化；不再在 Play 中重新生成这些几何。`HardwareModels.BuildModel` 只在编辑器的静态烘焙/预制体制作时使用。清单 `Assets/Resources/HardwarePrefabLibrary.asset` 保存 15 个模型引用 + 散热器引用，由 `Resources.Load` 取得。
- 修改某个配件外观时：双击 `Assets/Prefabs/Hardware` 中对应预制体，在 Prefab Mode 改网格/材质/Transform 并保存，所有后续市集外展示、桌面待装、手持、装入都会使用更新后的预制体。

### 2. AURORA-X 机箱结构强化

- 外部增加锻造装甲护肩、斜切前装甲、两侧装甲导轨与拉丝倒角条、进风口 **9 条交叉菱形防尘网栅 + 横向格栅矩阵**、顶部网状散热甲板与 **2 把顶部排风扇**、后部 **120mm 排风扇和 6 槽 PCIe 挡板**、进气上下金属压条、前置 `AURORA-X // ORBITAL EDITION` 铭牌。
- 内舱通过烟熏钢化玻璃可见：额外添加 **2 个橡胶走线胶圈、显卡防下垂支撑立柱/橡胶垫、电源仓 5 个散热开孔、PSU 仓与线材、顶部/底部光带**；原有机箱外壳、预装 850W 金牌电源、前置三风扇、实体电源键及全部安装位置/光源均保留并仍可编辑。
- 所有外壳装甲、网栅、螺丝、风扇、灯带是 `AURORA-X // Host Rig` 下真实序列化子物体；可在 Hierarchy 展开逐个换材质或移动。

### 3. 屏幕不再只是壁纸：真实开机显示序列

按下实体电源键后，主显示器不是立刻显示一张静态底色，而是由静态场景里挂载的 `ScreenDisplay` 按阶段真正切换屏幕材质与 TextMesh 叠层（自动测试覆盖 0→3 阶段）：

1. **开机启动画面（0.60s）**：普通黑底启动屏，中间显示 `STARFORGE`、中文“正在启动，请稍候…”与“正在初始化硬件”，不再显示英文 BIOS 调试列表。
2. **蓝色“正在启动”画面（1.10s）**：常见蓝色渐变启动背景 + 白色四格窗形系统标志 + 圆形加载环，下方中文“正在启动 / 请稍候…”。
3. **中文欢迎界面（0.72s）**：柔和蓝色背景 + 圆形用户头像 + “欢迎”“正在准备你的桌面…”“你的文件和应用即将就绪”。
4. **普通中文电脑桌面**：亮蓝色折叠丝带壁纸；左上排列两列桌面图标：**此电脑、回收站、浏览器、文档、图片、设置**（配显示器/回收站/浏览器/文档/图片/齿轮图形和中文字标签）；底部为熟悉的系统任务栏：开始图标、带放大镜和“搜索”字样的搜索框、文件资源管理器/浏览器/微信/应用/设置等常用应用图标、系统托盘、“中”输入法指示、时间 `22:48` 与日期 `2026/12/19`。竖屏副显示器显示配套蓝色中文锁屏：`星隙电脑`、大号时间 `22:48`、`2026年12月19日 星期六`、`按任意键继续`。整个开机序列只是显示器内容和灯效随时间变化；**玩家视角从按下电源键起就完全自由**，没有运镜、没有镜头切换、没有自动走位，也不弹结算窗口。想看清开机过程，直接转身/走到左边屏幕前即可。

相关资源是可编辑的：`Monitor // Screen Startup / Starting / Screen Welcome / Screen Standard Desktop` 四个 Unlit 材质、`Monitor // Screen Secondary Lock` 以及 25 张纹理中的 `boot_display_stage_0..3.asset`、`monitor_portrait_desktop.asset` 都在静态资产目录；所有中文屏幕文字为 `STARFORGE Runtime` 下独立的 TextMesh 叠层（如 `OS Overlay // Standard Desktop`、`OS Overlay // Secondary Lock Screen`），已在烘焙时改为朝向玩家的 `localYaw = 0`，可改字、改位置或替换贴图。

## 怎么玩：像 VR 手柄一样亲手装机

> 没有“一键安装”按钮，也不再弹出固定镜头的装配面板。购买、拿取、定位、装入、开机都在同一个连续的第一人称空间里完成。

| 操作 | 输入 |
| --- | --- |
| 行动 | `W A S D`，`Shift` 疾跑 |
| 环顾 / 瞄准 | 捕获鼠标后移动鼠标；也可用方向键步进转向（每次左右 15°、俯仰 8°） |
| 拿起 / 放回 / 装入 / 接供电 / 开机 | 屏幕中央准星对准目标后 **点击鼠标左键** 或按 `E`（点按，无需一直按住）；拿着配件但未对准正确插槽时，再点一次左键即把配件放回待装台原位 |
| 释放鼠标 | `Esc`；再次点击 Game 视图捕获 |
| 重置演示 | `F2` |

### 一局完整的流程

1. **初始星隙工坊**：主机桌上已有 AURORA-X 侧透机箱、RGB 风扇、850W 金牌电源和红色实体电源键；左侧双屏待机。主机右边新增一张带台灯、防静电垫和彩色料位的 **配件待装台（PARTS BENCH）**，一开始台面是空的。
2. **穿过传送门去霓虹集市**：按左上导航箭头转身，对准量子传送门按 `E` / 左键或直接走进传送门。集市里有 GPU、CPU、RAM、SSD、MB 五家店，各 3 款；卡片可以反复比较、更换。选完五类后，走回发光返回门（也可用 `E` / 左键聚焦返回门）回到小房间。
3. **配件已经摆在桌上**：回到工坊的瞬间，刚选购的五件配件会实体出现在右侧待装台上：i7 处理器、RTX 4090 三风扇显卡、两条 DDR5 内存、M.2 NVMe 硬盘和 Z790 主板。HUD 清单同步显示型号和“待安装”。
4. **走到配件台前，用“手柄”准星拿取**：面向待装台向下看，把屏幕中央准星移到某个配件上。该配件会亮起、轻微抬升，底部出现 `拿起 · i7-14700K` 提示；点左键或按 `E`，桌面上的那件实物就会消失，转而以写实模型浮在你的右下视野中，随准星转头、随身体移动，并带有轻微呼吸摇摆。**如果改变主意，再点一次左键（或按 `E`）就会把它放回原来的料位**，待装台模型和可拾取状态恢复。第一次装机的左上目标会先指向主板，提示“先安装主板 · 型号”。如果先拿了其他配件，仍可拿在手里观察，但主板未固定的情况下机箱不会接受它，并有明确提示。
5. **拿着它走到机箱旁**：用 `WASD` 从右侧配件台走向主机玻璃侧（玻璃和主板安装面正对玩家）。靠近机箱后，机箱内部只亮起**与手中配件对应**的彩色全息靶心（例如手里是 RTX 4090，就显示 `GPU` 环形靶心）。移动鼠标让中央准星对准靶心。
   - 距离太远时点击：提示离机箱还有多少米，配件仍在手里，不会凭空装入。
   - 准星没对准时点击：提示尚未对准插槽，配件仍在手里。
   - 对准时环变为绿色、高亮放大，底部提示变成 `对准完成 · RTX 4090`；此时点击左键或按 `E`，手里的模型被放入机箱，机箱内部弹出真实散热器 / 显卡 / 内存 / 硬盘 / 主板，HUD 清单对应项由“待安装”变绿为“已安装”。
6. **先装主板，再逐件装入另外四件**：推荐顺序为 **主板 → CPU → 内存 → NVMe → 显卡**（主板之后其余四件不强制先后）。主板装好后再去配件台拿 CPU；CPU 入位会自动扣上塔式散热器；随后依次安装内存、SSD、显卡。桌面料位逐个空出来，机箱内部逐步填满。任何错误点击都不会丢件、不会误装；未先安装主板时点击装入只会得到解释提示且配件仍在手中。
7. **五件硬件全部装完后，接好两根供电线**：此时清单五项显示“已安装”，但**不是马上按开机**。机箱内出现两个发光接头：青蓝 `24-PIN ATX` 和琥珀 `8-PIN CPU`。走到桌旁用准星分别对准它们点击左键 / 按 `E`；每接一根出现绿色对勾，HUD 目标自动更新。供电线没接齐时按红色电源键没有反应，会显示缺少哪根线的提示。只有两根线都接好后，左上目标才变为“按下机箱电源键 · 开机”。
8. **原地开机，无任何动画，立刻可走动看屏幕**：用准星对准并点击实体电源键（或 `E`）：风扇起转、RGB 点亮，主屏开始 UEFI POST → 开机标志 → 欢迎 → Orbital OS 桌面（约 2.5 秒）。**从按下的同一瞬间起镜头不动、不自动站位、HUD 不消失、鼠标不释放，`WASD` 和鼠标环顾始终可用**；可以立刻左转或走过去看发亮的电脑屏幕。桌面完成后仅在 HUD 提示“装机完成 · SYSTEM ONLINE”，不会弹出或切入任何结算画面。按 `F2` 可清空重开。

## 写实配件模型

为满足“真实实物模型”的要求，配件的 3D 网格已从早期的霓虹示意图**整体重做**。新版按真实硬件的物理结构、比例和元件布局程序化建模，并使用运行时生成的 **PCB 走线/焊盘贴图** 和 **拉丝金属贴图**；灯光只保留少量克制的指示灯、磨砂灯条和可选的显卡/内存光效。

| 类别 | 实物化重建的结构细节 |
| --- | --- |
| **CPU · Intel LGA-1700** | 三档各用一枚独立零售处理器模型：i5-13600K 为完整 3D 刻字顶盖（`INTEL® CORE™ i5`、i5-13600K、SRMBD、X233K681，含 FR-4 基板、背部金色触点与周边 MLCC）；i7-14700K 为实拍顶盖贴图（`INTEL® CORE™ i7`、i7-14700K、SRMB8、X237G007）+ 镍色 IHS 侧边 + 绿色基板 + 背部 LGA 触点实拍贴图；i9-14900K 沿用阶梯式镍镀散热顶盖（IHS）程序化模型，刻 `intel CORE i9` 标识与底部触点阵列。 |
| **GPU · NVIDIA GeForce RTX** | RTX 4060 双风扇，4070 SUPER / 4090 三风扇（4090 更长更宽）；每颗为 11 片后掠叶片、三级收窄的轴流叶轮，带电机轮毂、定子支撑、机加工外圈。独立 PCIe PCB、拉丝铝背板与背部风道槽、**真实露出的顶部散热鳍片阵列、铜质均热条**；背侧钢质 I/O 挡片与螺丝、金手指 PCIe x16 触点与缺口、DisplayPort/HDMI 位、8-pin 或 12V-2×6 供电塑壳与金色针脚、风扇支架螺丝、仅在顶部保留的细磨砂灯带与微小状态灯、丝印型号和显存标识。 |
| **RAM · 双通道 DDR4/DDR5 套条** | 三档各用一款独立零售内存套条（源模型为双条套装，游戏按单条预制体在 A2 / B2 各放一条）：入门档为 Corsair Vengeance RGB PRO DDR4（黑色阳极铝马甲、顶部幻彩 RGB 导光条、CORSAIR / VENGEANCE RGB PRO 丝印）；进阶档为 KLEVV FIT V DDR5 White（33mm 低矮白色铝制散热片、无光、KLEVV / FIT V 丝印）；旗舰档为 T-Force DELTA RGB DDR5（黑色碳纤维纹理马甲、顶部 120° 超广角导光条、T-FORCE / DELTA RGB 丝印）。每条均含金手指、防呆缺口与 PCB / 颗粒细节。 |
| **SSD · 2.5" SATA 或 M.2 2280 NVMe** | 入门 NOVA 是拉丝铝 2.5 寸金属壳：倒角上盖、四颗角螺丝、黑底产品贴纸（品牌、Solid State Drive、1 TB、SATA III 6Gb/s、型号与序列条码）、活动指示灯、尾部 SATA 数据/供电塑壳和金色针脚。PULSE 2TB 与 APEX 4TB 是 M.2 2280 PCB：金手指、M-key 缺口与安装缺口、主控芯片（PULSE C4 / APEX C5）、4 颗 NAND BGA、DRAM、PMIC 及周边电容电阻；低矮金属散热盖带机加工槽与印字，尾部微型活动灯。 |
| **主板 · ATX（B760M / Z790 / Z790 PRO）** | 全尺寸 ATX PCB 与真实安装孔铜环；LGA-1700 插槽的塑料框、阵列金色触点、银色 ILM 压框与扣杆、Pin-1 标记；后部 I/O 散热装甲 + 风道鳍片；顶部与侧边 VRM 鳍片及铜热管、电感、固态电容；4 条 DIMM 插槽与卡扣；3 条 PCIe 插槽（主插槽带钢质加固）；M.2 散热装甲、第二 M.2 接口；带鳍片的芯片组装甲与 CR2032 纽扣电池；24-pin ATX、8-pin EPS、4 个 SATA、风扇/USB/前面板针座与丝印（CPU_FAN、PCIEX16、品牌）。 |
| **CPU 塔式散热器（装入后）** | 铜底/镀镍均热底座、4 根铜/镀镍热管、17 片独立铝鳍片、深色顶盖与风扇框架；9 叶小轴流风扇带轮毂罩。 |

> 说明：上述模型是**参照真实产品的结构、元件布局和外观特征制作的程序化写实重建**，用于本 Demo 的沉浸式装机体验；它们不是 Intel/NVIDIA/各品牌提供的官方 CAD、摄影测量或授权 3D 扫描资产。品牌与型号文字用于课程演示中的产品辨识，外观细节在该主题下作了合理演绎。

## 配件目录（5 类 × 3 款 = 15 款）

| 类别 | 入门 | 进阶 | 旗舰 |
| --- | --- | --- | --- |
| **CPU（仅 Intel）** | Intel Core i5-13600K · ¥1,099 · 620 | Intel Core i7-14700K · ¥2,699 · 880 | Intel Core i9-14900K · ¥4,299 · 1000 |
| **显卡（仅 NVIDIA）** | NVIDIA GeForce RTX 4060 8GB · ¥2,199 · 560 | NVIDIA GeForce RTX 4070 SUPER 12GB · ¥4,899 · 820 | NVIDIA GeForce RTX 4090 24GB · ¥14,999 · 1000 |
| **内存条** | Corsair Vengeance RGB PRO 16GB DDR4 3200 · ¥259 · 520 | KLEVV FIT V 32GB DDR5 6000 · ¥699 · 800 | T-Force DELTA RGB 64GB DDR5 6400 · ¥1,599 · 950 |
| **硬盘** | NOVA SATA SSD 1TB · ¥399 · 480 | PULSE NVMe SSD 2TB · ¥899 · 820 | APEX Gen5 SSD 4TB · ¥2,499 · 1000 |
| **主板** | NEXUS B760M // D4 · ¥699 · 520 | AURORA Z790 // D5 · ¥1,699 · 820 | OMEGA Z790 PRO · ¥3,899 · 960 |

参考展示配置：i7-14700K + RTX 4090 + 32GB DDR5 + 2TB NVMe + Z790 PRO，右上装配清单参考分 **4460 / 5000**，参考总价 **¥23,195**。分数仅作为 HUD 中的配置反馈，不再弹出结算页；价格与参数为演示设定，不设预算和兼容性拦截。

## 截图

以下较早的图片通过 `ScreenCapture.CaptureScreenshot` 输出；17–20、23–24 是调整布局、真实供电接线、原地开机与中文屏幕内容时，在 Unity 中实开 Play / Edit Mode 截取的最新状态。

| 初始星隙工坊 + 新增待装台 | 霓虹集市（写实展示模型） |
| --- | --- |
| ![初始工坊](Docs/Screenshots/01_studio_initial.png) | ![霓虹集市](Docs/Screenshots/02_neon_bazaar.png) |
| **站在待装台前：五件已选配件摆在桌上** | **准星对准 RTX 4090，按 E / 左键拿起，模型浮在手边** |
| ![配件台实物](Docs/Screenshots/05_parts_bench.png) | ![拿起 4090](Docs/Screenshots/06_pick_gpu.png) |
| **走到机箱旁：GPU 靶心亮起，准星对准后提示“对准完成”** | **拿起 DDR5 双条内存，板卡/散热马甲/印字清晰可见** |
| ![对准 GPU 插槽](Docs/Screenshots/07_align_gpu.png) | ![手持内存](Docs/Screenshots/08_carry_ram.png) |
| **手拿 PULSE M.2 NVMe** | **手拿 OMEGA Z790 主板** |
| ![手持固态](Docs/Screenshots/09_carry_ssd.png) | ![手持主板](Docs/Screenshots/10_carry_motherboard.png) |
| **五件全部亲手装入，机箱内部与 HUD 清单同步** | **走到正面，红色电源键成为可点击目标** |
| ![全部装入](Docs/Screenshots/11_all_installed.png) | ![电源键就绪](Docs/Screenshots/12_power_ready.png) |
| **五件硬件装好但未接供电线：不能开机，目标指向 24-pin / 8-pin 接头** | **两根供电线锁紧，出现绿色对勾后电源键才有效** |
| ![供电线未接时不能开机](Docs/Screenshots/19_cables_required_before_boot.png) | ![供电线接好](Docs/Screenshots/20_power_leads_connected.png) |
| **中文开机欢迎界面：头像、“欢迎”“正在准备你的桌面…”** | **普通中文桌面：此电脑/回收站等图标、任务栏、开始/搜索、时间日期** |
| ![中文欢迎画面](Docs/Screenshots/23_chinese_welcome_screen.png) | ![中文电脑桌面](Docs/Screenshots/24_chinese_windows_desktop.png) |

其他截图：`screenshots/03_neon_bazaar_selected.png`（五店柜台显示已选配置）、`screenshots/04_cpu_boutique.png`（CPU 三款方案卡片与参数）。

## 工程结构

```
Assets/
├─ Scenes/Main.unity                 # ★ 烘焙后的可编辑静态入口场景（Build Settings index 0，约 6.0 MB）
├─ Generated/StaticWorld/            # ★ 场景持久引用的材质 .mat / 自定义 Meshes .asset / Textures .asset
├─ Prefabs/Hardware/                 # ★ 15 个可选配件预制体 + CPU_AURORA_TowerCooler.prefab
├─ Resources/
│  └─ HardwarePrefabLibrary.asset    # 预制体清单（运行时 Resources 加载）
├─ Editor/
│  ├─ StarforgeStaticBaker.cs        # 一次性编辑器烘焙器：生成静态 Main + 保存动态创建的材质/网格/贴图 + 绑定脚本 GUID
│  └─ DshUnityMcp/                   # 编辑器 QA 桥（辅助，不影响构建）
├─ Scripts/
│  ├─ Starforge.Runtime.asmdef
│  ├─ Core/GameData.cs               # 15 款目录、选配/安装/供电状态、评分与价格
│  ├─ Runtime/
│  │  ├─ CyberForgeApp.cs            # 入口：绑定静态场景、模式、传送、原地通电、目标、主输入路由（无开机运镜）
│  │  ├─ PlayerController.cs         # 第一人称 WASD、鼠标/方向键视角、准星、左键/E 路由
│  │  ├─ Interactable.cs             # 软锁定交互目标（独立文件以持久化脚本 GUID）
│  │  ├─ AssemblyDragController.cs   # ★ 第一人称“鼠标当手柄”：准星选件、手持跟随、插槽判定、错误反馈
│  │  ├─ CaseController.cs           # AURORA-X 机箱、部件安装、全息靶心、开机灯效
│  │  ├─ GameAudio.cs                # 运行时合成点击/拿起/装入/错误/传送/开机等声音
│  │  ├─ CyberBloom.cs / Bob.cs / Spin.cs / Pulse.cs / PortalVortex.cs / ScreenDisplay.cs
│  │  └─ StarforgeQaProbe.cs         # #if UNITY_EDITOR 的 QA 探针，正常游玩惰性
│  ├─ UI/
│  │  ├─ UITheme.cs                  # 配色、动态字体与 uGUI 工厂
│  │  ├─ GameUI.cs                   # HUD、目标导航、准星、Toast、转场
│  │  ├─ GameUI.Assembly.cs          # ★ 第一人称拿取/对准/装入动态操作提示
│  │  ├─ GameUI.Shop.cs              # 五店方案卡片、参数对比与选择
│  │  └─ GameUI.Animations.cs        # 模态动画共享 partial；旧 SYSTEM ONLINE 结算面板已删除
│  ├─ World/
│  │  ├─ HardwareModels.cs           # ★ 写实模型生成器（仅编辑器烘焙/制 prefab）+ InstantiateHardware 运行时从 prefab 实例化
│  │  ├─ HardwareDynamic.cs          # 序列化的灯效/风扇驱动状态（独立文件）
│  │  ├─ PartsBenchController.cs     # ★ 待装台控制器（Inspector 可调）；桌体/台灯/料位已烘焙在场景
│  │  ├─ ProceduralTextures.cs       # 贴图生成器；烘焙时输出持久资产，运行时仅用于动态配件
│  │  ├─ PrimitiveKit.cs             # 材质缓存、基础几何体、圆环/弧、TextMesh
│  │  ├─ SpaceEnvironment.cs         # 星海、带环行星、卫星、深空
│  │  ├─ StudioWorld.cs              # 工坊/POST/Logo/Welcome/Desktop 屏幕构建器（烘焙用）；静态结果已存在场景
│  │  ├─ MarketWorld.cs / ShopKiosk.cs # 集市构建器与店铺状态；静态结果已存在场景
│  │  ├─ StaticWorldFontBinding.cs   # Edit/Play 恢复 TextMesh 系统动态字体
│  │  └─ PortalBuilder.cs            # 传送门着色器膜、弧环、立柱与铭牌
│  └─ Tests/PlayMode/
│     ├─ Starforge.PlayModeTests.asmdef
│     └─ StarforgeFlowTests.cs       # PlayMode 端到端冒烟测试
├─ Shaders/                          # CyberBloom / CyberGlow / CyberPortal / CyberStar
└─ Docs/
   ├─ Screenshots/                   # 与工作区 screenshots 相同的最终截图（含 Edit Mode 证明图）
   └─ TestResults-PlayMode.xml       # 最近一次通过的 NUnit 结果
```

主要设计取舍：

- 待装台五件实物模型全部由 `PartsBenchController.RefreshFromState()` 与 `GameState` 同步：选中且未装入→显示；拿起→隐藏桌面并生成手持模型；装入→桌面料位空出、机箱内对应模型弹出；重新选型 / 重启→自动更新。
- `AssemblyDragController` 不提供按钮式安装入口。`HandlePrimaryInput()` 只判断准星射线命中的待装配件、是否在 2.5m 内、手持部件是否对准该类别靶心，才调用 `CyberForgeApp.CompleteAssemblyInstall()`。错误地点、错误插槽或未靠近都只播放提示，不改变安装状态。
- 准星与目标判定分两条：常规商店/传送门/电源键沿用角度软锁定；3D 实物拿取使用物理射线与准星屏幕距离，避免小元件难以命中。拿起后对机箱靶心也用屏幕距离与距离阈值。
- 电源键仅在 `InstalledCount == 5` 时可点，但 `HandleWorldPower()` / `TryPowerFromAssembly()` 还会强制校验 `AllPowerCablesConnected`（24-pin ATX 与 8-pin EPS 都接好）；`TryPowerFromAssembly()` 是编辑器 QA/备用入口，也遵守同样规则。
- 主板是安装前置条件：`GameState.CanInstallPart(category, out reason)` 统一服务 `GameState.Install()`、拖动控制器提示、`CompleteAssemblyInstall()` 和左上目标；旧“装配台弹窗/一键安装行按钮”和旧评分结算界面已移除。

## 验证记录

- **静态烘焙验证**：Unity 批处理执行 `StarforgeStaticBaker.BakeInBatch` 退出码 0；`Main.unity` 中全部 MonoBehaviour 以脚本资产 GUID 保存（无嵌入式缺失脚本），共 320 个材质、84 个网格、25 张贴图落盘于 `Assets/Generated/StaticWorld/`；同一管线输出 **15 个配件 prefab + 1 个散热器 prefab + HardwarePrefabLibrary.asset**；手工拆分每个 MonoBehaviour 到独立同名文件，保证 Unity 序列化/Inspector 可靠识别。Edit Mode 实开：
  - Hierarchy 可展开看到 `STUDIO`、`MARKET`（含 `PARTS BENCH // Staging Table`、`AURORA-X // Host Rig`、各店铺模型、灯光等）；
  - Scene 视图在未进入 Play 时已渲染出工坊；选中 `PARTS BENCH // Staging Table` 时 Inspector 显示 `PartsBenchController` 的 `Table Center (3.43, 0.79, 2.99)`、`Work Light Intensity 2.85`、`Holders[5]` 等可编辑字段（见 `screenshots/15_edit_mode_static_scene.png`）。
- **烘焙后 Play 验证**：实开 Play，同样显示开场工坊、待装台和 HUD，视觉与之前的运行时生成版一致；Console 0 个 error。
- **编译**：Unity MCP `recompile_scripts` / 烘焙批处理编译成功，0 个 error。
- **供电接线 Play 实开检查**：QA 探针置入推荐配置并装好五件硬件后，实开画面显示两处发光供电接头和“还不能开机 · 还差 2 根供电线”的 HUD；依次接上两根线后，两处变为绿色对勾并提示“全部供电线已接通”。最终取消全部开机运镜后的输入与镜头保持由下方自动化用例逐帧断言验证。
- **PlayMode 自动化冒烟测试（针对烘焙后的 Main.unity，不是运行时重新生成）**（Unity 2022.3.62f3c1 批处理 `-runTests -testPlatform PlayMode`，见 [TestResults-PlayMode.xml](Docs/TestResults-PlayMode.xml)）：每个用例通过 `SceneManager.LoadScene("Main")` 加载静态场景，先断言场景内已有超过 100 个 Renderer 和 `CyberForgeApp`，再开始流程。
  - `Catalogue_Follows_BrandAndQuantityRules` — **通过**：5 类各 3 款；CPU 仅 Intel、GPU 仅 NVIDIA；短名/评分有效。
  - `AssemblyRules_RequireMotherboardFirstAndBothPowerCables` — **通过**：CPU 在主板前安装被拒绝并给出原因；安装主板后才允许 CPU；装齐五件只接通一根线仍不可开机，重复接同一根不会累计，两根都接好 `AllPowerCablesConnected == true`，重置会清除接线状态。
  - `FullJourney_Portal_Shopping_Assembly_And_Boot` — **通过**：传送门进集市 → 5 家商店实际按钮依次选入/换型 → 回工坊 → 按 **主板 → CPU → 内存 → SSD → GPU** 对每件模拟第一人称准星拾取、每件测试再次左键放回与重新拾取、检查错误对位不会误装、对位装入 → 五件后先按实体电源键，断言**依旧未开机、未进入 POST** → 分别用准星对准并点击 24-pin 与 8-pin 接头，断言接线状态变化 → 再按电源键成功启动 → **断言按下瞬间 `PlayerInputEnabled` 仍为真、玩家位置/相机位置/相机朝向/FOV 都不变、HUD 不消失** → 在 POST/开机标志仍在播放期间把第一人称站位与视线移到显示器前，循环等待桌面阶段时每帧断言输入仍启用 → 桌面完成后断言玩家与镜头仍停在自己选择的观看位置、未被吸回或覆盖，**找不到 RESULT MODAL** → `F2` 重置回全空并清除两根线状态。
  - 同一个完整流程还覆盖了**拿取/放回切换**：每一类零件首次拾起后立即再点一次左键，断言配件离手、未安装、待装台模型重新出现，再重新拿起继续测试正确装入；第一次在机箱前故意偏离靶心后第二次点击也能把配件安全放回，不会误装入。
  - 最终测试还验证了**中文显示序列**：刚通电 0.55s 时 `ScreenDisplay.isOn` 为真、仍处于启动/欢迎阶段且普通中文桌面叠层尚未显示；开机结束达到第 3 阶段后 `OS Overlay // Standard Desktop` 才亮起。断言启动阶段 TextMesh 含“正在启动”中文，桌面存在“此电脑”图标标签和“搜索”中文任务栏标签，副屏存在独立的中文锁屏叠层。测试运行的是**预制体实例**（Resource 清单成功加载，未出现缺 prefab 报错），实开 Play 也确认所有中文正常朝向、不再镜像。
  - **总计 3 / 3 通过，0 失败**（真实装机规则、供电线、放回切换与无开机运镜的最终回归，耗时约 11 秒）。该测试用脚本直接设置测试站位和视角后调用实际的主输入处理/准星/交互代码；其中开机后的镜头与位置由测试逐帧断言，不再存在任何脚本驱动的相机移动。

## Demo 范围与注意

- 状态只在内存中，退出 Play 自动复位；没有存档。
- 不模拟预算、接口兼容、功耗上限、尺寸干涉和烤机；当前新增的现实逻辑是**主板先行**与**两路供电接线**，其余四件在主板安装后仍可任意顺序安装；CPU 散热器随 CPU 入位，尚未拆分为独立手动扣具步骤。
- 仅 Built-in RP + Legacy Input Manager；无需 URP/HDRP、新 Input System 或外部汉化字体资源。
- 运行时中文字体取自 Windows 自带 Microsoft YaHei / SimHei 等（本机已验证）；迁移到无中文字体的平台需要替换字体。
- 修改静态场景后请保存 `Main.unity`；若改动脚本，请等脚本编译/资产刷新完全结束后再 Play。**不要**为普通微调再次运行 `STARFORGE > Bake Static World`，它用于从生成器重建并会丢失手工修改。
