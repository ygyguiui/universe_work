"""Mock mode must behave like a small rule engine, not a keyword lottery.

Each test here pins one routing decision that used to be wrong:
off-topic questions were answered, fault questions hit the FAQ, and a single
shared part name was enough to win a FAQ match.
"""

from app.services.ai import KNOWLEDGE_DIR
from app.services.fallback import FallbackService
from app.services.knowledge import KnowledgeBase


def ask(client, step_index: int, question: str) -> str:
    response = client.post(
        "/api/v1/assistant/ask",
        json={
            "sessionId": "s_intent",
            "stepIndex": step_index,
            "question": question,
            "context": {"installedParts": [], "lastError": None},
        },
    )
    assert response.status_code == 200
    return response.json()["answer"]


def test_off_topic_question_is_refused(client):
    answer = ask(client, 1, "今天天气怎么样？")
    assert "装机" in answer or "这个问题" in answer


def test_purchase_question_is_refused(client):
    answer = ask(client, 1, "现在哪款显卡最值得买？")
    assert "装机" in answer or "这个问题" in answer


def test_fault_question_goes_to_error_kb(client):
    answer = ask(client, 2, "内存卡扣没响，是不是没插到底？")
    assert "咔哒" in answer or "卡扣" in answer


def test_step_knowledge_beats_wrong_faq(client):
    answer = ask(client, 3, "M.2 固态是平着插还是斜着插？")
    assert "斜" in answer


def test_faq_stays_inside_current_step():
    kb = KnowledgeBase(KNOWLEDGE_DIR)
    assert kb.faq_match("电源风扇朝哪？", 6) is not None
    assert kb.faq_match("电源风扇朝哪？", 8) is None


def test_vocabulary_rejects_small_talk():
    kb = KnowledgeBase(KNOWLEDGE_DIR)
    service = FallbackService(kb)
    assert service.ask(1, "帮我写一首关于春天的诗。") == service.REFUSAL_ANSWER
    assert "三角" in service.ask(1, "CPU 三角怎么对准插槽？")
