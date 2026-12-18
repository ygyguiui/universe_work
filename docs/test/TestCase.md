# 测试用例表（30+ 条，C 线可执行范围）

> 依据 PRD v1.1 §11 验收标准、§10.4 C 线交付物；维护：C；最后执行：2026-12-18。
> 结果只写三类：✅ 通过（有本机输出/日志为证）｜⏸ 未执行（写清阻塞）｜❌ 失败（登记 Issues）。
> 复现命令默认在 `server/` 目录、解释器 `python`（本机 `E:/tools/Python/python.exe`）下执行。

## 汇总

| 类别 | 总数 | ✅ 通过 | ⏸ 未执行 | ❌ 失败 |
|---|---|---|---|---|
| API 契约 | 16 | 16 | 0 | 0 |
| 知识库 / 安全 | 4 | 4 | 0 | 0 |
| 缓存 / 并发 / 模型 | 5 | 5 | 0 | 0 |
| 评测 | 2 | 2 | 0 | 0 |
| 降级 / 断网 | 3 | 3 | 0 | 0 |
| 客户端（Unity 面板） | 4 | 0 | 4 | 0 |
| Android / 真机 | 5 | 2 | 3 | 0 |
| 文档 / 仓库门禁 | 3 | 3 | 0 | 0 |
| **合计** | **42** | **35** | **7** | **0** |

## 一、API 契约（`pytest -q` 37 passed，2026-12-18）

| 编号 | 关联 | 步骤 | 预期 | 结果 |
|---|---|---|---|---|
| TC-API-01 | FR-A-02 | `GET /` | 200；返回 `docs=/docs`、`health=/api/v1/health`、`mockMode` | ✅ 实测通过 |
| TC-API-02 | §11 | `GET /docs` | 200；Swagger 页面可打开 | ✅ 200 |
| TC-API-03 | §13.1 | `GET /openapi.json` | paths 含 ask / explain / finish / health | ✅ 通过 |
| TC-API-04 | §13.1 | `GET /api/v1/health`（mock） | 含 status/model/ollamaReachable/modelAvailable/warmedUp/avgLatencyMs/queueDepth/mockMode/promptVersion | ✅ 实测通过 |
| TC-API-05 | FR-A-02 | 对 stepIndex=1..8 各发一次 `/ask` | 全部 200、answer 非空、fallback=false | ✅ 8/8 |
| TC-API-06 | FR-34 | `/ask` 回答长度 | ≤ 60 字 | ✅ 通过 |
| TC-API-07 | — | 同参数连问两次 `/ask` | 答案一致（确定性） | ✅ 通过 |
| TC-API-08 | FR-36 | `/explain` 正常请求 | 200；含 explanation、cause | ✅ 实测通过 |
| TC-API-09 | §13.1 | `/explain` 缺 partId | 422 validation_error | ✅ 通过 |
| TC-API-10 | TC-30 | `/explain` stepIndex=0 / 9 | 均 422 | ✅ 通过 |
| TC-API-11 | TC-30 | `/ask` stepIndex=9 | 422 | ✅ 通过（`tools/tc30_contract.py`） |
| TC-API-12 | §13.1 | `/ask` 缺 sessionId | 422 | ✅ 通过 |
| TC-API-13 | FR-37 | `/session/finish` 正常请求 | 200；comment 非空；tips 1~2 条 | ✅ 通过 |
| TC-API-14 | 校验 | `/session/finish` score=101 | 422 | ✅ 通过 |
| TC-API-15 | FR-37 | `/session/finish` errors=[] | 200；有 comment 与 tips 列表 | ✅ 通过 |
| TC-API-16 | — | 未知路由 `/api/v1/not-a-route` | 404 | ✅ 通过 |

## 二、知识库 / 安全

| 编号 | 关联 | 步骤 | 预期 | 结果 |
|---|---|---|---|---|
| TC-KB-01 | §9.3 | 统计 `knowledge/*.json` | steps=8、errors=33、faq=11（共 52 条 ≥ PRD 38 条） | ✅ 通过 |
| TC-KB-02 | TC-30 / G-2 | `python tools/tc30_contract.py` | 7/7（步骤编号 1–8、越界 422） | ✅ 7/7（2026-12-18 复跑） |
| TC-KB-03 | R10 | `pytest -q tests/test_guard.py` | 危险断言「插反不会烧主板」被拦截降级；正例不误杀 | ✅ 6/6 |
| TC-KB-04 | TC-34 | `fallback_zh.json` 与 `steps.json` 逐字 + sha 校验 | 8/8 一致（`tools/doctor.py`） | ✅ 通过 |

## 三、缓存 / 并发 / 模型接入

| 编号 | 关联 | 步骤 | 预期 | 结果 |
|---|---|---|---|---|
| TC-CACHE-01 | §9.4 | 同问题连问两次（真实模型） | 第 2 次 `source=cache`、`latencyMs=0` | ✅ 2026-12-14 实测（见测试报告 §2.2） |
| TC-CACHE-02 | §11 降级 | 5 个不同问题并发，采样 `/health.queueDepth` | 全部 200；峰值 queueDepth≈3（串行，不并发打爆显存） | ✅ 2026-12-14 实测（§2.3） |
| TC-OLLAMA-01 | FR-A-01 | 三业务端点走真实 `qwen3:8b` | `source=ai`、0.46–0.90 s（热态） | ✅ 2026-12-14 实测（§2.1） |
| TC-OLLAMA-02 | R9 | 起服务后查 `/health` | `warmedUp=true`、`ollamaReachable=true` | ✅ 2026-12-14 实测 |
| TC-OLLAMA-03 | D-01 | 请求体显式 `think:false` | 不出现「空答案→全站 fallback」回归 | ✅ 单测覆盖（`tests/`） |

