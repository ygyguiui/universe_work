# VR 装机模拟器 · 协作开发与配置管理规范

> **项目名称**：VR 装机模拟器（VR PC Assembly Simulator）
> **项目类型**：课程大作业 / 三人协作 / **Unity 原生 VR**（网页发布为可选附加路线）
> **文档版本**：**v2.1**（定位修正版，取代 v2.0）
> **文档状态**：待评审
> **编制日期**：2026-12-03
> **仓库**：`ygyguiui/universe_work`（SSH：`git@github.com:ygyguiui/universe_work.git`）
> **本地工作副本**：`D:\github-work\universe_work`
> **配套文档**：《需求规格与系统设计说明书 v2.1》（`docs/PRD-VR装机模拟.md`）

---

## 摘要

本文是《需求规格与系统设计说明书 v2.1》的配套工程管理文档，规定三人团队在六周周期内如何对 **Unity 原生 VR 工程**（含可选的 WebGL / WebXR 网页发布附加路线）进行版本控制、配置管理、代码评审、持续集成与构建发布。全文按工程规范组织：先给出仓库实测现状与组织职责，再将协作过程拆分为**编号化流程模块**（`PROC-xx`），每个模块定义输入、步骤、输出与**可核验的准出标准**；随后给出配置管理技术方案、质量门禁与测试计划、构建产物与发布流水线、冲突与故障恢复、协作风险登记，并设置扩展预留位与变更登记流程。

**v2.1 定位修正**：v2.0 把"网页发布"当成主交付物来设计流水线，属定位错误。本版把它整体降为 **P2 可选附加路线（OW）**：主线是 Unity VR 工程与原生构建包，`main` 的可发布性、里程碑准出与 PR 门禁均**不依赖** nginx / HTTPS / 安全头；网页相关流程（PROC-09、G-1/G-3、S4/S6）仅在 W2 末 Go/No-Go 评估通过后启用，未通过即整体放弃并在 PRD `EXT-01` 登记。

**关键词**：Git；分支模型；配置管理；代码评审；CI/CD；Unity 原生构建包；可选网页发布；质量门禁；可追溯性

---

## 变更记录

| 版本 | 日期 | 变更摘要 |
|---|---|---|
| v1.0 | 2026-11-25 | 初版，确立三分支模型与提交规范 |
| v1.1 | 2026-12-01 | 补 LFS、UnityYAMLMerge、冲突处理与故障恢复 |
| **v2.0** | **2026-12-03** | **按 WebXR/WebGL 路线重写**：修正仓库路径与实测现状；修订共享分支 rebase 建议；将 PICO SDK 提交步骤替换为 WebXR Export；新增 CI 与三道新门禁；新增网页发布流水线与回滚；新增流程模块编号与准出标准；新增协作风险登记与扩展预留位 |
| **v2.1** | **2026-12-03** | **定位修正**：主交付物改回 Unity 工程 + 原生构建包；网页发布整体降为可选附加路线（P2），从主验收、铁律、里程碑准出、CI 门禁中剥离；新增"附加路线开关"与裁剪登记规则；PROC-08/09、§8~§10、§12、§14 按主/附重排；**补录（同日）**：附录 F 第 7 项拍板为 PC VR，PROC-07/08、准出标准与构建脚本口径同步锁定 Windows Standalone x64 |

### v2.0 事实性修订（对 v1.1 的勘误）

| v1.1 表述 | 实测 / v2.0 结论 |
|---|---|
| 仓库根目录 `D:\universe\universe_work` | **实际为 `D:\github-work\universe_work`**；v1.1 路径不存在 |
| 远程为 `https://github.com/...`，仅有残留分支 `asd` | 远程走 **SSH**；实测分支 `main` / `b/art` / `c/server` / `wsr` / `asd` |
| `core.autocrlf = true`，建议改 false | 已在本机仓库级设为 `false`；但 **`.git/config` 不随仓库分发**，每位组员 clone 后仍须自行设置，见 PROC-01 |
| `.gitattributes` 缺 Python/Markdown 规则 | `c/server` 分支已补 `*.py` `*.md` `*.sh` = LF、`*.bat` = CRLF；LFS 与 UnityYAMLMerge 规则仍待补，见 §7.3 |
| 日常开工用 `git pull --rebase` 拉远程自己的分支 | **仅限个人分支**可用 rebase；**严禁对 `main` 等共享分支 rebase**，且 `merge main` 之后不可再对已推送提交 rebase，见 PROC-02 与 §11.1 |
| §12 要求提交 XRI / PICO SDK 资源 | **已废弃**：PICO SDK 不再使用；主线改为提交 **XRI / OpenXR（SteamVR）provider 声明与 ProjectSettings**（见 PROC-07）；WebXR Export 包声明与 WebGLTemplates 仅属可选附加路线 |
| LFS 主要为 APK（150–400MB）准备 | **"交付物改为 WebGL 站点"已撤回**：主交付为 Windows Standalone x64 构建包，**构建产物不进仓库**；LFS 用于美术源资产（psd/fbx/wav），见 §9.2 |
| 发布 = GitHub Releases 附件 | 发布 = **部署到校内网 nginx + HTTPS + 安全头 + 回滚**，见 PROC-09 |

> **注**：本勘误表为 v2.0 当时结论，其中"交付物改为 WebGL 站点""发布 = nginx + HTTPS"两条**已由 v2.1 撤回**，见下表。

### v2.1 补充勘误（对 v2.0 定位的修正）

| v2.0 表述 | v2.1 结论 |
|---|---|
| 交付物从 APK 变为 WebGL 站点 | **撤回**：主交付物为 Unity 工程 + **PC VR / Windows Standalone x64 原生构建包**（附录 F 第 7 项已拍板；头显型号见第 2 项）；WebGL 站点仅为可选加分项 |
| 发布 = 部署到 nginx + HTTPS + 安全头 | 主线发布 = **产出可运行的原生构建包 + `build-info.json` 版本记录**；nginx/HTTPS 流程仅在附加路线启用时执行 |
| PROC-09 是核心流程、G-1/G-3 是必过门禁 | 二者均标记为 **★ 可选**；未启用时跳过，不阻断 PR 与里程碑 |
| W1 必须锁定 WebXR Export 与迁 URP | 主线 W1 锁定 **XRI / OpenXR / SteamVR 版本（Standalone provider）**；URP 迁移与 WebXR 包只属于附加路线 |

**附加路线开关（写进组内约定）**：W2 末由三人在 PR 或站会记录中做一次 Go/No-Go 决策。未通过时，`deploy/nginx.conf`、`Assets/Plugins/WebGL/`、`scripts/build_webgl.*`、`dist/webgl/` 等目录保持为空或不创建，相关门禁与流程在 PR 模板中标注"未启用，跳过"，**不得因此判定里程碑未准出**。

---

## 1 总则

### 1.1 目的与适用范围

- 目的：保证三名组员并行开发时**代码不冲突、历史可追溯、每个里程碑可发布、答辩有证据**。
- 适用：本仓库全部源码、Unity 资产、后端、文档、部署配置与构建脚本。
- 不适用：构建产物（`dist/`）、虚拟环境、运行时日志、本机编辑器缓存。

### 1.2 八条铁律（v2.0 由五条扩充）

| # | 铁律 | 违反后果 |
|---|---|---|
| 1 | **不用 `git add .`**，只加具体文件或目录 | `Library/`、大文件、临时文件混入 |
| 2 | **不对共享分支 `git push -f` / rebase** | 抹掉组员提交，历史不可恢复 |
| 3 | **不手工编辑 `.unity` / `.prefab` 冲突标记** | fileID 交叉引用错乱，场景必炸 |
| 4 | **提交前先同步 `main`** | 冲突规模滚雪球 |
| 5 | **`.meta` 必须和资源一起提交** | 别人工程里引用全断 |
| 6 | **★ 仅网页附加路线：生产前端代码零 `http://` 绝对地址** | HTTPS 页面 Mixed Content 被拦，AI 全挂；主线原生客户端不受此约束 |
| 7 | **`stepIndex` 契约变更必须三处同步 + 通过 TC-30** | 前后端编号错位，问答答非所问 |
| 8 | **构建产物不进仓库；★ 网页发布必须过安全头校验（仅附加路线）** | 仓库膨胀；网页路线未启用时无此门禁 |

