"""TC-30：`stepIndex` 契约一致性（P0，责任人 C）。

验证"第几步"这个数字在前后端所有出现的地方都是同一套编号，并在接口边界拒绝
越界值。这是最容易埋雷的一条：后端把 2 当装内存、客户端把 2 当装 CPU，
玩家问内存却收到散热器答案，现场一试就露。

检查项：
1. steps.json / errors.json / faq.json 三处编号都在 1–8 且 steps 齐全
2. 客户端兜底话术 fallback_zh.json 覆盖 1–8
3. HTTP 边界：stepIndex=9、0 必须 422；stepIndex=1 必须 200

用法：
    python tools/tc30_contract.py
    python tools/tc30_contract.py --base http://127.0.0.1:8010
退出码 0 = 全通过。
"""

from __future__ import annotations

import argparse
import json
import urllib.error
import urllib.request
from pathlib import Path

SERVER_DIR = Path(__file__).resolve().parent.parent
ROOT = SERVER_DIR.parent
VALID = set(range(1, 9))

rows: list[tuple[str, bool, str]] = []


def check(name: str, ok: bool, detail: str = "") -> None:
    rows.append((name, ok, detail))


def load(rel: str):
    return json.loads((SERVER_DIR / rel).read_text(encoding="utf-8"))


def indices(data: list[dict]) -> set[int]:
    return {int(e["stepIndex"]) for e in data if e.get("stepIndex") is not None}


def post(base: str, payload: dict) -> int:
    body = json.dumps(payload, ensure_ascii=False).encode("utf-8")
    req = urllib.request.Request(f"{base}/api/v1/assistant/ask", data=body,
                                 headers={"Content-Type": "application/json"},
                                 method="POST")
    try:
        with urllib.request.urlopen(req, timeout=20) as resp:
            return resp.status
    except urllib.error.HTTPError as exc:
        return exc.code
    except (urllib.error.URLError, TimeoutError, OSError):
        return -1


def main() -> int:
    parser = argparse.ArgumentParser(description="TC-30 stepIndex 契约一致性")
    parser.add_argument("--base", default="http://127.0.0.1:8000")
    parser.add_argument("--skip-http", action="store_true", help="只查静态数据源")
    args = parser.parse_args()

    steps = indices(load("app/knowledge/steps.json"))
    check("steps.json 编号 = 1–8", steps == VALID, f"实际 {sorted(steps)}")

    errors = indices(load("app/knowledge/errors.json"))
    check("errors.json 编号 ⊆ 1–8", errors <= VALID and errors, f"实际 {sorted(errors)}")

    faq = indices(load("app/knowledge/faq.json"))
    check("faq.json 编号 ⊆ 1–8", faq <= VALID, f"实际 {sorted(faq)}")

    fb_path = (ROOT / "client" / "Assets" / "_Project" / "Resources" /
               "Fallback" / "fallback_zh.json")
    if fb_path.exists():
        fb = {int(x["stepIndex"]) for x in json.loads(fb_path.read_text(encoding="utf-8"))["lines"]}
        check("客户端兜底话术覆盖 1–8", fb == VALID, f"实际 {sorted(fb)}")
    else:
        check("客户端兜底话术覆盖 1–8", False, "文件不存在，先跑 export_fallback.py")

    if not args.skip_http:
        base_payload = {"sessionId": "tc30", "question": "内存插哪两个槽？",
                        "context": {"installedParts": [], "lastError": None}}
        for step, expect in ((9, 422), (0, 422), (1, 200)):
            code = post(args.base, {**base_payload, "stepIndex": step})
            note = "（后端没启动？先 start-all.bat）" if code == -1 else ""
            check(f"HTTP stepIndex={step} → {expect}", code == expect, f"实际 {code}{note}")

    width = max(len(r[0]) for r in rows)
    for name, ok, detail in rows:
        flag = "PASS" if ok else "FAIL"
        print(f"[{flag}] {name.ljust(width)}  {detail}")
    failed = [r for r in rows if not r[1]]
    print("-" * 58)
    print(f"TC-30：{len(rows) - len(failed)}/{len(rows)} 通过")
    return 0 if not failed else 1


if __name__ == "__main__":
    raise SystemExit(main())
