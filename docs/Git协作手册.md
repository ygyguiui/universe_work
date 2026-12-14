# Git 协作手册 · universe_work

> 面向本项目的三人协作规范。所有命令都在**仓库根目录** `D:\universe\universe_work` 执行。
> 最后更新：2026-12-01（v1.1：新增 §2.1 包路径修复、按实测结构更新目录与资源现状）

---

## 0. 六条铁律（记不住别的就记这六条）

1. **不用 `git add .`**，只加具体文件或目录。`git add .` 会把 `Library/`、大文件、临时文件一起带进去。
2. **不对 `main` 执行 `git push -f`**。会直接抹掉组员的提交，且无法恢复。
3. **不手工编辑 `.unity` / `.prefab` 的冲突标记**。Unity 的 YAML 有 fileID 交叉引用，手改必炸场景。
4. **提交前先 `git pull`**。每天开工第一件事。
5. **`.meta` 必须和资源一起提交**。漏了 `.meta`，别人的工程里所有引用都会断。
6. **`manifest.json` / `packages-lock.json` 只有 A 能提交**。里面的 `file:D:/...` 是本机路径，三个人的路径一旦互相覆盖，谁拉下来谁打不开工程（见 §2.1）。

---

## 1. 仓库现状（实测，2026-12-01）

| 检查项 | 现状 | 结论 |
|---|---|---|
| 远程仓库 | `https://github.com/ygyguiui/universe_work` | — |
| 当前分支 | `main`（另有远程残留分支 `origin/asd`） | 建议清理 `asd` |
| 目录结构 | `client/`（Unity）、`server/`（仅空 `server.md`）、`docs/` | 仓库根 `resource/` 重复副本**已删**（2026-12-01），素材统一在 `client/Assets/resources/` |
| 代码入口 | `client/Assets/Scripts/{Core,Net,UI,Assistant}` | 唯一代码目录，7 个脚本已落地 |
| `.gitignore` | 已含 Unity/Python/OS 三类规则，并已加入 `.workbuddy/` | 基本够用，仍建议补 2 条（见 §10） |
| `.gitattributes` | `text=auto` + `*.cs/*.json/*.meta/*.unity/*.prefab` 强制 LF | **缺 LFS 规则，缺 UnityYAMLMerge** |
| Git LFS | **已安装 3.5.1，但未跟踪任何文件** | **必须配置**（APK/音频/高模会超限） |
| `core.autocrlf` | `true` | **与 `eol=lf` 冲突，建议改 `false`** |
| Unity 序列化 | `m_SerializationMode: 2`（Force Text） | ✅ 正确，场景/prefab 是文本，能 diff |
| Unity 版本控制 | `Visible Meta Files` | ✅ 正确 |
| 提交者身份 | `ygyguiui`、`cjleiao5`、`cjleo5` | ⚠️ 后两个疑似同一人两个邮箱，需统一 |
| **包依赖** | `manifest.json` 里 3 个包是 `file:D:/universe/unity_project/...` **本机绝对路径** | 🔴 **最严重**：B/C clone 后打不开工程，见 §2.1 |

**关于 `core.autocrlf=true` 的坑**：它会把工作区文件转成 CRLF，而 `.gitattributes` 要求 `eol=lf`。两者叠加的结果是——组员 A（Windows，autocrlf=true）和组员 B（autocrlf=false）之间，`.cs` 文件可能整文件显示"已修改"但看不出改了什么。统一成 `false` 最省事。

---

## 2. 每人首次配置（clone 后必做）

```bash
# ① 身份：必须是真名拼音或 GitHub 用户名，邮箱必须和 GitHub 账号一致
git config user.name  "你的名字"
git config user.email "你的邮箱@example.com"

# ② 关掉自动换行转换，交给 .gitattributes 统一管
git config core.autocrlf false

# ③ 启用 LFS 钩子
git lfs install

# ④ 别名（可选，省很多打字）
git config alias.st "status -sb"
git config alias.lg "log --oneline --graph --decorate -15"
```

**检查自己配对了没有：**

