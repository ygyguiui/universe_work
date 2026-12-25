def test_health_in_mock_mode(client):
    from app.config import Settings

    response = client.get("/api/v1/health")
    assert response.status_code == 200
    body = response.json()
    assert body["status"] == "ok"
    assert body["mockMode"] is True
    # 不写死版本号：改提示词就要 bump，硬编码会让每次改 prompt 都挂一个无关测试。
    assert body["promptVersion"] == Settings.model_fields["prompt_version"].default


def test_ask_returns_mock_answer(client):
    response = client.post(
        "/api/v1/assistant/ask",
        json={
            "sessionId": "s_test",
            "stepIndex": 2,
            "question": "内存插哪两个槽",
            "context": {"installedParts": ["case", "mb", "cpu"], "lastError": None},
        },
    )
    assert response.status_code == 200
    body = response.json()
    assert body["source"] == "mock"
    assert body["fallback"] is False
    assert "A2" in body["answer"] or "双通道" in body["answer"]
    assert len(body["answer"]) <= 60


def test_explain_orientation(client):
    response = client.post(
        "/api/v1/assistant/explain",
        json={
            "sessionId": "s_test",
            "stepIndex": 1,
            "errorType": "orientation",
            "partId": "cpu",
        },
    )
    assert response.status_code == 200
    body = response.json()
    assert body["source"] == "mock"
    assert "三角" in body["explanation"]
    assert body["cause"]


def test_finish_returns_comment_and_tip(client):
    response = client.post(
        "/api/v1/session/finish",
        json={
            "sessionId": "s_test",
            "score": 82,
            "durationSec": 486,
            "errors": [
                {"stepIndex": 1, "errorType": "orientation", "partId": "cpu"},
                {"stepIndex": 2, "errorType": "not_fully_inserted", "partId": "ram"},
            ],
        },
    )
    assert response.status_code == 200
    body = response.json()
    assert body["source"] == "mock"
    assert body["comment"]
    assert 1 <= len(body["tips"]) <= 2


def test_validation_rejects_bad_step(client):
    response = client.post(
        "/api/v1/assistant/ask",
        json={"sessionId": "s_test", "stepIndex": 9, "question": "测试"},
    )
    assert response.status_code == 422
    assert response.json()["error"] == "validation_error"


def test_validation_requires_session(client):
    response = client.post(
        "/api/v1/assistant/ask",
        json={"stepIndex": 1, "question": "测试"},
    )
    assert response.status_code == 422
