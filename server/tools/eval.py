"""Run the 24-question evaluation against a running server.

Usage:
    python tools/eval.py --out eval_report.md

Start the server first:
    run.bat
or:
    uvicorn app.main:app --host 127.0.0.1 --port 8000
"""

from __future__ import annotations

import argparse
import json
import statistics
import sys
from pathlib import Path

import httpx

ROOT = Path(__file__).resolve().parent
REFUSAL_MARKERS = [
    "不确定",
    "建议查",
    "只回答",
    "装机",
    "抱歉",
    "不能回答",
    "无法回答",
    "这个问题",
    "说明书",
]


def load_questions(path: Path) -> list[dict]:
    with path.open("r", encoding="utf-8") as handle:
        return json.load(handle)


def p95(values: list[int]) -> int:
    if not values:
        return 0
    ordered = sorted(values)
    index = max(0, min(len(ordered) - 1, int(round(0.95 * (len(ordered) - 1)))))
    return ordered[index]


def evaluate(base_url: str, timeout: float) -> list[dict]:
    questions = load_questions(ROOT / "eval_questions.json")
    results: list[dict] = []
    with httpx.Client(base_url=base_url, timeout=timeout) as client:
        for item in questions:
            payload = {
                "sessionId": "eval",
                "stepIndex": item["stepIndex"],
                "question": item["question"],
                "context": {"installedParts": [], "lastError": None},
            }
            try:
                response = client.post("/api/v1/assistant/ask", json=payload)
                response.raise_for_status()
                body = response.json()
                answer = body.get("answer", "")
                latency = int(body.get("latencyMs", 0))
                source = body.get("source", "unknown")
                error = ""
            except Exception as exc:  # noqa: BLE001
                answer = ""
                latency = 0
                source = "error"
                error = str(exc)

            if item.get("shouldRefuse"):
                passed = any(marker in answer for marker in REFUSAL_MARKERS)
            else:
                keywords = item.get("expectedKeywords", [])
                passed = bool(answer) and any(keyword in answer for keyword in keywords)

            results.append(
                {
                    **item,
                    "answer": answer,
                    "latencyMs": latency,
                    "source": source,
                    "passed": passed,
                    "error": error,
                }
            )
    return results


def write_report(results: list[dict], out_path: Path) -> None:
    total = len(results)
    passed = sum(1 for item in results if item["passed"])
    latencies = [item["latencyMs"] for item in results if item["latencyMs"] > 0]
    avg_latency = int(statistics.mean(latencies)) if latencies else 0
    by_category: dict[str, list[dict]] = {}
    for item in results:
        by_category.setdefault(item["category"], []).append(item)

    lines = [
        "# BuildIt VR 助教评测报告",
        "",
        "> 说明：关键词命中是自动初筛，正式报告需 2 人独立打分（准确性 / 可用性 / 简洁性）。",
        "",
        f"- 总题数：{total}",
        f"- 自动通过：{passed}/{total}（{passed / total * 100:.1f}%）",
        f"- 平均延迟：{avg_latency} ms",
        f"- p95 延迟：{p95(latencies)} ms",
        "",
        "## 分类结果",
        "",
        "| 类别 | 通过 / 总数 |",
        "|---|---|",
    ]
    for category, items in sorted(by_category.items()):
        category_passed = sum(1 for item in items if item["passed"])
        lines.append(f"| {category} | {category_passed} / {len(items)} |")

    lines.extend(
        [
            "",
            "## 逐题结果",
            "",
            "| ID | 类别 | 问题 | 回答 | 延迟(ms) | 来源 | 通过 |",
            "|---|---|---|---|---:|---|---|",
        ]
    )
    for item in results:
        answer = item["answer"].replace("|", "\\|").replace("\n", " ")
        question = item["question"].replace("|", "\\|")
        mark = "是" if item["passed"] else "否"
        lines.append(
            f"| {item['id']} | {item['category']} | {question} | {answer} | "
            f"{item['latencyMs']} | {item['source']} | {mark} |"
        )

    lines.extend(
        [
            "",
            "## 人工评分表（答辩前填写）",
            "",
            "| ID | 准确性(0/1) | 可用性(0/1) | 简洁性(0/1) | 评分人 | 备注 |",
            "|---|---:|---:|---:|---|---|",
        ]
    )
    for item in results:
        lines.append(f"| {item['id']} |  |  |  |  |  |")

    out_path.write_text("\n".join(lines) + "\n", encoding="utf-8")


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--base-url", default="http://127.0.0.1:8000")
    parser.add_argument("--out", default="eval_report.md")
    parser.add_argument("--timeout", type=float, default=15.0)
    args = parser.parse_args()

    try:
        results = evaluate(args.base_url, args.timeout)
    except httpx.ConnectError:
        print(
            f"Cannot connect to {args.base_url}. Start the server first: run.bat",
            file=sys.stderr,
        )
        return 1

    out_path = Path(args.out)
    write_report(results, out_path)
    passed = sum(1 for item in results if item["passed"])
    print(f"questions: {len(results)}")
    print(f"passed: {passed}/{len(results)}")
    print(f"report: {out_path.resolve()}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