```bash
git config --list --show-origin | grep -E "user\.|autocrlf|lfs"
```

> ⚠️ **团队统一身份**：如果同一个人用两个邮箱提交过，历史里会显示成两个人（`git shortlog -sn` 会分裂）。本项目已经出现这个情况，建议那位同学把两个邮箱都加进 GitHub 账号的 Emails 设置，并在本仓库 `git config user.email` 里固定用一个。

### 2.1 🔴 首次打开工程前必做：修包路径

这一步不做，B 和 C 的 Unity **根本打不开这个工程**——不是报错提示，是卡在包解析、场景打不开。

原因：`client/Packages/manifest.json` 里有三个包写的是 A 电脑上的绝对路径。

```json
"com.unity.xr.picoxr":        "file:D:/universe/unity_project/PICO-Unity-Integration-SDK-release_2.5.0"
"com.unity.pico.livepreview": "file:D:/universe/unity_project/Unity Live Preview Plugin-1.0.5-20250211"
"com.coplaydev.unity-mcp":    "file:D:/universe/unity_project/unity-mcp-beta/MCPForUnity"
```

别人的机器上没有 `D:/universe/unity_project/`。后果链条是：

```
包解析失败 → PICO SDK 加载不了 → XRI（它的依赖）一起消失
→ 7 个脚本全部报「找不到 XRGrabInteractable」
```

看起来像"代码坏了"，其实是环境没对上。**W1 第 1 天必须解决，否则三个人只有 A 能干活。**

**三个方案，团队选一个写进群里：**

| 方案 | 做法 | 适合谁 |
|---|---|---|
| **① 统一目录（推荐）** | 三人都把 PICO SDK 2.5.0 解压到**完全相同的路径** `D:/universe/unity_project/PICO-Unity-Integration-SDK-release_2.5.0` | 全员，改动最小，`manifest.json` 一个字都不用动 |
| **② 删掉工具包** | 从 `manifest.json` 删掉 `com.coplaydev.unity-mcp`（MCP 调试）和 `com.unity.pico.livepreview`（PC 串流预览）——**两者都不是运行依赖** | B、C 用不上这两个，删完只剩 PICO SDK 一个要处理 |
| **③ Git URL** | 用 `https://` 形式引入（PICO 官方仓库） | 干净，但未必有 2.5.0 这个精确版本 |

**关键纪律**：`manifest.json` 和 `packages-lock.json` **只有 A 能提交**。B、C 本地改完不要 commit，否则三个人的绝对路径会互相覆盖，每次拉取都在打架。

> 判断自己有没有这问题：Unity 打开工程后看 `Window → Package Manager`，如果 PICO XR 显示 "Error" 或直接不见了，就是它。

---

## 3. 分支模型

三个人、6 周、彼此有依赖（A 等 C 的 Mock），用**长期个人分支 + 里程碑合并**最稳：

```
main                        ← 受保护，随时可出 APK，只接受 PR 合并
 ├── a/client               ← A：交互与玩法程序
 ├── b/art                  ← B：美术、场景、音频
 └── c/server               ← C：后端、AI、集成发布
```

**规则**

- 任何人**不直接往 `main` 提交**，只通过 Pull Request 合并；
- 个人分支长期存在，小改动直接在上面提交，不用每次开新分支（学生团队开太多分支反而乱）；
- 每天下班前把 `main` 合到自己分支（保持不落后）；
- 每个里程碑（M1~M6）合并一次到 `main`，合并前 `main` 必须能打包。

**常用分支命令**

```bash
git switch main                  # 切到 main
git pull                         # 拉最新
git switch -c a/client           # 建并切到自己的分支（第一次）
git switch a/client              # 之后切回自己的分支
git branch -vv                   # 看本地分支跟踪情况
git branch -d 旧分支名            # 删已合并的本地分支
```

清理远程残留分支（`asd`）：

```bash
git push origin --delete asd
```

---

## 4. 日常流程

### 4.1 每天开工（30 秒）

```bash
git switch a/client      # 换成自己的分支
git pull --rebase        # 拉远程自己的分支
git merge main           # 把 main 的最新进展并进来
```

