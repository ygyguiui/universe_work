from app.services.ai import KNOWLEDGE_DIR
from app.services.knowledge import KnowledgeBase, tokenize


def test_knowledge_base_has_enough_entries():
    kb = KnowledgeBase(KNOWLEDGE_DIR)
    stats = kb.stats()
    assert stats["steps"] == 8
    assert stats["errors"] >= 30
    assert stats["faq"] >= 10


def test_error_normalizes_ram_part_ids():
    kb = KnowledgeBase(KNOWLEDGE_DIR)
    entry = kb.error("not_fully_inserted", part_id="ram_1", step_index=2)
    assert entry is not None
    assert entry["partId"] == "ram"


def test_retrieve_returns_relevant_memory_entry():
    kb = KnowledgeBase(KNOWLEDGE_DIR)
    results = kb.retrieve("内存插哪两个槽", step_index=2)
    assert results
    assert any("内存" in item.get("tags", []) for item in results)


def test_tokenize_chinese_bigrams():
    tokens = tokenize("内存插哪两个槽")
    assert "内存" in tokens
    assert "两个" in tokens
