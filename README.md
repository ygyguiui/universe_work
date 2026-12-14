# universe_work · VR 装机模拟器（BuildIt VR）

课程大作业：在 Unity 里做一款 **PC VR 装机模拟游戏**，玩家戴头显抓零件、装机、判对错，
全程有一个 **AI 助教**能回答「内存插哪两个槽」「插反了怎么办」。

- 主线平台：**PC VR（Windows + OpenXR / SteamVR）** —— ⚠️ 现状：工程暂未接入 OpenXR / XR Interaction Toolkit，当前可交付的是**桌面模式 + 灰盒场景**，头显接入列为后续工作（见 `docs/计划执行版.md` §5）
- 交付形态：Unity 原生构建包（exe）+ 本机运行的助教后端；网页路线已评估为 No-Go
- 当前分支：**`c/server`**（C 线：交互设计 / AI 助教 / 集成部署）

---

## 老师要的三样东西在哪

| 要求 | 交付物 | 位置 |
|---|---|---|
| 需求的明确定义（PRD） | 需求规格 + 架构 + 测试计划 + 验收标准 | `docs/PRD-VR装机模拟.md` |
| 环境配置（git / docker） | Dockerfile、compose、一键启动、环境自检、协作规范 | `server/`、`docs/Git协作手册.md` |
| 初步原型（界面 / 3D 资产） | Unity 工程 + AI 助教面板 | `client/`（面板见 `docs/AI助教面板-联调说明.md`） |

给教师看的**一页纸索引**：`docs/交付清单.md`
进度与逐日排期：`docs/计划执行版.md`
测试证据：`docs/测试报告.md`

---

## 三分钟跑起来（Windows）

> 前提：装了 Python 3.10+；想用真 AI 回答还需要本机有 Ollama 和模型 `qwen3:8b`。

```bat
git clone https://github.com/ygyguiui/universe_work.git
cd universe_work
git checkout c/server
cd server

check-env.bat          :: 1. 自检：缺什么、配置对不对，一眼看到
start-all.bat          :: 2. 起 Ollama + 推理自检 + 后端（Ctrl+C 停）
```

`start-all.bat` 的最后一行会打印 **`推理自检 : OK`** 或 **`FAIL`**。
这个自检是真跑一次推理，不是 ping 端口——因为「进程活着但每次推理都 500」是真实踩过的坑（D-10）。
看到 FAIL 就按它给的顺序处理，别再猜配置。

浏览器打开 <http://127.0.0.1:8000> → 看到 `{"name": "BuildIt VR Assistant API", ...}` 即成功；
接口文档在 <http://127.0.0.1:8000/docs>。

**只想验接口、没有模型**：把 `server/.env` 的 `MOCK_MODE` 改成 `true`，照样能跑通全链路（回答是规则话术）。

### 用 Docker（不想装 Python 依赖时）

```bat
cd server
docker compose up --build
```

模型**不在镜像里**（4.9 GB，故意不打包）：容器通过 `host.docker.internal:11434` 访问宿主机的 Ollama。
所以容器能起、接口能通；要真 AI 回答，宿主机得开着 Ollama。

---

## 目录地图

```
client/        Unity 工程（A 的场景与交互、B 的资产、C 的助教面板）
server/        FastAPI 助教后端 + 知识库 + 评测/自检/契约脚本
  app/         接口、检索、提示词、Ollama 客户端、兜底、安全断言拦截(guard)
  tools/       doctor 自检 · start_all 一键启动 · eval 评测 · tc30 契约
               · export_fallback · record_walkthrough 8 步问答录制
  tests/       pytest 单元测试（25 条）
docs/          PRD、协作手册、交互规格、测试报告、计划、面板说明
  test/        8 步问答录制（含人工评分表）+ 缺陷台账
resource/      素材
```

> 打开 `client/` 需要 **Unity 2022.3.62f3c1**（本机目前只装了 Hub，没装 Editor）。

---

## 当前状态（2026-12-14）

| 项 | 状态 |
|---|---|
| 真实模型接入（`/ask` `/explain` `/finish`） | ✅ `source=ai`，0.46–0.88 s |
| 缓存 / 单飞 | ✅ 实测（`source=cache` 0 ms；并发峰值队列 3） |
| `stepIndex` 1–8 契约 / 兜底文案一致 | ✅ 7/7、8/8 |
| 24 题评测 | ⚠️ 22/24（2 题判据争议，报告如实记录） |
| 8 步真实问答录制（人工评分素材） | ✅ 16 条，15/16 `source=ai`（1 条被安全拦截主动降级） |
| Unity 助教面板 | ✅ 代码 + 一键搭建，待 Editor 装好后 Play 验证 |
| 原生构建包（exe） | ❌ 需先装 Unity Editor 2022.3.62f3c1 |
| 8 步状态机 / 场景资产 / XR 接入 | 🚧 A、B 负责中；XR 运行时全项目尚未接入 |

---

## 常用命令

```bat
cd server
python -m pytest -q                  :: 单元测试（25 条）
python tools\doctor.py               :: 环境自检（只读，不动任何文件）
python tools\tc30_contract.py        :: stepIndex 契约
python tools\eval.py --out eval_report.md --timeout 20
python tools\record_walkthrough.py   :: 8 步真实问答录制 → docs/test/（要先起服务）
python tools\export_fallback.py      :: 改过知识库后同步客户端兜底话术
```