### 4.2 干活中随手提交

```bash
git status                       # 先看改了什么
git add client/Assets/Scripts/Core/ValidationService.cs
git add client/Assets/Scripts/Core/ValidationService.cs.meta   # .meta 别忘了！
git commit -m "feat(core): 实现 CPU 方向校验，三角偏差>15° 拒绝吸附"
```

### 4.3 收工

```bash
git status
git push
```

### 4.4 里程碑合入 main

在 GitHub 上开 PR：`a/client` → `main`。
PR 描述写清：**做了什么 / 怎么验证的 / 有没有影响别人的改动**。
至少一个人 Approve 再合并（三人互看，也是答辩时的协作证明）。

---

## 5. 提交信息规范

格式：`类型(范围): 说明`

| 类型 | 用途 |
|---|---|
| `feat` | 新功能 |
| `fix` | 修 bug |
| `refactor` | 重构，不改行为 |
| `art` | 美术资源、场景、材质 |
| `docs` | 文档 |
| `chore` | 构建、配置、依赖 |

示例：

```
feat(core): 实现 8 步装机状态机
fix(socket): 修复内存条插到底后仍判定未安装
art(parts): 8 个零件预制体统一 pivot 到插入点
feat(server): 新增 /api/v1/assistant/explain 端点
chore(build): 开启 Allow downloads over HTTP
```

一句话说清"改了什么"，不要写 `update`、`修改一下`、`111`。

---

## 6. Unity 专项规则

### 6.1 必须提交

| 路径 | 说明 |
|---|---|
| `client/Assets/**`（含所有 `.meta`） | 资源与脚本 |
| `client/ProjectSettings/**` | 工程设置（渲染管线、XR、打包配置） |
| `client/Packages/manifest.json` + `packages-lock.json` | 依赖版本锁定，**必须提交**，否则组员装的包版本不一致。**但只有 A 能提交**——里面有本机绝对路径（§2.1） |
| `server/**`（去掉 `.venv`、`__pycache__`、`.env`） | 后端代码 |

### 6.2 绝对不要提交

`Library/` `Temp/` `Logs/` `obj/` `Build/` `Builds/` `UserSettings/` `*.csproj` `*.sln` `Library/` `.venv/` `.env`

> 这些已经在 `.gitignore` 里了。但如果你曾经 `git add -f` 强制添加过，它就进了历史，需要显式移除（见 §8.6）。

### 6.3 为什么场景/prefab 一定会冲突

`.unity` 和 `.prefab` 是 YAML，Unity 用 **fileID** 做对象交叉引用。两个人同时改同一个 prefab，两边都会分配新的 fileID，合并后引用会指向错的物体——**症状是"脚本丢了""材质变粉""物体消失"**。

**所以本项目的硬规则（与 PRD §11.5 一致）：**

| 文件 | 只有谁能改 |
|---|---|
| `client/Assets/Scenes/Workbench.unity` | **只有 A**（目前是 `SampleScene.unity`，A 会新建） |
| `client/Assets/Art_Workbench.prefab` | 只有 B |
| `client/Assets/Assistant_UI.prefab` | 只有 C |
| `client/Packages/manifest.json` + `packages-lock.json` | **只有 A**（含本机绝对路径，见 §2.1） |
| `ProjectSettings/*.asset` | 改动前先在群里说一声，由一个人改完提交 |

**目录即边界**：`Assets/Scripts/Core` + `Assets/Scripts/UI` 归 A，`Assets/Art` + `Assets/Prefabs` 归 B，`server/` + `Assets/Scripts/Assistant` 归 C。不跨目录改，冲突率≈0。

### 6.4 拉取后必做

别人改了资源，你 `git pull` 之后：

1. **切回 Unity 窗口**，等它自动重新导入（右下角转圈结束）；
2. 如果是新装的包（`manifest.json` 变了），Unity 会让你重启，照做；
3. **打开 `Window → Package Manager` 扫一眼**：如果 `PICO XR` 或 `XR Interaction Toolkit` 变成 Error / 不见了，说明你的本地包路径和提交者对不上（§2.1）；
4. 打开场景确认没有"Missing Script"——有的话通常是 `.meta` 没跟着提交，或脚本被移动过。