### 1.3 与 PRD 的编号对应

| 本文 | PRD 对应 |
|---|---|
| §3 组织职责 | PRD §7 项目组织与分工 |
| §5 流程模块 | PRD §8 进度计划（M1~M6） |
| §8 质量门禁与测试 | PRD §9 测试计划 |
| §9 构建与发布 | PRD §10 打包与网页部署流程 |
| §10 测试计划 | PRD §9、§12 验收标准总表 |
| §12 风险 | PRD §11 风险分析 |
| §13 扩展预留 | PRD §13 扩展预留 |

---

## 2 仓库现状（实测，2026-12-03）

| 检查项 | 实测结果 | 结论 / 待办 |
|---|---|---|
| 本地路径 | `D:\github-work\universe_work` | v1.1 文档路径有误，已勘误 |
| 远程 | `git@github.com:ygyguiui/universe_work.git`（SSH，免密可用） | 优先 SSH，避免 HTTPS 凭据问题 |
| 远程分支 | `main`、`b/art`、`c/server`、`wsr`、`asd` | `wsr` / `asd` 为早期残留，建议 W6 清理 |
| 当前工作分支 | `c/server`（已推送，9 个提交，48 文件，4073 行新增） | 尚未合入 `main`，须走 PR |
| `server/` | `main` 上仅占位 `server.md`；完整后端在 `c/server` | 待 PR 合并 |
| `client/Assets/` | `Scenes/`、`resources/`、`_Project/Scripts/{Net,Assistant,Debug}` | 无 `Core/` / `Art/`，A、B 产出尚未入库 |
| `resource/` | 10 个 glb，约 17 MB | 已在普通 git 中，单文件最大约 3.2 MB |
| `docs/` | 两份文档（本版已重写） | 需在 `c/server` 或 `main` 提交 |
| `.gitignore` | 含 Unity/Python/OS 三类；`c/server` 追加 `.pytest_cache/`、`server/logs/` | 基本够用，建议补 §7.4 条目 |
| `.gitattributes` | `c/server` 分支含 `cs/js/json/meta/unity/prefab/py/md/sh` = LF、`bat` = CRLF | **仍缺 LFS 规则与 UnityYAMLMerge**，见 §7.3 |
| `core.autocrlf` | 本机仓库级 `false`（来源为 PortableGit 系统级 `true`，已覆盖） | **不随仓库分发**，PROC-01 每人必做 |
| Git LFS | 已安装 3.5.1，未跟踪任何文件 | 需按 §9.2 配置美术源资产 |
| Unity 序列化 | Force Text / Visible Meta Files | 正确，场景可 diff |
| 提交者身份 | `ygyguiui`、`cjleiao5`、`cjleo5` | ⚠️ 后两者疑似同一人两个邮箱，须统一（R-03） |

> **实测方法留档（答辩可展示）**：`git remote -v`、`git branch -r`、`git status -sb`、`git log --oneline -10`、`git ls-remote origin`、`git config --show-origin core.autocrlf`、`git diff --stat main..c/server`。

---

## 3 组织与职责（配置管理视角）

### 3.1 角色、分支与权限

| 代号 | 职能线 | 分支 | 可写路径（白名单） | 只读/禁改 |
|---|---|---|---|---|
| **A** | 程序（客户端/引擎） | `a/client` | `client/Assets/_Project/Scripts/Core/`、`Scripts/UI/`、`Scripts/Core/Input/`、`client/Tests/`、`client/ProjectSettings/`、`client/Packages/`（★ 可选：`Assets/WebGLTemplates/`） | `server/`、`Scripts/Assistant/`、`Art/` |
| **B** | 美术（资产/表现） | `b/art` | `client/Assets/_Project/Art/`、`Prefabs/`、`Audio/`、`resource/`、`docs/design/` | 全部脚本、`ProjectSettings/` |
| **C** | 交互设计 / AI 助教 / 集成构建 | `c/server` | `server/`、`Scripts/Assistant/`、`Scripts/Net/`、`Data/Fallback/`、`scripts/`、`deploy/`、`docs/`（★ 可选：`Assets/Plugins/WebGL/`） | `Scripts/Core/`、`Art/`、`Workbench.unity` 主场景结构 |

**单一所有者文件（禁止并行修改）**

| 文件 | 唯一所有者 | 原因 |
|---|---|---|
| `client/Assets/Scenes/Workbench.unity` | A | 场景 YAML fileID 交叉引用，并行 merge 必炸 |
| `Art_Workbench.prefab` | B | 同上 |
| `Assistant_UI.prefab` | C | 同上 |
| `client/ProjectSettings/*.asset` | A（改前群内告知） | 序列化索引，文本合并极易出错 |
| `client/Packages/manifest.json` / `packages-lock.json` | A（改前群内告知） | 版本必须全组一致 |
| `deploy/releases.json`（主）/ ★ `deploy/nginx.conf`（可选） | C | 版本记录单一真源；nginx 配置仅在附加路线启用时存在 |
| `.gitattributes` / `.gitignore` | C（改前 PR 评审） | 影响所有人 |

### 3.2 每人 Git 侧产出物与准出标准

| 编号 | 责任人 | 产出物 | 准出标准（可核验） |
|---|---|---|---|
| DEL-G-A-01 | A | `a/client` 分支提交历史 | ≥ 15 个语义化提交；无 `update`/`111` 类信息；每个里程碑至少 1 次可构建提交 |
| DEL-G-A-02 | A | 核心模块单元测试与 CI 结果 | `client/Tests/EditMode` + CI 全绿；判定逻辑分支覆盖率 100% |
| DEL-G-A-03 | A | 包版本锁定文件 | `manifest.json` + `packages-lock.json` 已提交；**主线锁定 XRI / OpenXR / SteamVR 版本（Standalone provider）**（★ 网页路线另锁 WebXR Export） |
| DEL-G-B-01 | B | `b/art` 分支资产与 `.meta` | 每个资源均有配套 `.meta`；LFS 规则生效；无 `Library/` 混入 |
| DEL-G-B-02 | B | 资产预算报告 | `docs/design/Asset_Budget.md` 记录减面与体积 |
| DEL-G-C-01 | C | `c/server` 分支后端与助手 | pytest ≥ 19 全绿；4 端点契约测试通过 |
| DEL-G-C-02 | C | `scripts/` + `deploy/releases.json` | **主线**：原生构建脚本、`build-info.json` 与版本记录可追溯；★ 附加路线：nginx 配置、证书说明、`deploy.sh`、TC-43/47 |
| DEL-G-C-03 | C | 评审与测试记录 | `docs/test/Report.md`、`docs/test/Issues.md`、追溯矩阵；PR 均有 Approve |
| DEL-G-C-04 | 全组 | PR 评审记录 | 每个里程碑 PR ≥ 1 人 Approve，描述含"做了什么/怎么验证/有无影响他人" |

### 3.3 Reviewer 指派规则

| 变更范围 | 必须 Reviewer | 附加检查 |
|---|---|---|
| `Scripts/Core/**` | C 或 B | 判定逻辑是否有单测；是否碰 `stepIndex` |
| `Scripts/Assistant/**` `server/**` | A | API 契约是否只增不删；`stepIndex` 校验 |
| `Art/**` `Prefabs/**` | A | `.meta` 是否齐全；面数/材质是否达标 |
| `deploy/**` `.gitattributes` `.gitignore` | A + B 中至少 1 人 | 安全头、回滚、换行规则 |
| 任一涉及 `http://` 绝对地址或 `stepIndex` 编号 | **C 必审** | 触发 TC-30 / TC-44 门禁 |

