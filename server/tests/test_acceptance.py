"""Acceptance tests for C-line deliverables (PRD v1.1 §11 / §10.4).

Runs in MOCK_MODE, so no Ollama is required.  These 12 cases cover the
contract surface that the Unity client and the defense demo rely on:
OpenAPI docs, root meta, health shape, all four endpoints, validation
boundaries and mock determinism.
"""


def test_root_meta_points_to_docs_and_health(client):
    response = client.get("/")
    assert response.status_code == 200
    body = response.json()
    assert body["docs"] == "/docs"
    assert body["health"] == "/api/v1/health"
    assert body["mockMode"] is True


def test_docs_page_is_served(client):
    response = client.get("/docs")
    assert response.status_code == 200
    assert "swagger" in response.text.lower()


def test_openapi_lists_all_four_endpoints(client):
    response = client.get("/openapi.json")
    assert response.status_code == 200
    paths = response.json()["paths"]
    for path in (
        "/api/v1/assistant/ask",
        "/api/v1/assistant/explain",
        "/api/v1/session/finish",
        "/api/v1/health",
    ):
        assert path in paths


def test_health_shape_in_mock_mode(client):
    body = client.get("/api/v1/health").json()
    for key in (
        "status",
        "model",
        "ollamaReachable",
        "modelAvailable",
        "warmedUp",
        "avgLatencyMs",
        "queueDepth",
        "mockMode",
        "promptVersion",
    ):
        assert key in body
    assert isinstance(body["queueDepth"], int)
    assert isinstance(body["avgLatencyMs"], int)


def test_ask_works_for_every_step(client):
    for step in range(1, 9):
        response = client.post(
            "/api/v1/assistant/ask",
            json={
                "sessionId": "s_accept",
                "stepIndex": step,
                "question": f"第{step}步要注意什么",
            },
        )
        assert response.status_code == 200, step
        body = response.json()
        assert body["answer"]
        assert body["fallback"] is False


def test_ask_answer_is_at_most_60_chars(client):
    response = client.post(
        "/api/v1/assistant/ask",
        json={"sessionId": "s_accept", "stepIndex": 4, "question": "内存插哪个槽"},
    )
    answer = response.json()["answer"]
    assert len(answer) <= 60


def test_ask_is_deterministic_for_same_question(client):
    payload = {
        "sessionId": "s_accept",
        "stepIndex": 3,
        "question": "散热器扣具怎么拧",
    }
    first = client.post("/api/v1/assistant/ask", json=payload).json()
    second = client.post("/api/v1/assistant/ask", json=payload).json()
    assert first["answer"] == second["answer"]


def test_explain_requires_part_id(client):
    response = client.post(
        "/api/v1/assistant/explain",
        json={"sessionId": "s_accept", "stepIndex": 2, "errorType": "orientation"},
    )
    assert response.status_code == 422


def test_explain_rejects_out_of_range_step(client):
    for bad_step in (0, 9):
        response = client.post(
            "/api/v1/assistant/explain",
            json={
                "sessionId": "s_accept",
                "stepIndex": bad_step,
                "errorType": "orientation",
                "partId": "cpu",
            },
        )
        assert response.status_code == 422


def test_finish_rejects_score_out_of_range(client):
    response = client.post(
        "/api/v1/session/finish",
        json={"sessionId": "s_accept", "score": 101, "durationSec": 10, "errors": []},
    )
    assert response.status_code == 422


def test_finish_accepts_empty_error_list(client):
    response = client.post(
        "/api/v1/session/finish",
        json={"sessionId": "s_accept", "score": 100, "durationSec": 300, "errors": []},
    )
    assert response.status_code == 200
    body = response.json()
    assert body["comment"]
    assert isinstance(body["tips"], list)


def test_unknown_route_returns_404(client):
    assert client.get("/api/v1/not-a-route").status_code == 404