---

## 7. 冲突处理手册

### 7.1 先判断冲突类型

```bash
git status
```

- `both modified: xxx.cs` → 文本冲突，正常解
- `both modified: xxx.unity` / `.prefab` → **危险，走 §7.3**
- `both modified: ProjectSettings.asset` → 走 §7.4
- `both modified: xxx.glb` / `.png` / `.wav` → 二进制，**无法合并**，走 §7.5

### 7.2 文本冲突（.cs / .json / .md）

打开文件，会看到：

```
<<<<<<< HEAD
你的版本
=======
别人的版本
>>>>>>> a/client
```

改成你要的最终内容，**删掉三行标记**，然后：

```bash
git add 冲突文件
git commit                # merge 场景
# 或 git rebase --continue  （rebase 场景）
```

### 7.3 场景 / Prefab 冲突（最重要）

**不要手改。** 按优先级选一条：

**方案一（推荐，最省时间）：放弃自己的那份，重新在 Unity 里改**

```bash
git checkout --ours   client/Assets/Scenes/Workbench.unity
git add client/Assets/Scenes/Workbench.unity
```

代价是丢掉自己未提交的场景改动，但保证工程能开。**这也是为什么规则是"场景只有一个人改"**。

**方案二：配置 UnityYAMLMerge（SmartMerge），让 Unity 自己合**

先找到你机器上的路径（Hub 安装的默认在）：

```
C:\Program Files\Unity\Hub\Editor\2022.3.62f3c1\Editor\Data\Tools\UnityYAMLMerge.exe
```

配置：

```bash
git config --global merge.unityyamlmerge.name "Unity SmartMerge"
git config --global merge.unityyamlmerge.driver "\"C:/Program Files/Unity/Hub/Editor/2022.3.62f3c1/Editor/Data/Tools/UnityYAMLMerge.exe\" merge -p \"%O\" \"%A\" \"%B\" \"%A\""
git config --global merge.unityyamlmerge.recursive binary
```

再在 `.gitattributes` 末尾追加（见 §9.3）。之后冲突时 Unity 会尝试三方合并，但**仍可能合错**，合完必须打开场景肉眼检查。

**方案三：真需要两个人改同一个 prefab**

停下来沟通，一个人先提交，另一个人 `git checkout` 丢弃自己的改动，重新在 Unity 里做一次。**不要试图合并。**

### 7.4 ProjectSettings 冲突

大概率是两个人分别改了不同设置（一个开 XR、一个改包名）。

```bash
git checkout --ours client/ProjectSettings/ProjectSettings.asset
```

然后**在 Unity 里重新设置对方改的那一项**（问清楚他改了什么）。别用文本编辑器合——里面全是序列化索引，改错一位就启动不了。

### 7.5 二进制冲突（glb / png / wav / apk）

Git 完全无法合并，只能选一边：

```bash
# 用你的
git checkout --ours client/Assets/resources/cpu.glb
# 或用他的
git checkout --theirs client/Assets/resources/cpu.glb

git add client/Assets/resources/cpu.glb
```

**规矩：同一个模型/贴图，同一时间只能一个人改。** 改之前群里喊一声。

### 7.6 想放弃这次合并

```bash
git merge --abort        # 合并冲突中途放弃
git rebase --abort       # 变基冲突中途放弃
git checkout .           # 丢弃所有未提交的改动（慎用，不可恢复）
```

---

## 8. 故障恢复

### 8.1 push 被拒：`non-fast-forward`

说明远程有你没有的提交。

```bash
git pull --rebase
git push
```

**不要用 `git push -f` 解决这个问题。**

### 8.2 提交到了错的分支

```bash
# 假设在 main 上误提交了，想挪到 a/client
git branch a/client          # 在当前提交上建分支（保住提交）
git reset --hard origin/main # main 退回远程状态
git switch a/client          # 提交在新分支上，没丢
```

### 8.3 撤销最近一次提交（保留改动）