---

## 4 分支模型与生命周期

```
main                    ← 受保护：随时可出 Unity 原生构建包，只接受 PR 合并
 ├── a/client            ← A：程序（长期个人分支）
 ├── b/art               ← B：美术（长期个人分支）
 └── c/server            ← C：交互 / AI / 部署（长期个人分支）
（历史残留：wsr、asd —— W6 评审后删除）
```

| 规则 | 内容 | 准出标准 |
|---|---|---|
| B-01 | 任何人**不直接向 `main` 提交** | `git log main --oneline` 中每个非初始提交均为 merge commit |
| B-02 | 个人分支长期存在，小改动直接提交 | 不额外开短期分支，避免分支数量失控 |
| B-03 | 每个工作日收工前把 `main` 同步到个人分支 | 分支落后 `main` ≤ 1 天 |
| B-04 | 里程碑（M1~M6）合并一次到 `main` | 合并前 `main` 必须能构建出可访问站点 |
| B-05 | `main` 分支保护 | GitHub Settings 开启：禁止 force push、要求 PR、要求 CI 通过 |
| B-06 | 分支名不随意更改 | 与 PRD §7 角色代号一致，避免改名成本 |

**常用命令**

```bash
git switch main && git pull
git switch -c a/client          # 首次
git switch a/client             # 之后
git branch -vv                  # 查看跟踪关系
git push -u origin a/client     # 首次推送
```

---

## 5 协作流程模块（每个模块含准出标准）

> 统一模板：**输入 / 步骤 / 输出 / 准出标准 / 责任人 / 关联测试**。准出标准一律写成可核验条件。

### PROC-01 首次环境配置（每人每机一次）

| 项 | 内容 |
|---|---|
| 输入 | 已 clone 的仓库、Git ≥ 2.40、Git LFS 已安装 |
| 步骤 | ① 设身份 ② 关 autocrlf ③ 启用 LFS ④ 设别名 ⑤ 配置 UnityYAMLMerge ⑥ 校验 |
| 输出 | 本机可用的协作环境 |
| **准出标准** | AC1：`git config user.name/email` 为真实姓名或 GitHub 用户名，且邮箱与 GitHub 账号一致；AC2：`git config core.autocrlf` 返回 `false`（**必须逐机验证，仓库级配置不随 clone 分发**）；AC3：`git lfs env` 显示已初始化；AC4：`git config --list --show-origin \| grep -E "user\.\|autocrlf\|lfs"` 输出符合预期；AC5：`git status` 干净，无因换行符导致的整文件"已修改" |
| 责任 | 各人自理，C 汇总核验 |
| 关联 | PRD NFR-14 |

```bash
git config user.name  "你的名字"
git config user.email "你的邮箱@example.com"     # 必须与 GitHub 账号一致
git config core.autocrlf false                  # 关键：覆盖系统级 true
git lfs install
git config alias.st "status -sb"
git config alias.lg "log --oneline --graph --decorate -15"
```

> ⚠️ **身份统一**：本仓库历史中出现 `cjleiao5` 与 `cjleo5` 两个邮箱，`git shortlog -sn` 会把同一人统计成两人。该同学须把两个邮箱都加入 GitHub 账号 Emails，并在本仓库固定使用其中一个（R-03）。

### PROC-02 每日开工同步

| 项 | 内容 |
|---|---|
| 输入 | 本地个人分支、`origin/main` 最新 |
| 步骤 | ① `git switch <个人分支>` ② `git fetch origin` ③ `git rebase origin/<个人分支>`（**仅限自己的、未被他人使用的分支**） ④ `git merge origin/main` ⑤ 解决冲突 ⑥ 切回 Unity 等待资源重导入 |
| 输出 | 与 `main` 同步的工作分支 |
| **准出标准** | AC1：`git rev-list --count origin/main..HEAD` 有值且 `git rev-list --count HEAD..origin/main` 为 0（不落后 main）；AC2：Unity 重导入完成后场景无 `Missing Script`；AC3：若 `manifest.json` 变化，Unity 重启后 0 error；AC4：`git status` 无意外改动 |
| 责任 | 各人 |
| 关联 | PRD §7.4 |

> **rebase 使用边界（v2.0 修订）**：`git pull --rebase` / `git rebase` **只允许作用于自己的个人分支且该提交尚未推送给他人使用**；严禁对 `main`、`b/art`（他人分支）执行；一旦执行过 `git merge main`，不要再对已推送的提交做变基，否则会产生重复提交并迫使他人强制同步。日常最省心的做法是：**个人分支用 `merge` 同步 main，全程不 rebase**。

### PROC-03 变更提交

| 项 | 内容 |
|---|---|
| 输入 | 已完成且自测过的改动 |
| 步骤 | ① `git status` ② 逐个 `git add <具体路径>`（含 `.meta`） ③ `git diff --staged` 复核 ④ 语义化 `commit` |
| 输出 | 一个原子提交 |
| **准出标准** | AC1：未使用 `git add .`；AC2：每个新增 Unity 资源都带同名 `.meta`；AC3：`git show --stat HEAD` 中不含 `Library/` `Temp/` `Logs/` `.venv/` `dist/` `.env` `*.jsonl`；AC4：提交信息符合 §6.1 正则；AC5：提交后工程仍可打开（大改动须构建验证） |
| 责任 | 各人 |
| 关联 | 铁律 1、5、6 |

```bash
git add client/Assets/_Project/Scripts/Core/ValidationService.cs
git add client/Assets/_Project/Scripts/Core/ValidationService.cs.meta   # .meta 必带
git commit -m "feat(core): 实现 CPU 方向校验，三角偏差>15° 拒绝吸附"
```

### PROC-04 每日收工

| 项 | 内容 |
|---|---|
| 输入 | 当日全部提交 |
| 步骤 | ① `git status` ② `git push` ③ 群内一句话同步进度与阻塞 |
| 输出 | 远程有当日进度 |
| **准出标准** | AC1：工作区干净或仅有明确标注的未提交改动；AC2：`git status -sb` 显示与 origin 同步（无 ahead/behind）；AC3：至少一次**可构建**提交 |
| 责任 | 各人 |

### PROC-05 里程碑 PR 与评审

| 项 | 内容 |
|---|---|
| 输入 | 个人分支达到 M1~M6 准出条件 |
| 步骤 | ① 自检 §10.2 合并前检查表 ② 开 PR（个人分支 → `main`） ③ 按 §3.3 指派 Reviewer ④ 按 §6.2 checklist 评审 ⑤ ≥1 人 Approve ⑥ 合并 ⑦ 各人同步 main |
| 输出 | `main` 上的一次 merge commit + 评审记录 |
| **准出标准** | AC1：PR 描述含"做了什么 / 怎么验证 / 有无影响他人改动"三段；AC2：CI 全绿（§8）；AC3：至少 1 条 Approve 且由非作者提交；AC4：合并后 `main` 能构建出可访问站点；AC5：`docs/test/Traceability.md` 已随 PR 更新；AC6：PR 链接记录进 `docs/test/Report.md`（**答辩协作证据**） |
| 责任 | 发起人 + Reviewer |
| 关联 | PRD §8 里程碑 |

### PROC-06 API 契约变更（高风险流程）

