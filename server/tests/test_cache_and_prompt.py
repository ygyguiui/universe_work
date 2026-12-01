from app.services.cache import TTLCache
from app.services.prompt import clean_text, parse_finish_text


def test_cache_set_get_and_eviction():
    cache = TTLCache(maxsize=2, ttl_sec=60)
    cache.set("a", "1")
    cache.set("b", "2")
    assert cache.get("a") == "1"
    cache.set("c", "3")
    assert cache.get("b") is None
    assert cache.get("c") == "3"


def test_clean_text_enforces_limit():
    text = "**内存** 要插在 A2 和 B2 槽，听到咔哒声才算到底。" * 5
    cleaned = clean_text(text, 60)
    assert len(cleaned) <= 60
    assert "**" not in cleaned


def test_parse_finish_two_lines():
    comment, tips = parse_finish_text("整体很稳，继续加油。\n插内存两端同时下压。")
    assert comment == "整体很稳，继续加油。"
    assert tips == ["插内存两端同时下压。"]