```bash
git reset --soft HEAD~1
```

改动还在工作区，重新 `add` + `commit` 即可。**只能对未 push 的提交用。**

### 8.4 只想撤销某个文件的改动

```bash
git restore client/Assets/Scripts/Core/Foo.cs
```

### 8.5 误删了文件想找回

```bash
git restore client/Assets/Scenes/Workbench.unity           # 从当前提交恢复
git restore --source=HEAD~1 path/to/file                   # 从上一次提交恢复
```

> ⚠️ **在 Unity 里删资源要用 Unity 删（右键 Delete），不要在资源管理器里删。** 后者会留下孤儿 `.meta`，导致引用断裂。

### 8.6 不小心提交了 Library / 大文件

```bash
# 从索引移除但保留本地文件
git rm -r --cached client/Library
git rm --cached bigfile.apk

# 确认 .gitignore 已包含它，然后提交
git commit -m "chore: 移除误提交的 Library"
```

⚠️ 这只对**最新提交**有效。若已 push 且历史里还有大文件，需要 `git filter-repo` 重写历史——**必须先跟组员约定时间**，所有人重新 clone。

### 8.7 detached HEAD（提示 "You are in 'detached HEAD' state"）

```bash
git switch -c rescue      # 把当前状态存成新分支
```

### 8.8 所有 `.meta` 突然全变成"已修改"

是换行符问题。按 §2 把 `core.autocrlf` 设 `false`，然后：

```bash
git add --renormalize .
git status
```

---

## 9. Git LFS 配置

### 9.1 为什么必须配

GitHub 单文件硬上限 **100 MB**，仓库软上限 **1 GB**。本项目会产出：

- PICO 打包的 **APK 约 150–400 MB**（超限，直接推不上去）
- 高模 fbx、贴图 psd、音频 wav（单个几十 MB 很常见）

LFS 把这些文件存到独立存储，仓库里只留指针。**免费额度：1 GB 存储 + 1 GB/月流量**，学生项目够用。

### 9.2 配置步骤

```bash
cd D:/universe/universe_work

# ① 启用（每人每机器一次）
git lfs install

# ② 让 LFS 跟踪这些后缀
git lfs track "*.glb" "*.gltf" "*.fbx" "*.obj" "*.blend"
git lfs track "*.png" "*.jpg" "*.jpeg" "*.psd" "*.tga" "*.exr"
git lfs track "*.wav" "*.mp3" "*.ogg" "*.mp4"
git lfs track "*.apk" "*.aab"

# ③ 提交规则文件（关键，否则别人 clone 下来没有规则）
git add .gitattributes
git commit -m "chore: 配置 Git LFS 跟踪二进制资源"

# ④ 验证
git lfs track          # 列出当前规则
git lfs ls-files       # 列出已在 LFS 中的文件
```

### 9.3 `.gitattributes` 建议内容（完整版）

把现有文件改成下面这样（保留原有换行规则，追加 LFS 与 Unity 合并规则）：

```gitattributes
# ============ 换行符：统一 LF 存储 ============
* text=auto
*.cs     text eol=lf
*.js     text eol=lf
*.json   text eol=lf
*.meta   text eol=lf
*.unity  text eol=lf
*.prefab text eol=lf
*.py     text eol=lf
*.md     text eol=lf

# ============ Unity 智能合并（需配合 §7.3 的 git config）============
*.unity  merge=unityyamlmerge
*.prefab merge=unityyamlmerge
*.asset  merge=unityyamlmerge

# ============ Git LFS：二进制资源 ============
*.glb   filter=lfs diff=lfs merge=lfs -text
*.gltf  filter=lfs diff=lfs merge=lfs -text
*.fbx   filter=lfs diff=lfs merge=lfs -text
*.obj   filter=lfs diff=lfs merge=lfs -text
*.blend filter=lfs diff=lfs merge=lfs -text
*.png   filter=lfs diff=lfs merge=lfs -text
*.jpg   filter=lfs diff=lfs merge=lfs -text
*.jpeg  filter=lfs diff=lfs merge=lfs -text
*.psd   filter=lfs diff=lfs merge=lfs -text
*.tga   filter=lfs diff=lfs merge=lfs -text
*.exr   filter=lfs diff=lfs merge=lfs -text
*.wav   filter=lfs diff=lfs merge=lfs -text
*.mp3   filter=lfs diff=lfs merge=lfs -text
*.ogg   filter=lfs diff=lfs merge=lfs -text
*.mp4   filter=lfs diff=lfs merge=lfs -text
*.apk   filter=lfs diff=lfs merge=lfs -text
*.aab   filter=lfs diff=lfs merge=lfs -text
```

