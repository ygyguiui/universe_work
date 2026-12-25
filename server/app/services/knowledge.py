"""Rule-based knowledge retrieval.

The knowledge base has fewer than 100 entries, so a vector database would add
deployment weight without a measurable benefit.  Retrieval uses:

1. exact step index match;
2. exact error type / part id match;
3. tag overlap with the user's question;
4. character-bigram overlap for Chinese text.

Everything is deterministic and easy to explain during the defense.
"""

from __future__ import annotations

import json
import re
from pathlib import Path
from typing import Any

_CJK_RE = re.compile(r"[\u4e00-\u9fff]+")
_LATIN_RE = re.compile(r"[A-Za-z0-9][A-Za-z0-9+._-]*")


def _load_json(path: Path) -> list[dict[str, Any]]:
    with path.open("r", encoding="utf-8") as handle:
        data = json.load(handle)
    if isinstance(data, dict) and "items" in data:
        data = data["items"]
    if not isinstance(data, list):
        raise ValueError(f"Knowledge file must contain a list: {path}")
    return data


def tokenize(text: str) -> set[str]:
    """Return Chinese bigrams and latin/number tokens."""
    tokens: set[str] = set()
    for match in _CJK_RE.finditer(text or ""):
        chunk = match.group()
        for index in range(len(chunk) - 1):
            tokens.add(chunk[index : index + 2])
    for match in _LATIN_RE.finditer(text or ""):
        token = match.group().lower()
        if len(token) >= 2:
            tokens.add(token)
    return tokens


def _tag_overlap(tags: list[str], query: str, tokens: set[str]) -> int:
    score = 0
    for tag in tags:
        if not tag:
            continue
        if tag in query:
            score += 3
            continue
        if any(tag in token or token in tag for token in tokens if len(token) >= 2):
            score += 1
    return score


def _strong_tag_hits(tags: list[str], query: str) -> int:
    """Count tags that literally appear in the query.

    Literal matches are cheap to explain in a defense: "the user said 铜柱,
    and the entry is tagged 铜柱".
    """
    hits = 0
    for tag in tags:
        text = str(tag or "").strip()
        if len(text) >= 2 and text in query:
            hits += 1
    return hits


def _normalize_part_id(part_id: str | None) -> str | None:
    if not part_id:
        return part_id
    pid = part_id.strip().lower()
    aliases = {
        "ram_1": "ram",
        "ram_2": "ram",
        "ram1": "ram",
        "ram2": "ram",
        "memory": "ram",
        "motherboard": "mb",
        "mainboard": "mb",
        "graphics_card": "gpu",
        "video_card": "gpu",
        "power_supply": "psu",
        "power": "psu",
        "cpu_cooler": "cooler",
        "heatsink": "cooler",
        "ssd_m2": "ssd",
        "m2": "ssd",
        "cable_24pin": "cable_24p",
        "24pin": "cable_24p",
        "cable_8pin": "cable_8p",
        "8pin": "cable_8p",
        "cpu_8pin": "cable_8p",
        "cable_pcie": "cable_pcie",
        "pcie_power": "cable_pcie",
        "gpu_power": "cable_pcie",
    }
    return aliases.get(pid, pid)


