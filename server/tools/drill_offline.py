"""TC-40 断网 / 降级演练（后端侧自动化版本）。

模拟 Unity 客户端 AIChatClient 的降级路径，回答三个问题：
  1. 后端彻底停掉（端口拒绝连接）时，客户端多久能判定不可用？
  2. 后端卡死（连得上但不回包）时，3 s 客户端预算是否真的触发超时？
  3. 降级后本地兜底话术是否覆盖 8 步、可直接顶上？

不依赖 pytest / httpx，只用标准库，任何一台装了 Python 的机器都能跑：

    python tools/drill_offline.py
    python tools/drill_offline.py --timeout 3 --json-out ../docs/test/TC40_result.json
"""

from __future__ import annotations

import argparse
import json
import socket
import threading
import time
import urllib.error
import urllib.request
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path

TOOLS_DIR = Path(__file__).resolve().parent
SERVER_DIR = TOOLS_DIR.parent
REPO_ROOT = SERVER_DIR.parent
FALLBACK_FILE = (
    REPO_ROOT
    / "client"
    / "Assets"
    / "_Project"
    / "Resources"
    / "Fallback"
    / "fallback_zh.json"
)

ASK_URL = "/api/v1/assistant/ask"


def closed_port() -> int:
    """找一个本机当前没人监听的端口，模拟“后端没起”。"""
    with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as sock:
        sock.bind(("127.0.0.1", 0))
        return int(sock.getsockname()[1])


class _HangingHandler(BaseHTTPRequestHandler):
    """连得上但 5 秒后才回包，模拟后端卡死 / 显存被占满。"""

    def do_POST(self):  # noqa: N802 - stdlib naming
        length = int(self.headers.get("Content-Length", "0"))
        if length:
            self.rfile.read(length)
        time.sleep(5.0)
        try:
            self.send_response(200)
            self.send_header("Content-Type", "application/json")
            self.end_headers()
            self.wfile.write(b'{"answer":"too late"}')
        except (BrokenPipeError, ConnectionResetError):
            pass

    def log_message(self, *args):  # silence default stderr logging
        pass


def post_ask(base_url: str, timeout: float) -> tuple[str, float, str]:
    """返回 (outcome, elapsed_sec, detail)。outcome ∈ ok / timeout / refused / http_error。"""
    payload = json.dumps(
        {
            "sessionId": "s_drill",
            "stepIndex": 1,
            "question": "主板怎么对准铜柱",
            "context": {"installedParts": [], "lastError": None},
        }
    ).encode("utf-8")
    request = urllib.request.Request(
        base_url + ASK_URL,
        data=payload,
        headers={"Content-Type": "application/json"},
        method="POST",
    )
    started = time.perf_counter()
    # 显式禁用系统代理：演练针对的是局域网直连，不能被 HTTP_PROXY 干扰
    opener = urllib.request.build_opener(urllib.request.ProxyHandler({}))
    try:
        with opener.open(request, timeout=timeout) as response:
            response.read()
        return "ok", time.perf_counter() - started, f"HTTP {response.status}"
    except urllib.error.URLError as exc:
        elapsed = time.perf_counter() - started
        reason = exc.reason
        if isinstance(reason, (TimeoutError, socket.timeout)):
            return "timeout", elapsed, "client timeout"
        return "refused", elapsed, str(reason)
    except (TimeoutError, socket.timeout) as exc:
        return "timeout", time.perf_counter() - started, str(exc)


def load_fallback() -> dict:
    data = json.loads(FALLBACK_FILE.read_text(encoding="utf-8"))
    return data


