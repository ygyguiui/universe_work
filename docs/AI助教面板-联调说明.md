# AI 助教面板 · 联调说明

## 现状（先说清楚，别重复造轮子）

`client/Assets/_Project/Scripts/` 里**逻辑代码早就写好了**（12-01 提交 `7f31f81`）：

| 文件 | 作用 |
|---|---|
| `Net/ServerConfig.cs` | 后端地址、超时、重试、健康检查间隔 |
| `Net/ApiModels.cs` | 与后端 `models.py` 一一对应的请求/响应模型 |
| `Net/AIChatClient.cs` | 发请求：单飞、1.5s 去重、失败重试、健康巡检、断网本地兜底 |
| `Assistant/AssistantPanel.cs` | 面板控制器：输入、发送、打字机回显、来源着色 |
| `Debug/AssistantDebugUI.cs` | IMGUI 调试面板（`BuildItVR → 创建联调测试物体`），只用来证明链路通 |
| `Debug/AssistantDebugSetup.cs` | 上面那个调试面板的一键创建菜单 |

**原本缺的是界面层：工程里没有任何 Canvas / prefab。**
现在由 `Scripts/Editor/AssistantPanelBuilder.cs` 一键补齐：搭界面 + 挂脚本 + 连引用 + 中文字体 + 存 prefab。

---

## 两个菜单入口

| 菜单 | 渲染方式 | 用在哪 |
|---|---|---|
| **BuildItVR → 创建 AI 助教面板（桌面/录屏）** | Screen Space Overlay，右下角 | 桌面调试、答辩录屏、抓图 |
| **BuildItVR → 创建 AI 助教面板（VR 世界空间·实验）** | World Space，挂主相机前 1.2m | 头显里能看见面板本体 |

两者用的是**同一套脚本**，只是 Canvas 的渲染模式不同。桌面版跑通了再试 VR 版。

生成物：
- Canvas + 面板（顶部色条 / 标题 / 状态行 / 可滚动答案区 / 输入框 / 按钮）
- 挂上 `AIChatClient` + `AssistantPanel`，所有私有引用由 `SerializedObject` 连好，不用手拖
- `Assets/_Project/Settings/ServerConfig.asset`（默认 `127.0.0.1:8000`）
- `Assets/_Project/Art/Fonts/SimHei.ttf`（复制系统黑体，动态字体，中文不会变方块）
- `Assets/_Project/Art/Assistant_UI.prefab` / `Assistant_UI_VR.prefab`

---

## 三步跑起来

### 1. 启动后端

```powershell
# 窗口 1：模型
set OLLAMA_MODELS=D:\ollama_model && D:\ollama_model\ollama.exe serve

# 窗口 2：后端
cd D:\github-work\universe_work\server
E:\tools\Python\python -m uvicorn app.main:app --host 127.0.0.1 --port 8000
```

### 2. Unity 里点菜单

打开 `client` 工程 → 菜单 **BuildItVR → 创建 AI 助教面板（桌面/录屏）**
先用 **BuildItVR → 检查后端连接** 确认能连上，再按 Play。

### 3. 按 Play 试

输入「内存插哪两个槽？」，回车或点按钮。

| 场景 | 状态行显示 | 答案颜色 |
|---|---|---|
| 真模型回答 | `本地模型 · 900 ms` | 冷白 |
| 同一个问题再问 | `缓存命中 · 0 ms` | 冷白 |
| 后端关了 | `兜底话术 · 0 ms` + 状态行 `后端离线 · 走本地兜底` | **琥珀色** |
| 请求中途 | `正在思考…`（省略号会动） | — |

> 颜色是有意设计的：**琥珀色 = 这句不是真模型说的**。答辩时老师问「这是 AI 生成的吗」，看颜色就能答，不用翻日志。

**离线兜底话术从哪来（DEL-C-08 / TC-34）**：唯一数据源是 `server/app/knowledge/steps.json`，由导出脚本同步给 Unity：

```bash
cd server
python tools/export_fallback.py     # → client/Assets/_Project/Resources/Fallback/fallback_zh.json
```

`AIChatClient` 启动时读这份 JSON，客户端**不再手抄第二份文案**。改了话术的正确流程：改 `steps.json` → 跑导出 → 两个文件一起提交。以前手抄的那 8 句和后端实测 0/8 一致，属于白纸黑字的硬伤，现在从机制上消灭了。

---

## 本次优化点（相对 12-01 版）

1. **打字机效果**：答案逐字出现，句号/问号/换行处各停 0.16s，读起来像有人在讲。
2. **可跳过**：打字过程中按 `空格` / `回车` 直接显示全文（焦点在输入框时不会误触）。VR 手柄可调 `AssistantPanel.SkipTyping()`。
3. **来源着色**：真模型/缓存=冷白，兜底/离线/Mock=琥珀，状态行同步变色。
4. **离线可见**：`AIChatClient` 新增 `ServerOnlineChanged` 事件，后端一掉线状态行立刻提示，不再靠猜。
5. **长答案可滚动**：答案区改成 `ScrollRect + RectMask2D + ContentSizeFitter`，逐字输入时自动跟到底部，超过 4 行也不会被裁掉。
6. **思考态动画**：等待时显示 `正在思考...`，避免界面看着像卡死。
7. **交互保护**：等待期间按钮与输入框同时置灰；顺带修了客户端一个去重 bug（忙时被丢弃的请求原先会占住 1.5s 去重窗口，导致紧接着的重试被误判为重复点击）。
8. **VR 世界空间变体**：同一套逻辑可直接挂到相机前，为头显演示留好位置。

---

## A 的场景做好后怎么接

只要一行。让 A 的 8 步状态机在步骤变化时调用：

```csharp
FindObjectOfType<BuildItVR.Assistant.AssistantPanel>().SetStep(当前第几步);
```

`SetStep` 内部会 `Mathf.Clamp(stepIndex, 1, 8)`，停掉正在打的字，并清空上一步的旧答案。

`stepIndex` 1~8 的含义必须和后端 `steps.json` 完全一致（文档 TC-30）：

| 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 |
|---|---|---|---|---|---|---|---|
| CPU 安装 | 内存 | M.2 SSD | 散热器 | 主板入箱 | 电源供电 | 显卡 | 开机自检 POST |

---

## 已知缺口

| 项 | 状态 |
|---|---|
| 面板 UI / 中文字体 | ✅ 已有 |
| 打字机效果（DEL-C-06） | ✅ 本次补齐 |
| 离线可见（着色 + 事件） | ✅ 本次补齐 |
| 长答案滚动 | ✅ 本次补齐 |
| **VR 头显里点面板** | ❌ 世界空间面板需要 XR 射线交互（`TrackedDeviceGraphicRaycaster` + 手柄射线），当前只支持鼠标/键盘 |
| **VR 头显里打字** | ❌ 需要虚拟键盘或语音输入，当前只支持物理键盘 |
| 机器人三态（待机/思考/讲解）驱动 | ❌ 等 B 的模型做好再接 |

VR 那两项不阻塞本周门禁：桌面按 Play 能问能答，已经满足「完整 8 步 + AI 助教可用」的验收方式。
