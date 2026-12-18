# 测试报告 v2（后端 / AI 助教 / 集成发布）

- 被测对象：`server/`（FastAPI + Ollama 代理 + 知识库 + 评测集）、`scripts/`（发布联调）、`client/Assets/_Project/Scripts/{Assistant,Net}`（静态审查）
- 执行人：C
- 执行时间：2026-12-14（v1.1）→ **2026-12-18 复测与补充（v2）**
- 环境：Windows 11，Python 3.13（`E:/tools/Python/python.exe`），Ollama 0.34.3 + `qwen3:8b`（12/14 实测数据），后端 `127.0.0.1:8000`，Mock 模式验证 `MOCK_MODE=true`
- 用例清单：`docs/test/TestCase.md`（42 条）；本报告是汇总，逐条明细看用例表

---

## 1. 结论（2026-12-18）

| 层次 | 范围 | 结果 |
|---|---|---|
| L1 单元/契约测试 | `pytest -q` | ✅ **37 / 37 通过**（19.7 s；12/14 为 25 条，12/18 新增 12 条验收用例） |
| L2 集成（Mock 实测） | 4 端点 + `/docs` + `/openapi.json` + 404 | ✅ 全部符合契约（`source=mock`、0 ms） |
| L3 契约 TC-30 | `stepIndex` 1–8、越界 422 | ✅ **7 / 7**（12/18 复跑） |
| L7 内容一致 TC-34 | 兜底话术 8/8 逐字 + sha | ✅ 通过（`tools/doctor.py`） |
| TC-40 断网/降级 | 后端未启动 / 卡死 / 本地兜底 | ✅ **3 / 3**（新增 `tools/drill_offline.py`） |
| 门禁 | `.meta` 配对、明文 `http://` 扫描 | ✅ 缺失 0 / 0 处 |
| L7 评测 TC-37 | 24 题自动评测 | ✅ **22 / 24 = 91.7%**（2 题判据争议如实保留） |
| 仓库构建 | Unity WebGL 打包（附加演示） | ✅ 构建成功（53 MB，`result=Succeeded errors=0`），已部署 GitHub Pages |
| Android / 真机 | APK 构建与真机验收 | ⏸ **阻塞**：本机 Unity 缺 Android Build Support 模块、无 adb、无 PICO 设备 |
| 客户端 Play | 面板实机点击 | ⏸ **未执行**：`c/server` 未含 A/B 最新工程，待合并后 Play 一次 |

**准出判断**：C 线后端/AI/评测/降级/文档/发布脚本全部就绪且有可复跑证据；剩余 2 类未执行项均依赖外部条件（Android 模块、真机、A/B 合入 main），不计为通过，已登记 Issues（D-14/D-16/D-17）。

---

## 2. 实测数据

### 2.1 真实模型三端点（2026-12-14，MOCK_MODE=false，`qwen3:8b`）

| 端点 | HTTP | `source` | `fallback` | `latencyMs` | 内容抽样 |
|---|---|---|---|---|---|
| `/api/v1/assistant/ask` | 200 | `ai` | false | 899 | 「铜柱不够会导致主板变形或接口错位，先对准 IO 挡板和后窗再落。」 |
| `/api/v1/assistant/explain` | 200 | `ai` | false | 802 | 「你提前按压了 CPU 压杆。先检查四边是否齐平，再轻轻下压。」 |
| `/api/v1/session/finish` | 200 | `ai` | false | 573 | 「装机过程很流畅，时间控制得当。」+ 1 条改进建议 |

> 热态 0.46–0.90 s，远低于 3 s 体验预算（冷启动 6 s 由 `warmup` 与 `keep_alive=30m` 兜住）。

### 2.2 Mock 模式实测（2026-12-18，`MOCK_MODE=true`，`127.0.0.1:8000`）

```text
GET  /api/v1/health  → {"status":"ok","model":"mock","ollamaReachable":false,"modelAvailable":false,
                        "warmedUp":true,"avgLatencyMs":0,"queueDepth":0,"mockMode":true,"promptVersion":"v1.3"}
GET  /               → {"name":"BuildIt VR Assistant API","version":"1.2.0","docs":"/docs","health":"/api/v1/health","mockMode":true}
GET  /docs           → 200
POST /assistant/ask  → {"answer":"...","source":"mock","fallback":false,"latencyMs":0,"model":"mock","promptVersion":"v1.3"}
POST /assistant/explain → {"explanation":"CPU 的三角标记没有对准插槽左下角……","cause":"...","source":"mock",...}
POST /session/finish → {"comment":"整体顺利，卡壳都在对准上；下次先看方向再下手。","tips":["..."],"source":"mock",...}
```

### 2.3 缓存与单飞（2026-12-14）