| 项 | 内容 |
|---|---|
| 输入 | 需要新增/修改 API 字段或 `stepIndex` 编号 |
| 步骤 | ① C 发起变更说明 ② 同步修改 `server/app/models.py`、`knowledge/*.json`、`StepDefinition`、`docs/api/README.md` ③ 跑 TC-30 ④ C 必审 ⑤ 合并 |
| 输出 | 契约一致的前后端 |
| **准出标准** | AC1：契约**只增字段，不删改已有字段语义**；AC2：`stepIndex` 取值范围 1–8 三处数据源完全一致；AC3：TC-30 通过（`stepIndex=9` 返回 422）；AC4：A 确认客户端无需改动或已同步改动 |
| 责任 | C（A 会签） |
| 关联 | 铁律 7、PRD R-08 |

### PROC-07 依赖与平台配置变更

| 项 | 内容 |
|---|---|
| 输入 | **主线**：锁定 XRI / OpenXR / SteamVR 版本，确认 Standalone 平台 provider 勾选（目标平台已拍板为 Windows x64，不再切换）；★ 可选：改 WebGL 模板 |
| 步骤 | ① A 在群内说明 ② 修改 `manifest.json` ③ Unity 解析并生成 `packages-lock.json` ④ 提交两个文件 + 相关 `ProjectSettings` ⑤ 全组同步重启 Unity |
| 输出 | 全组一致的包版本 |
| **准出标准** | AC1：`manifest.json` 与 `packages-lock.json` 同时提交；AC2：**主线 XRI / OpenXR / SteamVR 版本明确锁定**；AC3：XR Plug-in Management 中 **Standalone 平台 OpenXR provider** 勾选已写入 `ProjectSettings`（loader 仅 OpenXR）；AC4：全组各自 clone 后 **Windows Standalone x64 构建** 0 error；AC5：★ 仅附加路线启用时才锁定 WebXR Export / WebXR Interactions 与 `WebGL Template` |
| 责任 | A（C 核验部署侧） |
| 关联 | PRD R-01、DEL-A-01/02 |

### PROC-08 构建产物管理

| 项 | 内容 |
|---|---|
| 输入 | 通过 §8 门禁的 `main` |
| 步骤 | ① `scripts/build_native.*` 单命令构建 Windows Standalone x64 产物 ② 产物校验（0 error / 0 `Missing Script` / `build-info.json` 完整） ③ 写入版本号与 commit hash ④ 产物**不提交仓库**，归档到 `builds/<版本>/<平台>/` 或按教师要求上传 Release 附件 |
| 输出 | `builds/<版本>/<平台>/` + `deploy/releases.json` 一条记录（★ 网页路线另产出 `dist/webgl/`） |
| **准出标准** | AC1：`git status` 中不出现 `builds/` `dist/`（已 ignore）；AC2：构建 0 error、0 `Missing Script`；AC3：`build-info.json` / `releases.json` 含版本、时间、commit hash、操作人；AC4：构建包可在未装 Unity 的机器上启动；AC5：★ 仅附加路线追加"≤80MB、含 WebXR 模板、压缩格式匹配" |
| 责任 | C |
| 关联 | PRD §10.0、FR-V-01、DEL-C-09（★ 网页路线：FR-W-01/05） |

### ★ PROC-09 网页发布与回滚（可选附加路线，未启用则不执行）

> **开关**：仅当 W2 末 Go/No-Go 评估通过时执行。未启用时本流程整体跳过，不纳入里程碑准出、PR 检查表与答辩证据要求；放弃原因登记在 PRD `EXT-01` 与实验报告。

| 项 | 内容 |
|---|---|
| 输入 | PROC-08 产物、nginx 配置、有效 HTTPS 证书 |
| 步骤 | ① 上传至 `/var/www/vr-build/releases/<版本>/` ② `curl -I` 校验 6 个安全头 ③ 校验 `/api/v1/health` ④ 原子切换 `current` 软链 ⑤ 冒烟（桌面 + 头显浏览器） ⑥ 失败则回滚软链；**失败超过一次即启动 Go/No-Go 复评，可整体放弃** |
| 输出 | 校内可访问的 HTTPS 链接 + 发布记录 |
| **准出标准** | AC1~AC8 同 v2.0（`curl -I` 六头正确、`crossOriginIsolated === true`、头显浏览器 `isSessionSupported` 为 true、`/api/v1/health` 200、0 处 `http://`、8000/11434 不对外、切换停服 <10s、回滚 ≤2min）。**该准出只针对加分项，不影响主线里程碑** |
| 责任 | C |
| 关联 | PRD §3.7、§10.1~10.7、§12.1 加分项 A1~A6 |

### PROC-10 缺陷登记与关闭

| 项 | 内容 |
|---|---|
| 输入 | 测试或试玩中发现的缺陷 |
| 步骤 | ① 登记 `docs/test/Issues.md`（编号/复现/环境/等级/关联 FR-TC/责任人） ② 修复并在 commit 中引用缺陷号 ③ 回归对应用例 ④ 关闭 |
| 输出 | 可追溯的缺陷闭环 |
| **准出标准** | AC1：S1/S2 全关闭方可准出里程碑；AC2：每条缺陷有修复 commit hash 与回归结果；AC3：`docs/test/Report.md` 汇总统计 |
| 责任 | 全组（C 汇总） |
| 关联 | PRD §9.4 |

---

## 6 提交与评审规范

### 6.1 提交信息规范

格式：`类型(范围): 说明`，正则：`^(feat|fix|refactor|art|docs|test|chore|perf|build)\([a-z0-9\-]+\): .{6,}$`

| 类型 | 用途 | 示例 |
|---|---|---|
| `feat` | 新功能 | `feat(core): 实现 8 步装机状态机` |
| `fix` | 修 bug | `fix(socket): 修复内存条插到底后仍判定未安装` |
| `refactor` | 重构不改行为 | `refactor(net): 抽取 IXRInputSource 抽象` |
| `art` | 美术资源 | `art(parts): 8 个零件预制体统一 pivot 到插入点` |
| `docs` | 文档 | `docs(prd): 升级需求规格至 v2.0` |
| `test` | 测试 | `test(core): 补充 CPU 角度边界用例` |
| `chore` | 配置依赖 | `chore(xr): 锁定 XRI 与 OpenXR provider 版本` |
| `perf` | 性能 | `perf(art): 机箱减面至 14k` |
| `build` | 构建与发布 | `build(native): 产出 Windows Standalone 构建包 v20261203-1` |

**范围枚举**：`core` `ui` `net` `xr` `assistant` `server` `art` `audio` `deploy` `docs` `test` `ci`。

禁止：`update`、`修改一下`、`111`、无范围、中文冒号、超过 72 字的标题。

### 6.2 评审 Checklist（Reviewer 逐项打勾）

- [ ] 改动是否落在作者的**路径白名单**内（§3.1）
- [ ] 是否使用 `git add .`（应否）
- [ ] 新增 Unity 资源是否带 `.meta`
- [ ] 是否混入了 `Library/` `Temp/` `dist/` `.env` `*.jsonl`
- [ ] 提交信息是否符合 §6.1
- [ ] 是否触碰 `stepIndex` 编号 → 触发 PROC-06
- [ ] 是否引入 `http://` 绝对地址 → 触发 TC-44
- [ ] 是否修改 `.gitattributes` / `.gitignore` / ★ `nginx.conf`（仅附加路线） → 需额外一人确认
- [ ] 是否有对应测试用例与追溯矩阵更新
- [ ] CI 是否全绿（§8）
- [ ] 是否影响他人模块；若影响，PR 描述中是否已说明

### 6.3 PR 描述模板

```markdown
## 做了什么
- （逐条列出，关联 FR / DEL 编号）

## 怎么验证的
- 本地：xxx（命令 / 用例编号）
- CI：xxx（检查项全绿）
- 关联测试：TC-xx / TC-xx

## 有没有影响别人的改动
- [ ] 未触碰他人目录
- [ ] 触碰了：____，已同步给 ____
- [ ] 涉及 stepIndex 契约 / http:// 地址 / 安全头 → 已跑 PROC-06 / TC-30 / TC-44

## 附件
- 截图 / 日志 / 构建产物统计
```

