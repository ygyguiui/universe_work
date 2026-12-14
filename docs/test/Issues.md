# 缺陷记录（Issues）

> 字段按《实施文档》§9.4：编号 / 等级 / 复现步骤 / 环境 / 责任人 / 状态 / 关联 FR·TC / 修复 commit。
> 准出条件：S1、S2 全部关闭；P0 用例 100% 通过。
> 维护：C。更新 2026-12-14。

| 编号 | 等级 | 现象与复现步骤 | 环境 | 责任人 | 状态 | 关联 | 修复 |
|---|---|---|---|---|---|---|---|
| D-01 | S1 | 起服务后 POST `/api/v1/assistant/ask`，返回 200、答案正常、`latencyMs≈6 s`，但 `source=fallback`。含义：模型被调用却判「空答案」，由知识库顶替 | Win + qwen3:8b | C | ✅ 关闭 | FR-A-02 / TC-35 | `4a7406a` 请求体加 `think:false` |
| D-02 | S1 | 问「硅脂要涂多少」，回答「涂满 CPU 表面」；问「M.2 螺丝找不到」，回答「先找到小螺丝」。追查：`retrieve()` 只检索 errors/steps，从未检索 `faq.json` | 同上 | C | ✅ 关闭 | FR-A-03 / TC-37 | `9021e13` FAQ 纳入检索 + 打分需词面重合 |
| D-03 | S2 | 断网启动客户端，兜底话术与后端 `steps.json` 逐条比对 **0/8 一致** | Unity Editor | C | ✅ 关闭 | DEL-C-08 / TC-34 | `5167698` 改为单一数据源导出 |
| D-04 | S2 | 组员按 `.env.example` 起服务：默认模型名 `qwen2.5:7b-instruct` 与实际 `qwen3:8b` 不符；`OLLAMA_TIMEOUT_ASK=3.0` 撑不过冷启动 → 静默降级 | 全新 clone | C | ✅ 关闭 | FR-A-01 | 统一默认值 15 s / 256 tokens，注释写明「3 s 是客户端预算」 |
| D-05 | 环境 | `ollama serve` 后 `ollama list` 空、疑似重新下载 5 GB。原因：机器级 `OLLAMA_MODELS=D:\ollama_model\.ollama`（265 MB 残留，manifest 为空）；真模型在 `D:\ollama_model`（4.9 GB） | Win 11 | 用户 + C | 🟡 已加防护 | — | `doctor.py` / `start_all.py` 校验 manifest 并回落；建议 `setx OLLAMA_MODELS "D:\ollama_model"` |
| D-06 | S2 | 拉镜像直接跑，回答仍是修复前的降级版本。原因：`buildit-assistant:test` 构建于修复前 | Docker Desktop | C | ⬜ 待修 | TC-31 相关 | `docker compose up --build` 重建（W3） |
| D-07 | S3 | 评测 q12「散热器只扣一边」、q17「4+4 与 8pin」自动判 FAIL，但答案实质正确，仅关键词未覆盖 | — | C | 🟡 保留 | TC-37 | 不调判据刷分；由 2 人人工评分表覆盖 |
| D-08 | **S1** | 用 Unity 打开 `client` 直接卡在包解析：`Packages/manifest.json` 与 `packages-lock.json` 引用了本地包 `com.coplaydev.unity-mcp`，路径 `file:D:/universe/unity_project/unity-mcp-beta/MCPForUnity` 在本机不存在。**任何组员 clone 后都打不开工程** | 本机 / 任何新 clone | C | ✅ 关闭 | 构建包门禁 | 「12/14 收尾提交」 移除该条目 + 清掉随之孤儿的 newtonsoft-json |
| D-09 | S2 | `python tools/start_all.py` 必崩：`ModuleNotFoundError: No module named 'app'`。原因是从 `tools/` 调用时 `sys.path[0]=tools/`，`uvicorn.run("app.main:app")` 找不到包；另外脚本用 `sys.executable`，若首个 python 没装依赖会直接退 | 全新机器 | C | ✅ 关闭 | 一键启动门禁（12/17） | 「12/14 收尾提交」 改为子进程 `py -m uvicorn` + `PYTHONPATH=server/` + 多解释器依赖探测回落 |
| D-10 | **S1** | Ollama 进程活着（`/api/tags` 返回 200、`ollama list` 有 qwen3:8b），但每次推理都 500：`llama-server process has terminated: exit status 5`。后果是 `/ask` 全部 `source=fallback`、耗时整齐地 296–301 ms，面板一片琥珀色，**没人知道真模型其实没在工作** | Win + qwen3:8b | C | ✅ 关闭 | FR-A-01 | 「12/14 收尾提交」 启动脚本加「推理自检 probe」+ Ollama 输出落 `logs/ollama.log`（原来开新控制台，红字一闪而过）；恢复手段：结束所有 ollama.exe 重跑 |
| D-11 | **S1** | 问「扣具随便拧还是有顺序」，答「扣具随便拧」。追查：`entry_to_reference()` 只把 `title/goal/teachingPoint` 喂给模型，把 `keyActions` 里的「对角交替扣紧」丢了 | 同上 | C | ✅ 关闭 | FR-A-03 / TC-37 | 「12/14 收尾提交」 参考资料补「关键动作 / 判定标准」；提示词升 v1.3 加安全红线规则 8 |
| D-12 | **S1** | 问「CPU 供电插反会烧主板吗」，答「插反不会烧主板」。8b 模型顽固先验，提示词压不住，且这是**会让人真的烧硬件**的答案 | 同上 | C | ✅ 关闭（有兜底） | FR-A-02 / TC-37 | 「12/14 收尾提交」 新增 `app/services/guard.py` 后置拦截，命中危险断言即降级为知识库话术并标 `source=fallback`；6 条单测锁正反例 |
| D-13 | S3 | `/explain` 第 8 步 `missing_part/case` 的解释是「你漏装了机箱」—— 机箱是第 5 步的事，玩家会莫名其妙 | — | C | ✅ 关闭 | TC-30 | 「12/14 收尾提交」 该条 `cause` 改为「有零件没装到位，POST 按顺序检查时发现缺失」 |
| D-14 | 环境 | 本机只装了 Unity Hub，**没有 Editor**（工程要求 2022.3.62f3c1）；且全项目（`client`、A 的灰盒工程）都没有 OpenXR / XR Interaction Toolkit，只有内置 `com.unity.modules.xr` 空模块 → **头显演示目前不可行**，计划 §5 的「XR Device Simulator 降级」不成立 | 本机 | 用户 + C | ⬜ 待决策 | 构建包 / 答辩 | 需装 Editor；是否上 OpenXR 要 12/16 M2 定（见 `docs/计划执行版.md` §5） |

---

## 关闭记录

- **D-01**：修复后三端点均 `source=ai`，0.57–0.90 s（`docs/测试报告.md` §2.1）。
- **D-02**：修复后自动评测 18/24 → 22/24；「硅脂涂满」类危险幻觉消失。
- **D-03**：`export_fallback.py` 导出 + sha 校验，现 8/8 逐字一致，且 `doctor.py` 可随时复查漂移。
- **D-04**：默认值与示例文件一致，新机器照抄即用。