> ⚠️ **`*.asset` 不要放进 LFS**。Unity 的 `.asset`（ScriptableObject、PXR 设置）在 Force Text 模式下是 YAML 文本，需要 diff/merge。放进 LFS 会失去合并能力。

### 9.4 历史里已有的文件要不要转 LFS？

现状：10 个 glb 现在**只有一份**，在 `client/Assets/resources/`（合计约 17 MB，单文件最大 3.2 MB）。仓库根那份重复副本已于 2026-12-01 删除，仓库少背 18 MB。

| 方案 | 命令 | 代价 |
|---|---|---|
| **A. 只管以后（推荐）** | 配好规则即可 | 旧文件仍在普通 git 里，仓库略大，但**零风险** |
| B. 回写历史 | `git lfs migrate import --include="*.glb" --everything` | **重写所有 commit hash**，三人必须全部重新 clone，且有搞乱分支的风险 |

**建议选 A**。现有 glb 单文件最大才 3.2 MB，远低于 GitHub 100 MB 限制，不值得为它重写历史。真正需要 LFS 的是**以后的 APK、高模 fbx、wav**——而且 APK 本身**更应该走 GitHub Releases 而不是提交进仓库**。

### 9.5 常见 LFS 问题

**clone 后模型文件是 130 字节的文本？** 说明没装 LFS：

```bash
git lfs install
git lfs pull
```

**`git lfs push` 报额度不足？** 检查是否把 `Build/` 里的 APK 提交了——不该提交，改用 Releases。

---

## 10. `.gitignore` 补充现状

**已完成**：`# AI 工作区` 段（`.workbuddy/`）已加入 `.gitignore`，现在 `git status` 不再看到这个目录。

**仍建议补**的规则如下，追加到 `.gitignore` 末尾：

```gitignore
# ==========================================
# 4. 项目专属
# ==========================================
# AI 助手的工作区缓存与个人记忆（不共享给组员）—— 已加入
.workbuddy/

# Unity 打包产物（走 GitHub Releases，不进仓库）
*.apk
*.aab
*.unitypackage

# 后端运行时产物
server/logs/
*.jsonl
server/.env

# Unity 崩溃日志
sysinfo.txt
crashlytics-build.properties
```

---

## 11. 命令速查表

| 我想… | 命令 |
|---|---|
| 看当前状态（简短） | `git status -sb` |
| 看改了什么内容 | `git diff` / `git diff --staged` |
| 看提交历史（图形） | `git log --oneline --graph --all -20` |
| 看某文件谁改的 | `git log -p -- path/to/file` |
| 看某行谁写的 | `git blame path/to/file` |
| 加单个文件 | `git add path/to/file` |
| 提交 | `git commit -m "feat(core): xxx"` |
| 拉最新（变基） | `git pull --rebase` |
| 推上去 | `git push` |
| 第一次推新分支 | `git push -u origin a/client` |
| 切分支 | `git switch 分支名` |
| 建并切新分支 | `git switch -c 分支名` |
| 把 main 并进来 | `git merge main` |
| 看远程分支 | `git branch -r` |
| 撤销未提交的单文件改动 | `git restore path/to/file` |
| 撤销最近一次提交（留改动） | `git reset --soft HEAD~1` |
| 暂存当前改动去干别的 | `git stash` → `git stash pop` |
| 看谁提交了多少 | `git shortlog -sn` |

---

## 12. 现在就该做的五件事

