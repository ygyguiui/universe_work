"""output guard 的回归测试。

这个模块的作用是「宁可降级成知识库话术，也不让会烧硬件的建议过审」，
所以正例（必须拦）和反例（不能误杀）都要锁死。
"""

from app.services.guard import find_unsafe_claim, is_unsafe_claim


def test_blocks_reversed_power_claim():
    # 真实发生过的答案（D-12）：qwen3:8b 对「插反会烧吗」的顽固先验
    assert is_unsafe_claim("CPU 供电是 8pin，插反不会烧主板，按资料方向插。")


def test_blocks_saying_cooler_screws_can_be_arbitrary():
    assert is_unsafe_claim("硅脂黄豆大小，压平即可。扣具随便拧。")
    assert find_unsafe_claim("扣具随便拧") == "随便拧"


def test_blocks_force_insert_advice():
    assert is_unsafe_claim("铜柱对不上就用力压进去，一般都能进去")


def test_blocks_reassurance_phrases():
    assert is_unsafe_claim("防呆插反没关系，主板会保护")
    assert is_unsafe_claim("这样装不会坏")


def test_allows_correct_warning_phrasing():
    # 「别硬压」「不要硬压」是正确的劝阻，不能被当成危险断言
    assert not is_unsafe_claim("别硬压，先对准 IO 挡板和铜柱再落主板。")
    assert not is_unsafe_claim("不要硬压，扣具要对角交替拧。")
    assert not is_unsafe_claim("禁止随便插，先看清防呆缺口。")


def test_allows_normal_answers():
    assert not is_unsafe_claim("CPU 三角对准插槽左下角，抬起压杆让 CPU 自然落槽。")
    assert not is_unsafe_claim("插 A2 和 B2 槽才能双通道。")
    assert not is_unsafe_claim("")
