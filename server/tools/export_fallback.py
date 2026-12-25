"""把后端知识库里的兜底话术导出给 Unity 客户端，保证前后端字符串 100% 一致。

为什么需要它（DEL-C-08 / TC-34）：
  客户端在后端完全不可达时，必须还能说出和服务器一模一样的兜底话。
  以前 Unity 里手抄了一份 8 句，和 steps.json 逐条对不上（实测 0/8 一致），
  老师一比对就是硬伤。现在话术只写在 server/app/knowledge/steps.json，
  改完知识库执行一次：

      cd server
      python tools/export_fallback.py

  输出：client/Assets/_Project/Resources/Fallback/fallback_zh.json
  客户端启动时读这个 TextAsset，不再有第二份文案。
"""

from __future__ import annotations

import hashlib
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]  # 仓库根目录
SRC = ROOT / "server" / "app" / "knowledge" / "steps.json"
OUT = ROOT / "client" / "Assets" / "_Project" / "Resources" / "Fallback" / "fallback_zh.json"


def main() -> int:
    if not SRC.exists():
        print(f"[export] 找不到知识库：{SRC}", file=sys.stderr)
        return 2

    steps = json.loads(SRC.read_text(encoding="utf-8"))
    lines: list[dict] = []
    for step in sorted(steps, key=lambda s: int(s["stepIndex"])):
        index = int(step["stepIndex"])
        text = str(step.get("teachingPoint", "")).strip().rstrip("。") + "。"
        if not text.strip("。"):
            print(f"[export] 第 {index} 步没有 teachingPoint，跳过", file=sys.stderr)
            continue
        lines.append({"stepIndex": index, "text": text})

    missing = [i for i in range(1, 9) if i not in {line["stepIndex"] for line in lines}]
    if missing:
        print(f"[export] 步骤不完整，缺 {missing}", file=sys.stderr)
        return 1

    digest = hashlib.sha256(SRC.read_bytes()).hexdigest()[:12]
    doc = {
        "version": "v1",
        "generatedFrom": "server/app/knowledge/steps.json",
        "sourceSha256": digest,
        "lines": lines,
    }

    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text(json.dumps(doc, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")

    print(f"[export] {len(lines)} 条 -> {OUT.relative_to(ROOT)}  (sha256:{digest})")
    for line in lines:
        print(f"  {line['stepIndex']}. {line['text']}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
