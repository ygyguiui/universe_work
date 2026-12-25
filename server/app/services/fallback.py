"""Local fallback answers.

These are intentionally short, deterministic and available with 0 ms latency.
They are the safety net when Ollama is cold, missing, out of memory, or simply
too slow.  The VR client also has its own copy of the most important lines, so
the product still works when the whole backend is down.
"""

from __future__ import annotations

from app.models import FinishRequest
from app.services.knowledge import KnowledgeBase
from app.services.prompt import clean_text


class FallbackService:
    REFUSAL_ANSWER = (
        "这个问题超出装机指导范围，我只讲安装、排错和原理；"
        "查资料或问任课老师更合适。"
    )

    # Buying advice is a different product.  Answering it badly is worse than
    # saying no.
    PURCHASE_HINTS = (
        "买",
        "购",
        "价格",
        "多少钱",
        "预算",
        "推荐",
        "值得",
        "性价比",
        "二手",
        "矿卡",
        "涨价",
        "哪款好",
        "值不值",
        "对比评测",
    )

    # Signals that the user is describing a fault, not asking a how-to.
    PROBLEM_HINTS = (
        "没",
        "不",
        "为什么",
        "会怎样",
        "怎么办",
        "识别不到",
        "反了",
        "对不上",
        "插不进",
        "装不进",
        "卡住",
        "松",
        "坏",
        "报错",
        "错误",
        "漏",
        "烧",
    )

    def __init__(self, knowledge: KnowledgeBase) -> None:
        self.knowledge = knowledge

    def _is_purchase_question(self, question: str) -> bool:
        return any(hint in question for hint in self.PURCHASE_HINTS)

    def _looks_like_problem(self, question: str) -> bool:
        return any(hint in question for hint in self.PROBLEM_HINTS)

    def ask(self, step_index: int, question: str) -> str:
        """Deterministic answer used in mock mode and when Ollama is unavailable.

        Routing order matters: buying advice and off-topic questions are
        refused first, then fault questions go to the error KB, then FAQ, then
        the current step's teaching point.
        """
        text = (question or "").strip()
        if not text:
            return self.fallback_for_step(step_index)

        if self._is_purchase_question(text):
            return self.REFUSAL_ANSWER

        if not self.knowledge.in_domain(text):
            return self.REFUSAL_ANSWER

        faq_best = self.knowledge.scored_faq(text, step_index)
        error_best = None
        if self._looks_like_problem(text):
            # A fault question should lean towards the error KB, so it gets a
            # small bonus; a clearly matching FAQ still wins.
            error_best = self.knowledge.scored_error(step_index, text)

        if error_best and error_best[0] >= 6:
            error_score = error_best[0] + 2
            if faq_best is None or error_score > faq_best[0]:
                entry = error_best[1]
                combined = f"{entry.get('cause', '')}。{entry.get('correct', '')}"
                return clean_text(combined, 80)

        if faq_best:
            return clean_text(str(faq_best[1].get("answer", "")), 60)

        return self.fallback_for_step(step_index)

    def fallback_for_step(self, step_index: int) -> str:
        step = self.knowledge.step(step_index)
        if step:
            teaching = str(step.get("teachingPoint", "")).strip()
            if teaching:
                return clean_text(teaching, 60)
            actions = step.get("keyActions") or []
            first_action = actions[0] if actions else "先看清目标位置"
            return clean_text(f"先{first_action}，别硬压。", 60)

        return "先跟着高亮位置做，别硬压；装不进去就退出来，看清方向和缺口再试。"

    def explain(
        self,
        error_type: str,
        part_id: str,
        step_index: int,
    ) -> tuple[str, str]:
        entry = self.knowledge.error(error_type, part_id=part_id, step_index=step_index)
        if entry:
            text = f"{entry.get('cause', '')}。{entry.get('correct', '')}"
            return clean_text(text, 80), clean_text(str(entry.get("cause", "")), 40)

        return (
            "这个操作不符合规则。先退出来，看清方向和缺口再试，别硬压。",
            "操作不符合当前步骤的规则",
        )

    def finish(self, req: FinishRequest) -> tuple[str, list[str]]:
        error_count = len(req.errors)
        if error_count == 0 and req.score >= 90:
            comment = "一次装完，8 步都对了，手很稳。"
        elif error_count <= 2:
            comment = "整体顺利，卡壳都在对准上；下次先看方向再下手。"
        else:
            comment = "流程走完了，但错了几次；建议重玩一遍教学，把方向和顺序记牢。"

        tips: list[str] = []
        seen: set[str] = set()
        for error in req.errors:
            entry = self.knowledge.error(
                error.errorType,
                part_id=error.partId,
                step_index=error.stepIndex,
            )
            if not entry:
                continue
            tip = clean_text(str(entry.get("correct", "")), 60)
            if tip and tip not in seen:
                seen.add(tip)
                tips.append(tip)
            if len(tips) >= 2:
                break

        if not tips:
            tips = ["插内存两端同时下压，听到两声咔哒再松手。"]
        return comment, tips