---

## 7 配置管理技术方案

### 7.1 必须提交 / 绝对不提交

| 必须提交 | 说明 |
|---|---|
| `client/Assets/**`（含全部 `.meta`） | 资源与脚本 |
| `client/ProjectSettings/**` | 渲染管线、**主线 XR provider / 运行模式配置**（★ WebGL 模板为可选） |
| `client/Packages/manifest.json` + `packages-lock.json` | **版本锁定，必须成对提交** |
| `server/**`（排除虚拟环境与日志） | 后端 |
| `deploy/**` `scripts/**` `docs/**` | 部署配置、构建脚本、文档与测试记录 |
| `.gitattributes` `.gitignore` | 全组统一规则 |

| 绝对不提交 | 原因 |
|---|---|
| `Library/` `Temp/` `Logs/` `obj/` `UserSettings/` | Unity 生成物 |
| `dist/` `Build/` `Builds/` `builds/` | 构建产物不进仓库（主：原生构建包；★ 可选：WebGL 产物） |
| `.venv/` `__pycache__/` `.pytest_cache/` | Python 生成物 |
| `.env` `*.jsonl` `*.log` | 密钥与运行时日志 |
| `*.csproj` `*.sln` `*.user` | 本地 IDE 生成物 |
| `sysinfo.txt` | Unity 崩溃日志 |

### 7.2 换行符方案（v2.0 明确"本地配置不分发"）

- `.gitattributes` 统一规则：`* text=auto`；`cs/js/json/meta/unity/prefab/py/md/sh` = LF；`bat` = CRLF。
- 系统级 PortableGit 默认为 `autocrlf=true`，会与 `eol=lf` 冲突，造成"整文件显示已修改却看不出改了什么"。
- **关键**：`git config core.autocrlf false` 写入 `.git/config`，**不随仓库分发**。每位组员 clone 后必须执行 PROC-01，C 在 M1 门禁时逐机核验。
- 历史遗留全量 `.meta` 变更处理：`git add --renormalize .` → 复核 → 单个 `chore` 提交，勿与功能提交混合。

### 7.3 `.gitattributes` 建议完整内容

```gitattributes
# ===== 换行符：统一 LF 存储 =====
* text=auto
*.cs     text eol=lf
*.js     text eol=lf
*.jslib  text eol=lf
*.json   text eol=lf
*.meta   text eol=lf
*.unity  text eol=lf
*.prefab text eol=lf
*.py     text eol=lf
*.md     text eol=lf
*.sh     text eol=lf
*.html   text eol=lf
*.css    text eol=lf
*.bat    text eol=crlf

# ===== Unity 智能合并（需配合本机 git config）=====
*.unity  merge=unityyamlmerge
*.prefab merge=unityyamlmerge
*.asset  merge=unityyamlmerge

# ===== Git LFS：美术源资产（构建产物不在此列）=====
*.glb   filter=lfs diff=lfs merge=lfs -text
*.gltf  filter=lfs diff=lfs merge=lfs -text
*.fbx   filter=lfs diff=lfs merge=lfs -text
*.blend filter=lfs diff=lfs merge=lfs -text
*.psd   filter=lfs diff=lfs merge=lfs -text
*.tga   filter=lfs diff=lfs merge=lfs -text
*.exr   filter=lfs diff=lfs merge=lfs -text
*.wav   filter=lfs diff=lfs merge=lfs -text
*.mp3   filter=lfs diff=lfs merge=lfs -text
*.ogg   filter=lfs diff=lfs merge=lfs -text
*.mp4   filter=lfs diff=lfs merge=lfs -text
```

> ⚠️ `*.asset` **不要放进 LFS**：ScriptableObject 与 XR 设置在 Force Text 下是 YAML，需要 diff/merge。放进 LFS 会失去合并能力。
> ⚠️ 现有 `resource/*.glb` 已在普通 git 中（10 个、约 17MB、单文件最大约 3.2MB）。**建议只管以后**（配规则即可），不做 `git lfs migrate` 回写历史——那会重写所有 commit hash，三人须重新 clone，风险远大于收益。

UnityYAMLMerge 本机配置（路径以实际安装位置为准）：

```bash
git config --global merge.unityyamlmerge.name "Unity SmartMerge"
git config --global merge.unityyamlmerge.driver "\"E:/unity working/2022.3.62f3c1/Editor/Data/Tools/UnityYAMLMerge.exe\" merge -p \"%O\" \"%A\" \"%B\" \"%A\""
git config --global merge.unityyamlmerge.recursive binary
```

### 7.4 `.gitignore` 建议补充

```gitignore
# ===== 项目专属（v2.0）=====
.workbuddy/                 # AI 助手工作区缓存，不共享
dist/                       # 构建产物（原生构建包 / ★ 可选 WebGL 产物），不进仓库
Build/
Builds/
*.jsonl                     # 运行时逐请求日志
server/logs/
server/.env
sysinfo.txt
*.unitypackage
```

### 7.5 密钥与凭据管理

| 项 | 规则 |
|---|---|
| GitHub | 走 SSH key，不在仓库存 token |
| 服务器 | 部署凭据存本机 SSH 配置，不写进 `deploy/` |
| HTTPS 证书 | ★ 仅网页路线；私钥不进仓库；`deploy/` 只放配置模板与说明 |
| `.env` | 被 ignore；仅提交 `.env.example` |
| Ollama | 无 API Key；不设 `OLLAMA_HOST=0.0.0.0` |

---

## 8 持续集成与质量门禁（技术方案）

### 8.1 流水线阶段

| 阶段 | 触发 | 检查项 | 失败处理 |
|---|---|---|---|
| S1 静态检查 | 每次 push / PR | 提交信息正则；`git diff --check`；`.meta` 配对；**★ 网页路线启用时**：生产前端 `http://` 绝对地址扫描（TC-44） | 阻断合并 |
| S2 后端测试 | 每次 push / PR | `pytest -q`（≥19 用例）；`stepIndex` 三处数据源一致性（TC-30） | 阻断合并 |
| S3 契约检查 | PR | Pydantic schema 与 `docs/api/README.md` 一致性；OpenAPI 可生成 | 阻断合并 |
| S4 配置校验 | PR 涉及 `deploy/` **且网页路线已启用** | nginx 配置语法；6 个安全头存在性；`releases.json` 格式 | 阻断合并（未启用时跳过） |
| S5 构建检查 | 里程碑 PR | **主线：Unity Windows Standalone x64 构建**（若 CI 具备 Unity 许可）；否则由 C 本地构建并在 PR 附产物统计与截图；★ 网页路线另做 WebGL 构建 | 人工确认 |
| S6 部署后校验 | ★ 网页发布（可选） | `curl -I` 头校验、`/api/v1/health`、`crossOriginIsolated` | 自动回滚（未启用则无此阶段） |

> 学生项目可不搭建完整 Unity CI：S5 允许"本地构建 + PR 附证据"。**主线必须自动化的是 S1~S3**；S4、S6 及网页相关检查仅在附加路线启用时生效。

### 8.2 质量门禁（G-2 为主线；G-1 / G-3 仅网页附加路线）

| 门禁 | 检查 | 挡住什么 |
|---|---|---|
| ★ G-1 明文地址扫描（可选） | 网页路线生产前端构建中 0 处 `http://` | HTTPS 页面 Mixed Content，AI 问答全挂（PRD R-02）；未启用时跳过 |
| G-2 `stepIndex` 一致性 | `steps.json` / `errors.json` / `faq.json` / `StepDefinition` 编号一致，后端 1–8 强校验 | 问答答非所问（PRD R-08） |
| ★ G-3 安全头校验（可选） | COOP/COEP/CORP/CSP/Permissions-Policy/Content-Encoding 值与类型 | 跨源隔离失败、WebXR 会话不可用（PRD R-03）；未启用时跳过 |

