# universe_work · VR 装机模拟器（BuildIt VR）

在 Unity 里做一款 **VR 装机模拟游戏**，玩家戴头显抓零件、装机、判对错，
全程有一个 **AI 助教**能回答「内存插哪两个槽」「插反了怎么办」。

- 主线平台：**PICO Neo3（Android 10 / API 29，6DoF 双手柄）+ Windows 桌面模式** —— Unity 2022.3.62f3c1（内置渲染管线），头显接入走 PICO Integration SDK 2.5.3，由 `VrRig` 直接读 `UnityEngine.XR.InputDevice`（未使用 OpenXR / XRI）
- 交付形态：Android APK（`dist/android/BuildItVR.apk`）+ 本机运行的 FastAPI 助教后端（Ollama 本地模型 + faster-whisper 语音识别 + Windows SAPI 语音播报）
- 当前分支：**`main`**（交付主线；个人开发在 `mhy`、`c/server`、`b/art` 等分支，提交后合入 main）

| 要求 | 交付物 | 位置 |
|---|---|---|
| 需求的明确定义（PRD） | 需求规格 + 架构 + 测试计划 + 验收标准 | `docs/PRD-VR装机模拟.md` |
| 环境配置（Python / Ollama / 局域网） | 一键启动、环境自检、局域网与头显安装脚本 | `server/`（`check-env.bat`、`start-all.bat`、`start-lan.bat`、`tools/`） |
| 初步原型（界面 / 3D 资产） | Unity 工程 + VR 场景 / 硬件模型 / AI 助教面板 | `client/` |

---

## 三分钟跑起来（Windows）

> 前提：装了 Python 3.10+（本项目 `.venv` 为 3.10.10）；想用真 AI 回答还需要本机有 Ollama 和模型 `qwen2.5:7b-instruct`。

```bat
git clone https://github.com/ygyguiui/universe_work.git
cd universe_work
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

### 头显 / 局域网联调（不想只在电脑上跑时）

```bat
cd server
start-lan.bat          :: 后端监听 0.0.0.0:8000，供头显访问
```

头显与电脑连同一 WiFi，USB 连电脑后运行 `server\tools\install-to-pico.bat`：安装 `dist/android/BuildItVR.apk`，并把 `client\Assets\Resources\server_url.txt`（`http://主机局域网IP:8000`）推到 `/sdcard/Android/data/com.universe_work.client/files/server_url.txt`；防火墙需放行 8000 端口（可运行 `server\tools\fix-lan-firewall.bat`）。首次语音会弹出麦克风授权，允许即可。

**电脑开「移动热点」给头显连**：用 `ipconfig` 看标着「本地连接*」的无线网卡 IPv4 地址，头显上的 `server_url.txt` 写 `http://<该IP>:8000`（USB 连一次跑 `install-to-pico.bat` 或 `adb push` 推过去即可，之后可拔线）。Windows 会把热点网卡识别为「公用」网络，`fix-lan-firewall.bat` 会额外删掉系统自动生成的 python.exe 入站阻止规则（取消防火墙弹窗留下的），并放行本网段（LocalSubnet）访问 8000，热点下同样生效。

---

## 目录地图

```
client/        Unity 工程（场景与交互、硬件模型、AI 助教面板、Android 打包脚本）
server/        FastAPI 助教后端 + 知识库 + 语音服务 + 账号与管理后台
  app/         接口、检索、提示词、Ollama 客户端、兜底、安全断言拦截(guard)、faster-whisper/SAPI 语音
  tools/       doctor 自检 · start_all 一键启动 · install-to-pico 头显安装 · fix-lan-firewall 防火墙
docs/          PRD、API 说明、交互规格、打包/登录/后台/数据存储说明
```

> 打开 `client/` 需要 **Unity 2022.3.62f3c1**（含 Android Build Support；本机已安装）。

---

## 当前状态（2026-12-29）

| 项 | 状态 |
|---|---|
| 真实模型接入（`/ask` `/explain` `/finish`） | ✅ `source=ai`（qwen2.5:7b-instruct，本机 Ollama） |
| 缓存 / 单飞 | ✅ 实测（`source=cache` 0 ms；并发峰值队列 3） |
| `stepIndex` 1–8 契约 / 兜底文案一致 | ✅ 7/7、8/8 |
| 语音链路 | ✅ faster-whisper `large-v3-turbo`（GPU float16，单次 0.3–0.6 s）+ Windows SAPI 播报 |
| 账号与管理后台 | ✅ 注册 / 登录、记录入 SQLite（`server/data/app.db`）、`/admin` 管理后台 |
| Unity 场景 / 8 步装机 / 硬件模型 | ✅ 主场景 `Main.unity`，21 款配件预制体（+1 塔式散热器），VR 手持缩放与机箱装配修正 |
| 头显运行与打包 | ✅ PICO Neo3 可跑（6DoF 双手柄 + 机械手 + 摇杆移动）；菜单 `BuildItVR → 构建 Android APK` 出 `dist/android/BuildItVR.apk` |
| 自动化回归 | ✅ PlayMode 回归 6 通过 / 0 失败 / 1 跳过 |

---

## 常用命令

```bat
cd server
check-env.bat                        :: 环境自检（只读，不动任何文件）
start-all.bat                        :: 一键启动：Ollama → 推理自检 → FastAPI 后端
start-lan.bat                        :: 监听 0.0.0.0:8000（头显 / 局域网联调）
python tools\doctor.py               :: 环境自检实现（等价 check-env.bat）
tools\install-to-pico.bat            :: 安装 APK 到头显并推送 server_url.txt
tools\fix-lan-firewall.bat           :: 放行 8000 端口入站（需管理员）
```
