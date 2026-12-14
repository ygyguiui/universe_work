"""8 步真实问答录制（C 线 / TC-37 人工评分素材）。

对 8 个装配步骤各问一个「玩家真实口吻」的问题，再对每步一个真实
(errorType, partId) 组合调用 /explain，把答案原文、来源、耗时落成 markdown。

用途：
  1. 12/19 的人工评分表直接在这一份上打分（两人独立打分，不用现场编题）。
  2. 答辩「实测数据」页的原始记录：谁都能拿这份文件核对我没说谎。
  3. 知识库回归的肉眼复核 —— 自动评测只看关键词，人看的是「这答案敢不敢照着装」。

用法（服务先起来：tools/start_all.py）：
    python tools/record_walkthrough.py
    python tools/record_walkthrough.py --base-url http://127.0.0.1:8000 --out ../docs/test/8步问答录制-1214.md

注意：本脚本只读接口，不写数据库、不改知识库。
"""

from __future__ import annotations

import argparse
import datetime as dt
import json
import sys
import urllib.error
import urllib.request
from pathlib import Path

HERE = Path(__file__).resolve().parent
SERVER_DIR = HERE.parent

# (stepIndex, 提问)。问题按「一个没装过机的人真会问出口的话」写，
# 不写「请解释 CPU 防呆设计」这种论文腔 —— 现场玩家不会这么说。
ASK_CASES: list[tuple[int, str]] = [
    (1, "CPU 三角怎么对？我怕插反了把针弄弯。"),
    (2, "两条内存插哪两个槽才是双通道？插错了会怎样？"),
    (3, "M.2 固态我斜着插进去按不平，螺丝也对不上孔，是不是坏了？"),
    (4, "硅脂要涂多少？散热器四个扣具是随便拧还是有顺序？"),
    (5, "主板往机箱里放，铜柱孔对不上，能硬压进去吗？"),
    (6, "电源那个 CPU 供电是 8pin 还是 4+4？插反了会烧主板吗？"),
    (7, "显卡插上卡扣没响，按下去有点歪，开机不亮是显卡的问题吗？"),
    (8, "开机风扇转但屏幕没画面，主板亮了个黄灯，这是什么意思？"),
]

DISCLAIMER = (
    "> 本文件由 `server/tools/record_walkthrough.py` 自动生成，答案原文来自本机 "
    "`{model}` 真实推理（非 mock、非兜底）。重跑命令见文件末尾。\n"
)


def post(url: str, payload: dict, timeout: float = 90.0) -> dict:
    body = json.dumps(payload, ensure_ascii=False).encode("utf-8")
    req = urllib.request.Request(
        url, data=body, headers={"Content-Type": "application/json"}, method="POST"
    )
    with urllib.request.urlopen(req, timeout=timeout) as resp:
        return json.loads(resp.read().decode("utf-8"))