### 8.3 GitHub Actions 参考（`ci/static-checks.yml`）

```yaml
name: static-checks
on: [push, pull_request]
jobs:
  checks:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
        with: { lfs: true }
      - uses: actions/setup-python@v5
        with: { python-version: '3.11' }
      - name: 后端依赖
        run: pip install -r server/requirements.txt pytest
      - name: G-2 stepIndex 契约一致性
        run: python server/tools/check_contract.py
      - name: G-1 明文地址扫描
        run: python server/tools/check_no_http.py client/Assets
      - name: 后端测试
        run: cd server && pytest -q
      - name: .meta 配对检查
        run: python server/tools/check_meta.py client/Assets
      - name: nginx 配置与头校验（G-3）
        run: python server/tools/check_headers.py deploy/nginx.conf
```

> `check_contract.py` / `check_no_http.py` / `check_meta.py` / `check_headers.py` 由 C 在 W2 前补齐，纳入 `server/tools/`。若 W2 前未完成，须在 PR 中人工执行等效命令并贴输出。

---

## 9 构建产物与发布管理（主线原生构建；★ 可选网页发布）

### 9.1 版本策略

| 项 | 规则 |
|---|---|
| 版本号 | `vYYYYMMDD-N`（同日第 N 次发布），例 `v20261203-1` |
| 关联 | 每条发布记录绑定 `main` 的 commit hash |
| 目录 | `/var/www/vr-build/releases/<版本>/`，软链 `current` 指向生效版本 |
| 保留 | 至少保留最近 3 个版本，供 2 分钟内回滚 |
| 归档 | 可选上传 GitHub Releases 作为交付留档，**仓库中永不出现 `dist/`** |

### 9.2 产物与源码的边界

| 类别 | 存放 | 是否进仓库 |
|---|---|---|
| 源码、资源、配置、文档 | 仓库 | ✅ |
| 美术源资产（psd/fbx/wav 大文件） | 仓库 + LFS | ✅（LFS 指针） |
| WebGL 构建产物 `dist/webgl/` | ★ 仅网页路线：服务器 releases 目录 | ❌ |
| 原生构建包 `builds/<版本>/<平台>/` | 本地归档 / Release 附件（按教师要求） | ❌ |
| HTTPS 私钥 | ★ 仅网页路线，服务器 `/etc/ssl/private/` | ❌ |
| 运行时日志 `*.jsonl` | 服务器本地 | ❌ |
| 评测报告、测试报告 | `docs/test/` | ✅ |

### 9.3 `deploy/releases.json` 结构

```json
[
  {
    "version": "v20261203-1",
    "timestamp": "2026-12-03T20:30:00+08:00",
    "commit": "11d1666c848a6de6f555794bddc3e19b469a3a20",
    "operator": "C",
    "buildSizeMB": 62.4,
    "checks": { "headers": "pass", "health": "pass", "crossOriginIsolated": true },
    "status": "active",
    "rollbackTo": "v20261202-1"
  }
]
```

### 9.4 发布流水线（对应 PROC-09、PRD §10.6）

```
main 通过门禁
  → scripts/build_webgl.*（单命令）
  → 产物校验：0 error / 含 `build-info.json` / commit hash 可追溯（★ 网页路线另校验 ≤80MB、WebXR 模板、压缩格式与 nginx 一致）
  → 生成版本号 + commit hash，追加 releases.json
  → 上传 /var/www/vr-build/releases/<版本>/
  → curl -I 校验 6 个安全头（G-3）
  → GET /api/v1/health
  → 原子切换 current 软链（停服 <10s）
  → 冒烟：E1/E2 完成 UC-02；E3/E4 完成 UC-01
  → 失败：软链指回上一版本（≤2min），登记缺陷
```

### 9.5 ★ nginx 配置要点（仅网页附加路线；完整配置见 PRD §10.5）

`deploy/nginx.conf` 是**安全头的单一真源**，任何修改必须走 PROC-05 评审 + G-3 校验。要点：

- 80 → 301 → 443；仅 443 对外；8000/11434 仅回环。
- COOP `same-origin` + COEP `require-corp` + CORP `same-origin` + Permissions-Policy（`xr-spatial-tracking=(self)`、`microphone=(self)`）+ CSP（含 `wasm-unsafe-eval`）。
- `.br` 资源正确返回 `Content-Encoding: br`；`.wasm` 返回 `application/wasm`。
- `location /api/` 反代到 `127.0.0.1:8000`，前端只用相对路径。
- `index.html` `no-cache`，`Build/*` 长期缓存。
- **COEP 约束**：全部资源自托管；新增第三方 CDN 资源须评估 CORP/CORS，见 PRD §13.2。

---

## 10 测试计划（协作与发布视角）

### 10.1 测试责任分工

| 层次 | 内容 | 执行者 | 证据 |
|---|---|---|---|
| T1 提交级 | `git diff --check`、`.meta` 配对、提交信息 | 各人 / CI | CI 输出 |
| T2 合并级 | §10.2 检查表、评审 checklist | Reviewer | PR Approve 记录 |
| T3 里程碑级 | PRD §9 用例子集、`main` 可构建 | 全组 | `docs/test/Report.md` |
| T4 发布级 | **主线**：构建包可启动 + 版本可追溯 + 离线闭环；★ 网页路线：安全头、health、跨源隔离、冒烟、回滚 | C | `releases.json` + 构建日志 / curl 输出 |
| T5 验收级 | PRD §12 十八条逐条勾选 | 全组 + 教师 | 验收表 |

### 10.2 合并前检查表（PR 必附）

- [ ] 工作区干净，`git status -sb` 与远程同步
- [ ] CI S1~S4 全绿
- [ ] G-1 / G-2 / G-3 三道门禁通过
- [ ] `.meta` 齐全，无生成物混入
- [ ] 场景/prefab 无冲突标记，Unity 打开无 `Missing Script`
- [ ] `stepIndex` 未变更，或已走 PROC-06
- [ ] 生产前端无 `http://` 绝对地址
- [ ] 追溯矩阵与测试用例已同步更新
- [ ] PR 描述三段完整，Reviewer 已指派

### 10.3 里程碑准出表

| 里程碑 | 准出条件 | 关联 PRD |
|---|---|---|
| M1 | 原生 XR 样例跑通；Windows Standalone x64 构建 0 error；Mock Server 可用；PROC-01 三人逐机核验 | PRD §8 W1 |
| M2 | 抓取→判定→AI 解释端到端打通；`stepIndex` 契约核对；CI 三门禁上线 | PRD §8 W2 |
| M3 | 完整 8 步装机 + AI 助教可用；核心单测全绿 | PRD §8 W3 |
| M4 | **主线功能冻结**；Windows Standalone x64 构建包可现场运行；`releases.json` 首条记录（★ 网页链接为加分项，未启用不阻塞 M4） | PRD §8 W4 |
| M5 | 帧率/延迟达标；断网演练 TC-40 通过；兼容矩阵执行完毕；S1/S2 缺陷清零 | PRD §8 W5 |
| M6 | 全部主线用例执行、§12 主线 18 项通过、视频/PPT/报告齐备、构建包复现与证据归档完成 | PRD §12 |

### 10.4 缺陷记录模板（`docs/test/Issues.md`）

| 编号 | 发现日期 | 环境 | 复现步骤 | 等级(S1~S4) | 关联 FR/TC | 责任人 | 修复 commit | 回归结果 | 状态 |
|---|---|---|---|---|---|---|---|---|---|
| ISS-001 | | | | | | | | | 待修 |

---

## 11 冲突处理与故障恢复

### 11.1 先判断冲突类型

```bash
git status
```