def fallback_coverage(table: dict) -> tuple[bool, list[int]]:
    """兼容 fallback_zh.json 的结构：{"lines": [{"stepIndex": n, "text": "..."}]}。"""
    for key in ("lines", "items", "steps"):
        items = table.get(key) if isinstance(table, dict) else None
        if isinstance(items, list):
            covered = sorted(int(item["stepIndex"]) for item in items)
            return {1, 2, 3, 4, 5, 6, 7, 8}.issubset(set(covered)), covered
        if isinstance(items, dict):
            covered = sorted(int(k) for k in items)
            return {1, 2, 3, 4, 5, 6, 7, 8}.issubset(set(covered)), covered
    return False, []


def main() -> int:
    parser = argparse.ArgumentParser(description="TC-40 断网 / 降级演练")
    parser.add_argument("--timeout", type=float, default=3.0, help="客户端预算（秒）")
    parser.add_argument("--json-out", default="", help="把结果写成 JSON 的路径")
    args = parser.parse_args()

    checks: list[dict] = []
    ok = True

    # 1) 后端未启动：端口拒绝连接
    port = closed_port()
    outcome, elapsed, detail = post_ask(f"http://127.0.0.1:{port}", args.timeout)
    passed = outcome in ("refused", "timeout") and elapsed < args.timeout + 0.5
    ok = ok and passed
    checks.append(
        {
            "case": "backend_down",
            "outcome": outcome,
            "elapsedSec": round(elapsed, 3),
            "passed": passed,
            "detail": detail,
        }
    )
    print(f"[{'PASS' if passed else 'FAIL'}] 后端未启动 → {outcome}，{elapsed:.3f}s 内判定离线")

    # 2) 后端卡死：3 s 预算必须生效（不能无限等）
    server = ThreadingHTTPServer(("127.0.0.1", 0), _HangingHandler)
    hang_port = server.server_address[1]
    thread = threading.Thread(target=server.serve_forever, daemon=True)
    thread.start()
    try:
        outcome, elapsed, detail = post_ask(f"http://127.0.0.1:{hang_port}", args.timeout)
    finally:
        server.shutdown()
        server.server_close()
    passed = outcome == "timeout" and (args.timeout - 0.2) <= elapsed <= args.timeout + 0.8
    ok = ok and passed
    checks.append(
        {
            "case": "backend_hang",
            "outcome": outcome,
            "elapsedSec": round(elapsed, 3),
            "passed": passed,
            "detail": detail,
        }
    )
    print(
        f"[{'PASS' if passed else 'FAIL'}] 后端卡死 → {outcome}，{elapsed:.3f}s 触发 {args.timeout:g}s 预算"
    )

    # 3) 本地兜底话术：8 步齐全，非空
    fallback_ok = False
    covered: list[int] = []
    line_count = 0
    if FALLBACK_FILE.exists():
        table = load_fallback()
        fallback_ok, covered = fallback_coverage(table)
        for key in ("lines", "items", "steps"):
            value = table.get(key) if isinstance(table, dict) else None
            if isinstance(value, (list, dict)):
                line_count = len(value)
                break
    passed = fallback_ok and line_count >= 8
    ok = ok and passed
    checks.append(
        {
            "case": "local_fallback_coverage",
            "outcome": "covered" if fallback_ok else "missing",
            "steps": covered,
            "lines": line_count,
            "passed": passed,
            "detail": str(FALLBACK_FILE),
        }
    )
    print(
        f"[{'PASS' if passed else 'FAIL'}] 本地兜底话术覆盖步骤 {covered}（共 {line_count} 条）"
    )

    print(f"\nTC-40 后端侧演练：{'通过' if ok else '未通过'}（{sum(c['passed'] for c in checks)}/{len(checks)}）")

    if args.json_out:
        out = Path(args.json_out)
        out.parent.mkdir(parents=True, exist_ok=True)
        out.write_text(
            json.dumps(
                {"timeoutSec": args.timeout, "passed": ok, "checks": checks},
                ensure_ascii=False,
                indent=2,
            ),
            encoding="utf-8",
        )
        print(f"结果已写入 {out}")
    return 0 if ok else 1


if __name__ == "__main__":
    raise SystemExit(main())