class KnowledgeBase:
    def __init__(self, knowledge_dir: str | Path) -> None:
        directory = Path(knowledge_dir)
        self.steps = _load_json(directory / "steps.json")
        self.errors = _load_json(directory / "errors.json")
        self.faq = _load_json(directory / "faq.json")
        self._steps_by_index = {int(item["stepIndex"]): item for item in self.steps}
        self._vocabulary: set[str] | None = None

    def step(self, step_index: int) -> dict[str, Any] | None:
        return self._steps_by_index.get(int(step_index))

    def step_title(self, step_index: int) -> str:
        step = self.step(step_index)
        return str(step["title"]) if step else f"步骤 {step_index}"

    def error(
        self,
        error_type: str,
        part_id: str | None = None,
        step_index: int | None = None,
    ) -> dict[str, Any] | None:
        candidates = [item for item in self.errors if item.get("errorType") == error_type]
        normalized_part = _normalize_part_id(part_id)
        if normalized_part:
            exact = [item for item in candidates if item.get("partId") == normalized_part]
            if exact:
                candidates = exact
        if step_index is not None:
            exact = [item for item in candidates if int(item.get("stepIndex", 0)) == int(step_index)]
            if exact:
                candidates = exact
        return candidates[0] if candidates else None

    def retrieve(
        self,
        query: str,
        step_index: int,
        error_type: str | None = None,
        part_id: str | None = None,
        top_k: int = 2,
    ) -> list[dict[str, Any]]:
        tokens = tokenize(query)
        scored: list[tuple[int, dict[str, Any]]] = []
        normalized_part = _normalize_part_id(part_id)

        for item in self.errors:
            overlap = _tag_overlap(item.get("tags", []), query, tokens)
            same_error = bool(error_type) and item.get("errorType") == error_type
            same_part = bool(normalized_part) and item.get("partId") == normalized_part
            # 旧实现只按“同步骤 +4”就收进候选，导致同一步骤的无关错误条目
            # 无差别挤占 top_k，真正相关的 FAQ 反而进不了参考资料。
            # 现在要求：与问题有词面重合，或调用方显式指定了 errorType/partId。
            if overlap == 0 and not same_error and not same_part:
                continue
            score = overlap
            if int(item.get("stepIndex", 0)) == int(step_index):
                score += 2
            if same_error:
                score += 5
            if same_part:
                score += 4
            scored.append((score, item))

        # FAQ 必须参与 /ask 的检索：像“硅脂涂多少”“M.2 螺丝找不到”这类问题
        # 的正确答案只存在 faq.json 里，不进候选就等于让模型凭空编。
        # 门槛与 scored_faq 保持一致（两个 tag 或两个 bigram），避免单词误配。
        for item in self.faq:
            strong = _strong_tag_hits(item.get("tags", []), query)
            overlap = len(tokens & tokenize(str(item.get("question", ""))))
            if strong < 2 and overlap < 2:
                continue
            score = strong * 3 + overlap
            if int(item.get("stepIndex", 0)) == int(step_index):
                score += 4
            scored.append((score, item))

        step_entry = self.step(step_index)
        if step_entry:
            score = 2 + _tag_overlap(step_entry.get("tags", []), query, tokens)
            scored.append((score, step_entry))

        scored.sort(key=lambda pair: (-pair[0], str(pair[1].get("id", ""))))
        result: list[dict[str, Any]] = []
        seen: set[str] = set()
        for _, item in scored:
            item_id = str(item.get("id", ""))
            if item_id in seen:
                continue
            seen.add(item_id)
            result.append(item)
            if len(result) >= top_k:
                break
        return result

    def scored_faq(
        self,
        query: str,
        step_index: int | None = None,
    ) -> tuple[int, dict[str, Any]] | None:
        """Score FAQ entries for the *current* step.

        A single shared part name ("M.2", "内存") is not enough: the old version
        answered "M.2 是斜着插吗" with the screw FAQ.  An entry now needs either
        two literal tags or two overlapping bigrams from its own question.
        """
        tokens = tokenize(query)
        best: tuple[int, dict[str, Any]] | None = None
        for item in self.faq:
            if step_index is not None and int(item.get("stepIndex", 0)) != int(step_index):
                continue
            strong = _strong_tag_hits(item.get("tags", []), query)
            overlap = len(tokens & tokenize(str(item.get("question", ""))))
            if strong < 2 and overlap < 2:
                continue
            score = strong * 3 + overlap
            if best is None or score > best[0]:
                best = (score, item)
        return best

    def faq_match(self, query: str, step_index: int | None = None) -> dict[str, Any] | None:
        best = self.scored_faq(query, step_index)
        return best[1] if best else None

    def scored_error(self, step_index: int, query: str) -> tuple[int, dict[str, Any]] | None:
        """Pick the error entry that best explains a 'why / what if' question."""
        tokens = tokenize(query)
        best: tuple[int, dict[str, Any]] | None = None
        for item in self.errors:
            if int(item.get("stepIndex", 0)) != int(step_index):
                continue
            strong = _strong_tag_hits(item.get("tags", []), query)
            gist = item.get("cause", "") + item.get("correct", "")
            overlap = len(tokens & tokenize(str(gist)))
            score = strong * 3 + overlap
            if score <= 0:
                continue
            if best is None or score > best[0]:
                best = (score, item)
        return best

    def error_for_query(
        self,
        step_index: int,
        query: str,
        min_score: int = 6,
    ) -> dict[str, Any] | None:
        best = self.scored_error(step_index, query)
        if best is None or best[0] < min_score:
            return None
        return best[1]

    def in_domain(self, text: str) -> bool:
        """True when the question touches PC-building vocabulary at all."""
        tokens = tokenize(text)
        return bool(tokens & self.vocabulary())

    def vocabulary(self) -> set[str]:
        """Domain words taken from tags only.

        Free-text titles/questions are deliberately excluded: they contain
        phrases like "怎么" and "什么", which would make every off-topic
        question look relevant.
        """
        if self._vocabulary is None:
            vocab: set[str] = set()
            for item in (*self.steps, *self.errors, *self.faq):
                for tag in item.get("tags", []):
                    vocab |= tokenize(str(tag))
            self._vocabulary = vocab
        return self._vocabulary

    def stats(self) -> dict[str, int]:
        return {
            "steps": len(self.steps),
            "errors": len(self.errors),
            "faq": len(self.faq),
            "total": len(self.steps) + len(self.errors) + len(self.faq),
        }


def entry_to_reference(entry: dict[str, Any]) -> str:
    """Render a knowledge entry as compact prompt context."""
    if "question" in entry:  # FAQ item
        return f"问：{entry.get('question')}\n答：{entry.get('answer')}"
    if "errorType" in entry:
        return (
            f"错误：{entry.get('cause')}\n"
            f"后果：{entry.get('consequence')}\n"
            f"正确做法：{entry.get('correct')}\n"
            f"原理：{entry.get('knowledge')}"
        )
    # 第 4/6/8 步的「对角交替扣紧」「4+4 可合成 8pin」这些结论都写在 keyActions 里，
    # 只喂 teachingPoint 会让模型看不见关键动作、自己编（实测出了「扣具随便拧」「插反不会烧」）。
    actions = entry.get("keyActions") or []
    checks = entry.get("validation") or []
    lines = [f"步骤：{entry.get('title')}", f"目标：{entry.get('goal')}"]
    if actions:
        lines.append("关键动作：" + " → ".join(str(a) for a in actions))
    if checks:
        lines.append("判定标准：" + "；".join(str(c) for c in checks))
    lines.append(f"要点：{entry.get('teachingPoint')}")
    return "\n".join(lines)
