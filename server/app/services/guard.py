"""硬件安全断言检查（output guard）。

为什么需要这一层：
    qwen3:8b 在「插反了会烧主板吗」这类问题上有顽固的错误先验，实测会答
    「插反不会烧主板」。这比答不出更糟 —— 玩家会照做，真烧主板。
    提示词规则能降低概率，但小模型不可信，所以还要一道确定性检查兜底。

策略：
    命中危险断言 → 抛错 → 已有降级链接管 → 换成知识库派生的确定性话术
    （source 标 fallback，客户端显示琥珀色）。不伪造 AI 答案，也不静默改写。

注意：只拦「允许危险动作」的断言。
    「别硬压」「不要硬压」是正确的劝阻，必须先剥掉再判断，否则会误杀。
"""

from __future__ import annotations

import re

# 劝阻片段：「别硬压」「不要用力压」「禁止随便插」——这些是先剥掉的，不算危险断言。
_OBJECTION = re.compile(r"(别|不要|不能|禁止|切勿|勿|严禁|不许|不可)[^。，,；！!？?]{0,4}")

# 危险断言：把危险动作说成无害/可行。
_UNSAFE_TERMS: tuple[str, ...] = (
    "不会烧",
    "烧不了",
    "不会坏",
    "坏不了",
    "不会损伤",
    "不会损坏",
    "不会出问题",
    "没关系",
    "无所谓",
    "不用担心",
    "不用怕",
    "随便拧",
    "随便插",
    "随便装",
    "随便压",
    "随便接",
    "硬压进去",
    "硬压就行",
    "用力压进去",
    "使劲压",
    "大力压",
    "反了也能",
    "插反也没事",
    "插反也可以",
)


def find_unsafe_claim(text: str) -> str | None:
    """返回命中的危险断言片段；没有则返回 None。"""
    if not text:
        return None
    stripped = _OBJECTION.sub("", text)
    for term in _UNSAFE_TERMS:
        if term in stripped:
            return term
    return None


def is_unsafe_claim(text: str) -> bool:
    return find_unsafe_claim(text) is not None
