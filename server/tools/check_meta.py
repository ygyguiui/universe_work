"""门禁：Unity 资源与 .meta 必须成对出现（协作手册 铁律 5 / CI S1）。

用法：
    python tools/check_meta.py ../client/Assets
    python tools/check_meta.py ../client/Assets --json

任何一个资源/目录缺少同名 .meta 即返回非零退出码；已有孤立 .meta（找不到
对应资源）只告警，不算失败（删除资源后的残留由人工清理）。
"""

from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path

SKIP_NAMES = {".DS_Store", "Thumbs.db"}


def scan(root: Path) -> tuple[list[str], list[str]]:
    missing: list[str] = []
    orphan: list[str] = []
    if not root.exists():
        raise SystemExit(f"目录不存在：{root}")

    meta_names = {p.name for p in root.rglob("*.meta")}
    for path in sorted(root.rglob("*")):
        if path.name in SKIP_NAMES or path.name.startswith("."):
            continue
        if path.name.endswith(".meta"):
            target = path.with_name(path.name[: -len(".meta")])
            if not target.exists():
                orphan.append(path.relative_to(root).as_posix())
            continue
        if (path.parent / (path.name + ".meta")).exists():
            continue
        missing.append(path.relative_to(root).as_posix())

    _ = meta_names
    return missing, sorted(orphan)


def main() -> int:
    parser = argparse.ArgumentParser(description=".meta 配对检查")
    parser.add_argument("root", nargs="?", default="../client/Assets")
    parser.add_argument("--json", action="store_true")
    args = parser.parse_args()

    root = Path(args.root).resolve()
    missing, orphan = scan(root)
    if args.json:
        print(json.dumps({"root": str(root), "missing": missing, "orphan": orphan}, ensure_ascii=False, indent=2))
    else:
        for item in missing:
            print(f"[MISSING] {item}")
        for item in orphan:
            print(f"[ORPHAN ] {item}")
        print(f"\n.meta 配对检查：缺失 {len(missing)}，孤立 {len(orphan)}")
    return 1 if missing else 0


if __name__ == "__main__":
    sys.exit(main())