| 症状 | 类型 | 处理 |
|---|---|---|
| `both modified: *.cs/json/md` | 文本冲突 | §11.2 手工解 |
| `both modified: *.unity/*.prefab` | **危险** | §11.3，禁止手改 |
| `both modified: ProjectSettings.asset` | 序列化索引 | §11.4 |
| `both modified: *.glb/png/wav` | 二进制 | §11.5 选一边 |
| `both modified: deploy/nginx.conf` | 生产配置 | 停下来沟通，由 C 定稿 |

### 11.2 文本冲突

打开冲突文件，保留最终内容，**删除 `<<<<<<<` / `=======` / `>>>>>>>` 三行标记**，然后：

```bash
git add <冲突文件>
git commit              # merge 场景
# 或 git rebase --continue（仅当处于自己个人分支的 rebase 中）
```

### 11.3 场景 / Prefab 冲突（最重要）

`.unity` / `.prefab` 是 YAML，Unity 用 **fileID** 交叉引用。两人同时改会各自分配新 fileID，合并后引用指错，症状是"脚本丢了 / 材质变粉 / 物体消失"。

**方案一（推荐）**：放弃自己那份，重新在 Unity 里改

```bash
git checkout --ours client/Assets/Scenes/Workbench.unity
git add client/Assets/Scenes/Workbench.unity
```

**方案二**：配置 UnityYAMLMerge（§7.3）让 Unity 三方合并；合完**必须打开场景肉眼检查**。

**方案三**：真需要两人改同一 prefab → 停下来沟通，一人先提交，另一人丢弃改动重做。**不要试图合并。**

### 11.4 ProjectSettings 冲突

```bash
git checkout --ours client/ProjectSettings/ProjectSettings.asset
```

然后在 Unity 里**重新设置对方改的那一项**（先问清改了什么）。不要用文本编辑器合——全是序列化索引。

### 11.5 二进制冲突

```bash
git checkout --ours   resource/cpu.glb     # 用你的
git checkout --theirs resource/cpu.glb     # 或用他的
git add resource/cpu.glb
```

规矩：同一个模型/贴图同一时间只能一个人改，改前群内告知。

### 11.6 放弃合并

```bash
git merge --abort
git rebase --abort      # 仅限自己个人分支
git restore .           # 丢弃所有未提交改动（慎用，不可恢复）
```

### 11.7 故障恢复速查

| 故障 | 命令 / 处理 |
|---|---|
| push 被拒 `non-fast-forward` | `git fetch origin` → `git merge origin/<分支>` → `git push`；**不用 `-f`** |
| 提交到错分支 | `git branch <正确分支>` → `git reset --hard origin/main` → `git switch <正确分支>` |
| 撤销最近提交（留改动） | `git reset --soft HEAD~1`（**仅限未 push**） |
| 撤销单文件 | `git restore <path>` |
| 误删文件 | `git restore <path>` 或 `git restore --source=HEAD~1 <path>` |
| 误提交生成物 | `git rm -r --cached client/Library` → 确认 ignore → 提交；**若已 push 且历史含大文件，需 `git filter-repo`，必须全组约定时间重新 clone** |
| detached HEAD | `git switch -c rescue` |
| 所有 `.meta` 突然"已修改" | 换行符问题 → PROC-01 设 `autocrlf=false` → `git add --renormalize .` |
| 部署后站点白屏 / AI 全挂 | 依次查：① `curl -I` 安全头 ② `Content-Encoding` 与压缩格式 ③ 前端 `http://` 扫描 ④ `/api/v1/health` ⑤ 失败则**软链回滚**并登记 ISS |
| 误把 `dist/` 推上仓库 | `git rm -r --cached dist` → 补 ignore → 提交；检查历史体积 |

> ⚠️ 在 Unity 里删资源要用 Unity 的右键 Delete，不要在资源管理器里删，否则留下孤儿 `.meta` 导致引用断裂。

---

## 12 协作风险登记

| ID | 风险 | 概率 | 影响 | 缓解 | 应急 | 责任 |
|---|---|---|---|---|---|---|
| R-01 | 场景/prefab 并行修改导致 fileID 错乱 | 中 | 高 | 单一所有者 + UnityYAMLMerge + 目录即边界 | `checkout --ours` 后在 Unity 内重做 | 全组 |
| R-02 | 换行符配置未逐机生效，整文件假改动 | 中 | 中 | PROC-01 逐机核验 + `.gitattributes` | `git add --renormalize .` 单独提交 | C |
| R-03 | 同一人两个邮箱导致贡献统计分裂 | 中 | 低 | 固定一个邮箱 + GitHub 加第二个邮箱 | `git shortlog -sn` 核对后写 `.mailmap` | 当事人 |
| R-04 | `git add .` 混入 `dist/` 或 `.venv` | 中 | 中 | 铁律 1 + CI S1 + `.gitignore` | `git rm --cached` + 提交 | 全组 |
| R-05 | **★ 部署配置被误改导致 WebXR 会话不可用（仅附加路线）** | 中 | 中 | nginx 单一所有者 + G-3 + PR 必审 | 回滚 nginx 配置；仍失败则放弃网页路线 | C |
| R-06 | **★ 前端引入 `http://` 绝对地址，HTTPS 下 AI 全挂（仅附加路线）** | 中 | 中 | 铁律 6 + G-1 静态扫描 | 改回同源相对路径；或放弃网页路线 | C |
| R-07 | `stepIndex` 契约变更未同步，问答答非所问 | 中 | 中 | PROC-06 + G-2 + TC-30 | 以 `StepDefinition` 为准统一重编号 | A / C |
| R-08 | **主线 XRI / OpenXR 版本未锁定（★ 网页路线另含 WebXR Export）**，组员构建结果不一致 | 中 | 中 | `packages-lock.json` 必提交 + PROC-07 | 全组统一到锁定版本 | A |
| R-09 | PR 无评审记录，答辩缺协作证据 | 低 | 中 | PROC-05 准出标准 + `docs/test/Report.md` | 补做一次评审并留档 | C |
| R-10 | 服务器凭据/私钥误入仓库 | 低 | **高** | §7.5 + CI 密钥扫描 | 立即轮换凭据；历史清理需全组重新 clone | C |
| R-11 | 期末周并行提交冲突激增 | 中 | 中 | W4 功能冻结、每日同步、小步提交 | 按 §11 逐类处理 | 全组 |
| R-12 | **网页附加路线半途投入过多，挤占主线 PR 与里程碑** | 中 | **高** | W2 末 Go/No-Go + 附加路线独立目录/分支 + 网页项不进准出 | 立即整体放弃网页路线，登记 PRD `EXT-01`，在实验报告说明技术原因 | 全组 / C |

---

## 13 扩展预留（后续追加的位置）

> 本章为**占位与约束**，不实现。后续新增成员、分支、流水线或工具时按 §13.3 登记。

### 13.1 编号预留

| 编号段 | 用途 | 状态 |
|---|---|---|
| `PROC-11 ~ PROC-19` | 新增协作流程（如热修复、外部贡献、多环境发布） | **预留** |
| `DEL-G-[A/B/C]-05 ~ 19` | 新增 Git 侧产出物 | **预留** |
| `R-12 ~ R-19` | 新增协作风险 | **预留** |
| `G-4 ~ G-9` | 新增 CI 门禁 | **预留** |
| `EXT-G-01 ~ EXT-G-15` | 扩展需求登记位 | **预留** |

### 13.2 已识别的扩展点

| 扩展点 | 当前设计如何支持 | 新增时允许改动 |
|---|---|---|
| 新增第 4 名组员 | 分支名 `<代号>/<职能>`、路径白名单表驱动 | 加一行角色、一条分支、一段白名单；不改流程编号 |
| 新增功能分支 | 长期个人分支 + 里程碑合并 | 加分支并登记，合并后删除 |
| ★ 新增部署环境（测试/预发） | ★ 仅附加路线：nginx server block 模块化、releases 目录版本化 | 加 server block 与发布目标，不改前端 |
| 新增 CI 门禁 | 流水线 S1~S6 分段 | 插入阶段并占用 G-x 编号 |
| 新增大型资产类型 | `.gitattributes` LFS 规则集中 | 加一条 LFS 规则并 PR 评审 |
| ★ 新增外部 CDN 资源 | ★ 仅附加路线；当前全部自托管 | **须评估 COEP**：需 CORP/CORS 或改 `credentialless` |
| 新增 API 端点 | 契约"只加字段不删改" | 加端点 + 更新 `docs/api` + 加测试用例 |

