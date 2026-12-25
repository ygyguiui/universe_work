"""门禁：扫描明文 http:// 绝对地址（协作手册 G-1 / TC-44）。

默认只扫客户端脚本与配置（client/Assets/_Project），排除模拟器/本机回环地址；
其余 http:// 命中即视为潜在 Mixed Content 风险，返回非零退出码。

用法：
    python tools/check_no_http.py ../client/Assets/_Project
    python tools/check_no_http.py ../client/Assets/_Project --strict
"""

from __future__ import annotations

import argparse
import re
import sys
from pathlib import Path

DEFAULT_SUFFIXES = {".cs", ".json", ".txt", ".asset"}
PATTERN = re.compile(r"http://[^\s\"'<>]+")
# 本机回环与模拟器常见地址在开发期是允许的（局域网/桌面 Debug 用）
ALLOW_PREFIXES = (
    "http://127.0.0.1",
    "http://localhost",
    "http://10.0.2.2",  # Android 模拟器回环
    "http://[::1]",
)


def scan(root: Path, strict: bool) -> list[str]:
    hits: list[str] = []
    files = [root] if root.is_file() else [p for p in root.rglob("*") if p.is_file()]
    for path in files:
        if path.suffix.lower() not in DEFAULT_SUFFIXES:
            continue
        try:
            text = path.read_text(encoding="utf-8", errors="ignore")
        except OSError:
            continue
        for lineno, line in enumerate(text.splitlines(), start=1):
            for match in PATTERN.findall(line):
                if not strict and match.startswith(ALLOW_PREFIXES):
                    continue
                hits.append(f"{path}:{lineno}: {match}")
    return hits


def main() -> int:
    parser = argparse.ArgumentParser(description="明文 http:// 地址扫描")
    parser.add_argument("root", nargs="?", default="../client/Assets/_Project")
    parser.add_argument("--strict", action="store_true", help="连同 127.0.0.1/localhost 一起报")
    args = parser.parse_args()

    root = Path(args.root).resolve()
    if not root.exists():
        raise SystemExit(f"路径不存在：{root}")
    hits = scan(root, args.strict)
    for hit in hits:
        print(f"[HTTP   ] {hit}")
    print(f"\n明文地址扫描：{len(hits)} 处")
    return 1 if hits else 0


if __name__ == "__main__":
    sys.exit(main())
