# AI 助教面板 · 联调说明

## 现状（先说清楚，别重复造轮子）

`client/Assets/_Project/Scripts/` 里**逻辑代码早就写好了**（12-01 提交 `7f31f81`）：

| 文件 | 作用 |
|---|---|
| `Net/ServerConfig.cs` | 后端地址、超时、重试、健康检查间隔 |
| `Net/ApiModels.cs` | 与后端 `models.py` 一一对应的请求/响应模型 |
| `Net/AIChatClient.cs` | 发请求：单飞、1.5s 去重、失败重试、健康巡检、断网本地兜底 |
| `Assistant/AssistantPanel.cs` | 面板控制器：输入、发送、显示答案与来源 |
| `Debug/AssistantDebugUI.cs` | IMGUI 调试面板（`BuildItVR → 创建联调测试物体`），只用来证明链路通 |
| `Debug/AssistantDebugSetup.cs` | 上面那个调试面板的一键创建菜单 |

**缺的只有一样：没有任何 Canvas / prefab，界面根本没摆出来。**

所以新增 `Scripts/Editor/AssistantPanelBuilder.cs`：一键搭界面 + 挂脚本 + 连引用 + 处理中文字体。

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

打开 `client` 工程 → 菜单 **BuildItVR → 创建 AI 助教面板（正式）**

会自动生成：
- Canvas（右下角面板：标题 / 状态 / 答案区 / 输入框 / 按钮）
- 挂上 `AIChatClient` + `AssistantPanel` 并连好所有私有引用
- 配置资产 `Assets/_Project/Settings/ServerConfig.asset`
- 中文字体 `Assets/_Project/Art/Fonts/SimHei.ttf`（复制自系统黑体，动态字体）
- 预制体 `Assets/_Project/Art/Assistant_UI.prefab`（交给 A 挂进主场景用）

先用菜单 **BuildItVR → 检查后端连接** 确认能连上。

### 3. 按 Play 试

输入「内存插哪两个槽？」，回车或点按钮。

- 正常：状态行显示「本地模型 · 900 ms」，答案出现
- 再问同句：显示「缓存 · 0 ms」
- 关掉后端再问：显示「本地兜底（离线）」，答案来自 `AIChatClient.LocalLines`

---

## A 的场景做好后怎么接

只要一行。让 A 的 8 步状态机在步骤变化时调用：

```csharp
FindObjectOfType<BuildItVR.Assistant.AssistantPanel>().SetStep(当前第几步);
```

`SetStep` 内部会 `Mathf.Clamp(stepIndex, 1, 8)`，并清空上一步的旧答案。

`stepIndex` 1~8 的含义必须和后端 `steps.json` 完全一致（文档 TC-30）：

| 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 |
|---|---|---|---|---|---|---|---|
| CPU 安装 | 内存 | M.2 SSD | 散热器 | 主板入箱 | 电源供电 | 显卡 | 开机自检 POST |

---

## 已知缺口

| 项 | 状态 |
|---|---|
| 面板 UI | ✅ 本次补齐 |
| 中文字体 | ✅ 本次补齐（SimHei 动态字体） |
| 打字机效果 | ❌ `AssistantPanel` 是直接赋值 `answerText.text`，没有逐字动画（文档 DEL-C-06 要求） |
| 离线角标 | ⚠️ 有状态文字（在线/兜底），但没有常驻色块角标 |
| VR 手柄输入法 | ❌ 当前只支持键盘输入，桌面模式可用 |
| 机器人三态驱动 | ❌ 未接（B 的模型还没做） |

以上四项都在「W2 助手面板」范围里，等 UI 能跑通后再补，一次改一项、改完跑一遍。
