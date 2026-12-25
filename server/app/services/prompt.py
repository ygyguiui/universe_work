"""Prompt construction and output cleanup.

The model is a coach, not a judge.  Prompts always carry the current step,
installed parts and the last error so the answer is about the player's actual
situation rather than a generic tutorial.
"""

from __future__ import annotations

import re
from typing import Any

from app.models import ExplainRequest, FinishRequest, AskRequest
from app.services.knowledge import entry_to_reference

SYSTEM_PROMPT = """你是一台 VR 装机模拟器里的助教“小装”。玩家正在用 VR 手柄组装一台电脑。

规则：
1. 只回答装机、硬件、本模拟器操作相关的问题。其他话题礼貌拒绝。
2. 回答控制在 60 个汉字以内，口语化，像真人教练在旁边说话。
3. 不要用 Markdown、不要列表、不要编号、不要加粗。
4. 优先使用【参考资料】里的内容。资料没有覆盖的，就说“这个我不太确定，建议查一下主板说明书”，绝不编造型号、参数、针脚数量。
5. 玩家操作错误时，先说他做错了什么，再给一个具体动作，不要批评。
6. 不要假装自己能看见玩家的手；只根据【当前状态】和【参考资料】回答。
7. 提到接口、线材或插槽时，必须先点明它属于哪个部件（如“CPU 供电 8pin”“CPU_FAN”“PCIe 供电”），
   不要只讲形状、针脚或颜色；为了省字数删掉主语属于答错。
8. 安全红线：【参考资料】写了防呆方向、扣具顺序、不能硬压，就照资料说。
   绝不说“插反不会烧”“扣具随便拧”“压不进去就硬压”；资料没写的风险，说“我不确定，保险起见按说明书来”，
   宁可不答，不许给会让人装坏硬件的建议。"""

_MARKDOWN_PATTERNS = [
    re.compile(r"```.*?```", re.S),
    re.compile(r"`([^`]*)`"),
    re.compile(r"\*\*([^*]*)\*\*"),
    re.compile(r"__([^_]*)__"),
    re.compile(r"^#{1,6}\s*", re.M),
    re.compile(r"^\s*[-*+]\s+", re.M),
    re.compile(r"^\s*\d+[.)]\s+", re.M),
]


def _state_block(req: AskRequest, step_title: str) -> str:
    parts = "、".join(req.context.installedParts) if req.context.installedParts else "暂无"
    last_error = req.context.lastError or "无"
    return (
        f"步骤：{req.stepIndex}/8 - {step_title}\n"
        f"已装零件：{parts}\n"
        f"最近错误：{last_error}"
    )


def build_ask_messages(
    req: AskRequest,
    step_title: str,
    references: list[dict[str, Any]],
) -> list[dict[str, str]]:
    reference_text = "\n\n".join(entry_to_reference(item) for item in references) or "暂无"
    user = (
        f"玩家问题：{req.question}\n\n"
        f"【当前状态】\n{_state_block(req, step_title)}\n\n"
        f"【参考资料】\n{reference_text}\n\n"
        "请直接回答，不要复述问题，不要超过 60 个汉字。"
    )
    return [
        {"role": "system", "content": SYSTEM_PROMPT},
        {"role": "user", "content": user},
    ]


# partId 是给程序用的英文标识，直接塞进 prompt 会被模型当零件名念出来
# （实测：partId=case 时答「你漏装了机箱」，可机箱是第 5 步的事）。
_PART_LABELS = {
    "cpu": "CPU",
    "ram": "内存条",
    "ssd": "M.2 固态",
    "cooler": "CPU 散热器",
    "mb": "主板",
    "psu": "电源",
    "gpu": "显卡",
    "case": "机箱",
    "cable_24p": "24pin 主板供电线",
    "cable_8p": "CPU 8pin 供电线",
    "cable_pcie": "显卡 PCIe 供电线",
    "post_check": "整机（POST 逐项检查）",
}


def part_label(part_id: str) -> str:
    key = (part_id or "").strip().lower()
    return _PART_LABELS.get(key, "整机（部位未指定）")


def build_explain_messages(
    req: ExplainRequest,
    step_title: str,
    reference: dict[str, Any] | None,
) -> list[dict[str, str]]:
    reference_text = entry_to_reference(reference) if reference else "暂无"
    user = (
        f"玩家在第 {req.stepIndex}/8 步（{step_title}）操作 {req.partId} 时触发了 "
        f"“{req.errorType}”错误。\n\n"
        f"【规则判定】\n错误类型：{req.errorType}\n零件：{part_label(req.partId)}\n\n"
        f"【参考资料】\n{reference_text}\n\n"
        "请用两句话说明：第一句说他哪里做错了，第二句给一个具体动作。"
        "不要超过 80 个汉字，不要批评玩家。"
    )
    return [
        {"role": "system", "content": SYSTEM_PROMPT},
        {"role": "user", "content": user},
    ]


def build_finish_messages(
    req: FinishRequest,
    step_titles: dict[int, str],
    error_lines: list[str],
) -> list[dict[str, str]]:
    errors = "；".join(error_lines) if error_lines else "无"
    user = (
        f"玩家完成了一次装机。得分 {req.score}/100，用时 {req.durationSec} 秒。\n"
        f"错误明细：{errors}\n\n"
        "请输出两行，不要编号，不要 Markdown：\n"
        "第一行：一句总评，不超过 60 个汉字。\n"
        "第二行：一条具体改进建议，不超过 40 个汉字。"
    )
    return [
        {"role": "system", "content": SYSTEM_PROMPT},
        {"role": "user", "content": user},
    ]


def clean_text(text: str, max_chars: int = 60) -> str:
    """Strip markdown noise and enforce a hard character limit."""
    if not text:
        return ""
    cleaned = text.replace("\r", "")
    for pattern in _MARKDOWN_PATTERNS:
        cleaned = pattern.sub(lambda match: match.group(1) if match.groups() else "", cleaned)
    cleaned = re.sub(r"[ \t]+", " ", cleaned)
    cleaned = re.sub(r"\n+", " ", cleaned).strip()
    cleaned = cleaned.strip(" \t\n\"'“”‘’")
    if len(cleaned) <= max_chars:
        return cleaned

    head = cleaned[:max_chars]
    for index in range(len(head) - 1, max(0, len(head) - 20), -1):
        if head[index] in "。！？；，":
            return head[: index + 1]
    return head[: max_chars - 1].rstrip() + "…"


def parse_finish_text(text: str) -> tuple[str, list[str]]:
    """Parse the two-line finish response with a forgiving fallback."""
    raw_lines = [line.strip() for line in (text or "").splitlines() if line.strip()]
    lines = [clean_text(line, 80) for line in raw_lines]
    lines = [line for line in lines if line]
    if not lines:
        return "", []
    comment = lines[0]
    tips = [clean_text(line, 60) for line in lines[1:3] if line]
    if not tips and "。" in comment:
        pieces = [piece.strip() for piece in comment.split("。") if piece.strip()]
        if len(pieces) >= 2:
            comment = pieces[0] + "。"
            tips = [pieces[1] + "。"]
    return comment, tips