### 13.3 变更登记流程

1. 提出人填 §13.4 一行，占用 `EXT-G-xx`；
2. C 评估对 P0 范围、门禁、安全头、`stepIndex` 契约的影响；
3. 全组确认优先级（默认不影响当前里程碑）；
4. 同步更新 §3 职责、§5 流程、§8 门禁、§12 风险四处；
5. 变更记录表追加一行并注明 commit hash。

### 13.4 扩展登记位（**空白，供后续填写**）

| EXT-G | 提出日期 | 提出人 | 需求描述 | 影响模块 | 优先级 | 门禁影响 | 关联流程/风险 | 状态 |
|---|---|---|---|---|---|---|---|---|
| EXT-G-01 | | | | | | | | 待评估 |
| EXT-G-02 | | | | | | | | 待评估 |
| EXT-G-03 | | | | | | | | 待评估 |

---

## 14 答辩用协作证据清单

| # | 证据 | 获取方式 | 对应考察点 |
|---|---|---|---|
| 1 | 三人分支与提交历史图 | `git log --oneline --graph --all -30` | 分工是否真实、是否并行 |
| 2 | 每个里程碑的 PR 与 Approve 记录 | GitHub PR 页截图 | 代码评审机制 |
| 3 | CI 检查输出 | Actions 运行记录 | 质量门禁 |
| 4 | G-2 主线门禁执行记录（★ G-1/G-3 仅在网页路线启用时提供） | CI 日志 + PR 附件 | 质量门禁与范围管理能力 |
| 5 | `releases.json` 构建包版本与 commit 记录（★ 网页发布/回滚记录为加分项） | 仓库文件 | 发布管理与可追溯性 |
| 6 | ★ `curl -I` 安全头输出（仅网页路线启用时） | 现场演示 | 安全头配置正确性 |
| 7 | 缺陷清单与关闭记录 | `docs/test/Issues.md` | 测试与问题闭环 |
| 8 | 需求追溯矩阵 | `docs/test/Traceability.md` | 需求到测试的覆盖 |
| 9 | 冲突处理记录 | PR 评论 / 群内记录 | 协作规范执行力 |
| 10 | `.mailmap`（如需身份合并） | 仓库文件 | 贡献统计严谨性 |

---

## 附录 A 命令速查

| 我想… | 命令 |
|---|---|
| 看状态 | `git status -sb` |
| 看改动 | `git diff` / `git diff --staged` |
| 看历史图 | `git log --oneline --graph --all -20` |
| 看某文件历史 | `git log -p -- <path>` |
| 看某行谁写的 | `git blame <path>` |
| 加单个文件 | `git add <path>` |
| 提交 | `git commit -m "feat(core): xxx"` |
| 同步 main | `git fetch origin && git merge origin/main` |
| 推送 | `git push` / 首次 `git push -u origin <分支>` |
| 看远程分支 | `git branch -r` |
| 查分叉 | `git rev-list --count origin/main..HEAD` / `HEAD..origin/main` |
| 撤销单文件 | `git restore <path>` |
| 撤销最近提交（留改动） | `git reset --soft HEAD~1` |
| 暂存改动 | `git stash` → `git stash pop` |
| 贡献统计 | `git shortlog -sn` |
| 换行符归一 | `git add --renormalize .` |
| LFS 规则 | `git lfs track` / `git lfs ls-files` |

## 附录 B 首次配置完整脚本（每人执行一次）

```bash
cd D:/github-work/universe_work
git config user.name  "你的名字"
git config user.email "你的邮箱@example.com"
git config core.autocrlf false
git lfs install
git config alias.st "status -sb"
git config alias.lg "log --oneline --graph --decorate -15"
# UnityYAMLMerge 见 §7.3
git config --list --show-origin | grep -E "user\.|autocrlf|lfs"
git status -sb
```

## 附录 C 术语表

| 术语 | 说明 |
|---|---|
| 主线 / 附加路线（OW） | 主线 = Unity 原生 VR 工程与构建包（必交付）；OW = WebGL/WebXR 网页发布（P2，可整体放弃） |
| Go/No-Go 评估 | W2 末三人共同决定是否启用附加路线的单次决策，结果写进 PR 或站会记录与 PRD `EXT-01` |
| 配置管理 | 对源码、资产、依赖版本、部署配置的标识与变更控制 |
| 单一所有者 | 每个易冲突文件只由一人修改的规则 |
| 质量门禁 | CI 中阻断合并的强制检查 |
| ★ 跨源隔离 | ★ 仅附加路线：COOP + COEP 达成的浏览器安全状态，WASM 线程前提 |
| ★ 同源反代 | ★ 仅附加路线：nginx 将 `/api` 转发到本机后端，前端只用相对路径 |
| 原子软链切换 | 先传新目录再切 `current`，实现近乎零停服发布 |
| 追溯矩阵 | 需求 → 模块 → 责任人 → 测试用例 → 里程碑的映射表 |
| `.mailmap` | 把同一人的多个邮箱归并统计的 Git 配置文件 |

## 附录 D 参考资料

| # | 资料 | 访问日期 |
|---|---|---|
| 1 | Git Documentation, *git-rebase / git-merge / gitattributes / gitmailmap* | 2026-12-03 |
| 2 | Git LFS Documentation, *track / migrate / env* | 2026-12-03 |
| 3 | Unity Manual, *Smart Merge / Force Text Serialization / Visible Meta Files* | 2026-12-03 |
| 4 | Conventional Commits v1.0.0 | 2026-12-03 |
| 5 | nginx Documentation, *ngx_http_headers_module / ngx_http_proxy_module* | 2026-12-03 |
| 6 | MDN, *Cross-Origin-Embedder-Policy / Cross-Origin-Opener-Policy / Content-Security-Policy* | 2026-12-03 |
| 7 | GitHub Docs, *Branch protection / Pull request reviews / GitHub Actions* | 2026-12-03 |
| 8 | 组内《需求规格与系统设计说明书 v2.1》 | 2026-12-03 |

## 附录 E 立即执行清单（W1 第 1 天）

- [ ] 三人各自执行 PROC-01，C 逐机核验 `core.autocrlf=false`
- [ ] 统一提交者身份，必要时补 `.mailmap`（R-03）
- [ ] C 补齐 `.gitattributes` 的 LFS 与 UnityYAMLMerge 规则（§7.3），单独 `chore` 提交
- [ ] C 补齐 `.gitignore` 的 `dist/` 等项目专属条目（§7.4）
- [ ] A 在 `a/client` 完成**主线 XR provider 与 XRI 版本锁定**，按 PROC-07 提交（★ URP 迁移 / WebXR Export 待 W2 末决策，未通过则不执行）
- [ ] C 补齐 `server/tools/check_*.py` 主线门禁脚本（G-2、TC-30；★ G-1/G-3 仅在附加路线启用时补）
- [ ] GitHub 设置 `main` 分支保护（B-05）
- [ ] 统一 `stepIndex` 采用 v2.0 物理顺序（PRD 附录 F 第 4 项，**仍待拍板**）
- [x] ~~拍板附录 F 第 7 项主交付目标设备~~ → **已拍板（2026-12-03）：PC VR / Windows Standalone x64 + OpenXR（SteamVR）**；不构建一体机 APK，PROC-07/08 与 PRD §10.0 已同步