## 四、评测

| 编号 | 关联 | 步骤 | 预期 | 结果 |
|---|---|---|---|---|
| TC-EVAL-01 | §9.5 / TC-37 | `python tools/eval.py --out eval_report.md` | 24 题（≥20）可用率 ≥85% | ✅ 22/24 = 91.7%（2 题判据争议已如实记录，不刷分） |
| TC-EVAL-02 | §11 | 评测集 5 条越界问题 | 礼貌拒答 | ✅ 通过（见 `server/eval_report.md`） |

## 五、降级 / 断网（TC-40）

| 编号 | 关联 | 步骤 | 预期 | 结果 |
|---|---|---|---|---|
| TC-DEG-01 | FR-38 | `python tools/drill_offline.py`：后端端口关闭 | 快速判定离线（≤3 s），切本地兜底 | ✅ 2.06 s 判定 refused |
| TC-DEG-02 | FR-38 | 同上：后端连得上但卡死 5 s | 客户端 3 s 预算触发超时，不无限等待 | ✅ 3.04 s 触发 timeout |
| TC-DEG-03 | §11 | 本地兜底话术覆盖 | 8 步齐全、文字非空 | ✅ 8/8 |

> 详见 `docs/test/断网演练-TC40.md`。边界说明：本演练在 HTTP 边界模拟客户端行为（等价于 `AIChatClient` 的超时+切兜底逻辑），Unity 面板内的实机断网点击仍待执行（见 TC-CLI-03）。

## 六、客户端（Unity 面板，Scripts/Assistant）

| 编号 | 关联 | 步骤 | 预期 | 结果 |
|---|---|---|---|---|
| TC-CLI-01 | FR-30/32 | Unity 打开工程 → 菜单 `BuildItVR → 创建 AI 助教面板` → Play 输入问题 | 面板正常出字、控制台 0 Error | ⏸ 未执行：`c/server` 分支未包含 A 的最新工程/场景，需在合并后的工程里点一次 Play |
| TC-CLI-02 | FR-34/35 | 静态审查 `AssistantPanel.cs` | 打字机、思考中省略号、来源着色、离线状态行、答案滚动齐备 | ✅ 代码审查通过（未实跑） |
| TC-CLI-03 | FR-38 / TC-40 | Unity 内停后端后提问 | 不弹窗、琥珀色兜底、状态行显示离线 | ⏸ 未执行（同上，需合并工程后 Play） |
| TC-CLI-04 | §11 | 客户端连点提问 1.5 s 去重 + 服务端单飞 | 不产生并发请求 | ⏸ 客户端侧未实测；服务端单飞已实测（TC-CACHE-02） |

## 七、Android / 真机（PRD §8.3 / §11）

| 编号 | 关联 | 步骤 | 预期 | 结果 |
|---|---|---|---|---|
| TC-AND-01 | §8.3 | 读 `ProjectSettings.asset` | ARM64=2、IL2CPP、API 29、明文 HTTP 允许、包名已设 | ✅ 静态核验通过（`uw-main-lfs` 工程） |
| TC-AND-02 | C-7 | `scripts\build_apk.bat` | 产出 `dist/android/BuildItVR.apk`，0 error | ⏸ 阻塞：本机 Unity 未装 Android Build Support 模块（仅 WebGL/Windows） |
| TC-AND-03 | §11 | 真机安装：冷启动 ≤15 s、72fps≥90%、20 分钟不崩 | 达标 | ⏸ 阻塞：无 PICO 真机 / 无 APK |
| TC-AND-04 | §8.2 | `scripts\adb_reverse.bat` | 建立 `tcp:8000` 反向转发并打印 health | ⏸ 阻塞：本机无 adb、无已授权设备 |
| TC-AND-05 | §8.2 | 客户端 `ServerConfig` 默认 `http://127.0.0.1:8000`、设置页可改 | 现场可改地址无需重打包 | ✅ 代码审查通过（`ServerConfig.cs`） |

## 八、文档 / 仓库门禁

| 编号 | 关联 | 步骤 | 预期 | 结果 |
|---|---|---|---|---|
| TC-DOC-01 | §10.4 C-2 | 打开 `/docs` 与 `docs/api/README.md` | 契约字段一致、curl 可跑 | ✅ 通过 |
| TC-DOC-02 | 铁律 5 | `python tools/check_meta.py ../client/Assets` | 缺失 0、孤立 0 | ✅ 通过（补齐 10 个缺失 .meta 后） |
| TC-DOC-03 | G-1 / TC-44 | `python tools/check_no_http.py ../client/Assets/_Project` | 0 处非回环 `http://` | ✅ 通过 |

## 九、一键复现命令

```bat
cd server
python -m pytest -q                      :: 37 passed
python tools\tc30_contract.py            :: 7/7（需 8000 端口有服务）
python tools\drill_offline.py            :: TC-40 3/3
python tools\check_meta.py ..\client\Assets
python tools\check_no_http.py ..\client\Assets\_Project
check-env.bat                            :: 环境自检
```