def load_explain_cases() -> list[dict]:
    """每个步骤取 errors.json 里的第一条真实错误，作为 /explain 的输入。"""
    raw = json.loads((SERVER_DIR / "app" / "knowledge" / "errors.json").read_text(encoding="utf-8"))
    items = raw if isinstance(raw, list) else list(raw.values())[0]
    picked: dict[int, dict] = {}
    for it in items:
        idx = it["stepIndex"]
        if idx not in picked:
            picked[idx] = it
    return [picked[k] for k in sorted(picked)]


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--base-url", default="http://127.0.0.1:8000")
    ap.add_argument("--out", default=str(HERE.parent.parent / "docs" / "test" / "8步问答录制-1214.md"))
    ap.add_argument("--session", default="rec-1214")
    args = ap.parse_args()

    base = args.base_url.rstrip("/")
    try:
        health = json.loads(urllib.request.urlopen(f"{base}/api/v1/health", timeout=10).read())
    except (urllib.error.URLError, OSError) as exc:
        print(f"[FAIL] 后端没起来：{base}（{exc}）\n       先跑 python tools/start_all.py")
        return 2
    print(f"[env] health={health.get('status')} model={health.get('model')} "
          f"ollama={health.get('ollamaReachable')} modelAvailable={health.get('modelAvailable')}")
    if not health.get("modelAvailable"):
        print("[WARN] 模型不可用，继续跑只会得到兜底话术，记录将标注 fallback。")

    rows: list[dict] = []
    total = len(ASK_CASES) + 8
    n = 0

    for step, question in ASK_CASES:
        n += 1
        print(f"[{n:02d}/{total}] ask  step{step}  {question}")
        r = post(f"{base}/api/v1/assistant/ask", {
            "sessionId": args.session, "stepIndex": step, "question": question,
            "context": {"installedParts": [], "lastError": None},
        })
        rows.append({"kind": "ask", "step": step, "input": question, **r})

    for case in load_explain_cases():
        n += 1
        step, etype, part = case["stepIndex"], case["errorType"], case["partId"]
        print(f"[{n:02d}/{total}] explain step{step} {etype}/{part}")
        r = post(f"{base}/api/v1/assistant/explain", {
            "sessionId": args.session, "stepIndex": step, "errorType": etype, "partId": part,
        })
        rows.append({"kind": "explain", "step": step, "input": f"{etype} / {part}", **r})

    ai_n = sum(1 for r in rows if r["source"] == "ai")
    alts = [r["latencyMs"] for r in rows]
    model = rows[0].get("model", "unknown") if rows else "unknown"
    now = dt.datetime.now().strftime("%Y-%m-%d %H:%M")

    out = Path(args.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    lines: list[str] = []
    lines.append("# 8 步真实问答录制（2026-12-14）\n")
    lines.append(DISCLAIMER.format(model=model))
    lines.append(f"- 录制时间：{now}")
    lines.append(f"- 模型：`{model}`　后端：`{base}`　提示词版本：`{rows[0].get('promptVersion')}`")
    lines.append(f"- 共 {len(rows)} 条：`source=ai` {ai_n}/{len(rows)}，"
                 f"耗时 min {min(alts)} / 中位 {sorted(alts)[len(alts)//2]} / max {max(alts)} ms")
    lines.append("- 打分方式：见文末「人工评分表」；两人独立打分，不看彼此的分数。\n")

    lines.append("## 1 逐条记录\n")
    for i, r in enumerate(rows, 1):
        tag = "提问" if r["kind"] == "ask" else "错误解释"
        lines.append(f"### {i}. 第 {r['step']} 步 · {tag}\n")
        lines.append(f"**输入**：{r['input']}  ")
        lines.append(f"**来源**：`{r['source']}`　**耗时**：{r['latencyMs']} ms　"
                     f"**兜底**：{'是' if r['fallback'] else '否'}\n")
        if r["kind"] == "ask":
            lines.append(f"> {r['answer']}\n")
        else:
            lines.append(f"**解释**：{r['explanation']}\n")
            lines.append(f"**原因**：{r['cause']}\n")

    lines.append("## 2 人工评分表（TC-37 人工侧，2 人独立打分）\n")
    lines.append("评分口径 —— 每条只判一件事：**一个没装过机的人照着这句话做，会不会装错或弄坏东西？**\n")
    lines.append("| # | 步骤 | 可用(1) | 有错但可救(0.5) | 会装错/有危险(0) | 评语 |")
    lines.append("|---|---|---|---|---|---|")
    for i, r in enumerate(rows, 1):
        lines.append(f"| {i} | 第{r['step']}步 |  |  |  |  |")
    lines.append("")
    lines.append(f"合计：____ / {len(rows)}　　可用率 = 合计 ÷ {len(rows)}　　判据：≥85% 通过（准出线）\n")
    lines.append("| 评分人 | 日期 | 总分 | 可用率 | 签字 |")
    lines.append("|---|---|---|---|---|")
    lines.append("|  |  |  |  |  |")
    lines.append("|  |  |  |  |  |")
    lines.append("")
    lines.append("## 3 重跑方式\n")
    lines.append("```bash\ncd server\npython tools/start_all.py            # 起 Ollama + 后端\ndocker compose up --build            # ↑ 或用容器\npython tools/record_walkthrough.py   # 重录这一份\n```\n")
    lines.append("> 换了提示词 / 知识库，必须重录；否则这份表证明的是旧版本。\n")

    out.write_text("\n".join(lines), encoding="utf-8")
    (out.with_suffix(".json")).write_text(
        json.dumps(rows, ensure_ascii=False, indent=2), encoding="utf-8"
    )
    print(f"\n[done] {out}")
    print(f"[done] {out.with_suffix('.json')}")
    print(f"[stat] source=ai {ai_n}/{len(rows)}  latency min/med/max "
          f"{min(alts)}/{sorted(alts)[len(alts)//2]}/{max(alts)} ms")
    return 0 if ai_n == len(rows) else 1


if __name__ == "__main__":
    sys.exit(main())