| 场景 | 观测 |
|---|---|
| 同一问题连问两次 | 第 1 次 `ai` 6024 ms（含冷启动）→ 第 2 次 `cache` **0 ms** |
| 5 个不同问题并发 | 全部 200、`source=ai`；`queueDepth` 峰值 3（1 在用 + 3 排队），墙钟 4974 ms < Σlatency 9816 ms，串行闸门生效、不 OOM |

### 2.4 TC-40 断网 / 降级演练（2026-12-18）

```text
[PASS] 后端未启动 → refused，2.057s 内判定离线
[PASS] 后端卡死 → timeout，3.038s 触发 3s 预算
[PASS] 本地兜底话术覆盖步骤 [1, 2, 3, 4, 5, 6, 7, 8]（共 8 条）
TC-40 后端侧演练：通过（3/3）
```

### 2.5 契约与门禁

```text
TC-30 契约（tools/tc30_contract.py）：
[PASS] steps.json 1–8 · errors.json ⊆ 1–8 · faq.json ⊆ 1–8 · 客户端兜底覆盖 1–8
[PASS] HTTP stepIndex=9→422 · 0→422 · 1→200
TC-30：7/7 通过

.meta 配对：缺失 0，孤立 0（补了 10 个 .meta）
明文地址扫描：0 处（仅 127.0.0.1 回环，已放行）
```

### 2.6 评测与录制（2026-12-14）

- 24 题自动评测：18/24 →（修复 FAQ 检索后）22/24 = 91.7%；余 q12/q17 为判据关键词覆盖不足、人工复核答案实质正确，**未修改判据刷分**（D-07）。
- 8 步问答录制 16 条：`source=ai` 15/16，唯一 fallback 是安全拦截主动降级（D-12）；耗时 min 469 / 中位 664 / max 6683 ms。
- 产物：`server/eval_report.md`、`docs/test/8步问答录制-1214.md/.json`。

### 2.7 WebGL 构建与部署（2026-12-18，附加演示）

| 项 | 结果 |
|---|---|
| 构建命令 | `Unity.exe -batchmode -quit -buildTarget WebGL -executeMethod BuildWebGL.Build` |
| 结果 | `result=Succeeded errors=0 warnings=0 size=53233404`（≈51 MB） |
| 产物 | `uw-main-lfs/dist/webgl/`（index.html、Build/*.unityweb、TemplateData） |
| 部署 | GitHub Pages：<https://cjleiao5.github.io/universe-work-webgl/>（`GET /` 200、`wasm.unityweb` 200） |
| 说明 | 仅作演示通道，PRD 主线为 PICO APK；打包时已修 `NODE_OPTIONS` 污染与 `Untitled-1.cpp` 编译错误 |

---

## 3. 缺陷记录

更新与关闭情况见 `docs/test/Issues.md`（含 D-01 ~ D-17）。当前 S1/S2 未关闭项：**无**（D-06 需重建 Docker 镜像属发布动作，非代码缺陷；D-15/D-16/D-17 为契约/环境/集成类待办）。

## 4. 复现命令

```bat
cd server
python -m pytest -q
python tools\tc30_contract.py
python tools\drill_offline.py --timeout 3 --json-out ..\docs\test\TC40_result.json
python tools\check_meta.py ..\client\Assets
python tools\check_no_http.py ..\client\Assets\_Project
python tools\eval.py --out eval_report.md --timeout 20   :: 需 Ollama 已启动
```

## 5. 未执行项（不虚报）

| 用例 | 阻塞原因 | 补测条件 |
|---|---|---|
| TC-CLI-01/03/04 客户端 Play | `c/server` 分支未含 A/B 最新场景与资源，Unity 内无法直接点 Play | 合并 main 后，按 `AssistantPanelBuilder` 菜单生成面板试一次 |
| TC-AND-02 APK 构建 | 本机 Unity 2022.3.62f3c1 只有 WebGL/Windows 模块，缺 Android Build Support | Unity Hub 给该版本添加 Android 模块后跑 `scripts\build_apk.bat` |
| TC-AND-03 真机验收 | 无 PICO Neo3、无 APK | 有设备后按 §11 逐条测 |
| TC-AND-04 adb reverse | 无 adb、无已授权设备 | 安装 Platform-Tools 后跑 `scripts\adb_reverse.bat` |
| 5 人试玩 / 人工 2 人评分 | 需真人 | 12/19 与 12/26 前完成（`docs/测试报告.md` 附表） |
| 演示视频 | 需屏幕录制，本环境无法采集面板画面 | 按 `docs/演示脚本.md` 录 3 分钟 |

> 报告里没有"看起来通过"这一档；没跑就是没跑，写清原因与补测条件。