按顺序执行，做完仓库才算"能多人协作"。**① 最紧急，不做的话 B/C 今天开不了工。**

```bash
# ① 修包引用（详见 §2.1）—— 决定 B/C 能不能打开工程
#    推荐做法：三人都把 PICO SDK 2.5.0 解压到同一路径
#    D:/universe/unity_project/PICO-Unity-Integration-SDK-release_2.5.0
#    然后从 manifest.json 删掉用不上的两个开发期工具包：
#      com.coplaydev.unity-mcp / com.unity.pico.livepreview
#    改完先别提交，先让 B/C 各自确认 Package Manager 里 PICO XR 正常

# ② 修换行符配置（消除"莫名其妙整文件改动"）
git config core.autocrlf false

# ③ 配 LFS 规则（防以后 APK/音频推不上去）
git lfs install
git lfs track "*.glb" "*.gltf" "*.fbx" "*.png" "*.jpg" "*.tga" "*.wav" "*.mp3" "*.ogg" "*.apk"
git add .gitattributes
git commit -m "chore: 配置 Git LFS 跟踪二进制资源"

# ④ 提交 .gitignore（.workbuddy 已加，APK/后端日志按 §10 补齐）
git add .gitignore
git commit -m "chore: 补充 .gitignore（workbuddy/APK/后端日志）"

# ⑤ 提交已装好的 SDK、7 个脚本、两份文档
git add client/Assets/XR client/Assets/XR.meta
git add client/Assets/XRI client/Assets/XRI.meta
git add client/Assets/Scripts client/Assets/Scripts.meta
git add client/Assets/resources/PXR_ProjectSetting.asset client/Assets/resources/PXR_ProjectSetting.asset.meta
git add client/Assets/resources/PXR_SDKSettingAsset.asset client/Assets/resources/PXR_SDKSettingAsset.asset.meta
git add client/Assets/resources/PicoSdkPCConfig.json client/Assets/resources/PicoSdkPCConfig.json.meta
git add client/ProjectSettings/XRPackageSettings.asset
git add client/ProjectSettings/ProjectSettings.asset
git add client/Packages/manifest.json client/Packages/packages-lock.json
git commit -m "chore(xr): 接入 PICO SDK 与 XRI，落地客户端数据层与通信层骨架"

# ⑥ 文档单独一次提交（含删除空的 docs.md）
git add docs/
git commit -m "docs: PRD v1.3 按工程实测校准，新增 Git 协作手册"

# ⑦ 推上去
git push
```

**已完成**：重复的根 `resource/` 已删除（10 个 glb 逐个校验 MD5 一致后 `git rm -r`，省 18MB）。**这些删除已在暂存区**，所以先单独提交一次，否则会混进下一个提交：

```bash
git commit -m "chore: 删除与 Assets/resources 重复的 18MB 素材副本"
```

> 提交前 `git status` 应该看到 10 行 `D  resource/*.glb`（`D` 在左列 = 已暂存），而 `client/Assets/resources/` 里的 10 个 glb **不受影响**。

> ⑤ 之所以逐个文件 `add` 而不是 `git add client/`，是因为要确保 `Library/`、`Temp/` 这些没被顺带加进去。提交前用 `git status` 复核一遍。**`.meta` 一个都不能漏**，漏了组员拉下来引用全断。

---

## 13. 三人协作纪律回顾

| 规则 | 原因 |
|---|---|
| 目录即边界，不跨目录改代码 | 从根上消灭代码冲突 |
| 场景/prefab 单一所有者 | Unity 的 fileID 机制决定它不能并行改 |
| 每天开工先 `pull`，收工必 `push` | 减少积压，冲突规模小 |
| 小步提交，一天至少一次可运行提交 | 出事能回滚到"能跑"的状态 |
| `main` 永远能打包 | 答辩前任何一天都能出包 |
| 改 `ProjectSettings` 前先沟通 | 里面是序列化索引，冲突难解 |
| `manifest.json` 只由 A 提交 | 含本机绝对路径，多人改会让所有人打不开工程 |
| PR 至少一人 Approve | 也是答辩时"团队协作"的实证材料 |
