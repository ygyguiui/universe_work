"""Account, token and record-persistence tests (added 2026-12-19)."""

from __future__ import annotations

import uuid


def _name(prefix: str = "u") -> str:
    return f"{prefix}_{uuid.uuid4().hex[:10]}"


def _register(client, username: str | None = None, password: str = "secret123"):
    username = username or _name()
    resp = client.post(
        "/api/v1/auth/register",
        json={"username": username, "password": password, "displayName": "测试同学"},
    )
    return resp, username, password


def _auth(token: str) -> dict[str, str]:
    return {"Authorization": f"Bearer {token}"}


def test_register_returns_token_and_me_works(client):
    resp, username, _ = _register(client)
    assert resp.status_code == 200, resp.text
    body = resp.json()
    assert body["username"] == username
    assert body["displayName"] == "测试同学"
    assert isinstance(body["userId"], int) and body["userId"] > 0
    assert len(body["token"]) >= 32
    assert body["expiresAt"]

    me = client.get("/api/v1/auth/me", headers=_auth(body["token"]))
    assert me.status_code == 200
    data = me.json()
    assert data["userId"] == body["userId"]
    assert data["stats"] == {
        "askCount": 0,
        "explainCount": 0,
        "finishCount": 0,
        "bestScore": None,
        "lastScore": None,
        "lastActiveAt": None,
    }


def test_register_duplicate_username_conflicts(client):
    first, username, _ = _register(client)
    assert first.status_code == 200
    second, _, _ = _register(client, username=username)
    assert second.status_code == 409
    assert second.json()["error"] == "username_taken"


def test_register_validates_username_and_password(client):
    bad_name = client.post(
        "/api/v1/auth/register",
        json={"username": "ab", "password": "secret123"},
    )
    assert bad_name.status_code == 422

    weak = client.post(
        "/api/v1/auth/register",
        json={"username": _name(), "password": "123"},
    )
    assert weak.status_code == 422


def test_login_success_and_wrong_password(client):
    reg, username, password = _register(client)
    assert reg.status_code == 200

    ok = client.post(
        "/api/v1/auth/login",
        json={"username": username.upper(), "password": password},
    )
    assert ok.status_code == 200
    assert ok.json()["userId"] == reg.json()["userId"]
    assert ok.json()["token"] != reg.json()["token"]

    bad = client.post(
        "/api/v1/auth/login",
        json={"username": username, "password": "wrong-password"},
    )
    assert bad.status_code == 401
    assert bad.json()["error"] == "invalid_credentials"

    missing = client.post(
        "/api/v1/auth/login",
        json={"username": "no_such_user_xyz", "password": password},
    )
    assert missing.status_code == 401


def test_me_requires_valid_token(client):
    anonymous = client.get("/api/v1/auth/me")
    assert anonymous.status_code == 401
    assert anonymous.json()["ok"] is False

    invalid = client.get("/api/v1/auth/me", headers=_auth("not-a-real-token"))
    assert invalid.status_code == 401


def test_ask_record_is_persisted_for_logged_in_user(client):
    reg, _, _ = _register(client)
    token = reg.json()["token"]
    payload = {
        "sessionId": "sess-ask-1",
        "stepIndex": 1,
        "question": "铜柱怎么对齐",
        "context": {"installedParts": [], "lastError": None},
    }
    ask = client.post("/api/v1/assistant/ask", json=payload, headers=_auth(token))
    assert ask.status_code == 200
    assert ask.json()["source"] == "mock"

    records = client.get("/api/v1/me/records", headers=_auth(token))
    assert records.status_code == 200
    body = records.json()
    assert body["total"] == 1
    item = body["items"][0]
    assert item["type"] == "ask"
    assert item["stepIndex"] == 1
    assert item["text"] == "铜柱怎么对齐"
    assert item["response"] == ask.json()["answer"]

    me = client.get("/api/v1/auth/me", headers=_auth(token)).json()
    assert me["stats"]["askCount"] == 1
    assert me["stats"]["lastActiveAt"]


def test_anonymous_records_are_not_linked_to_any_user(client):
    reg, _, _ = _register(client)
    token = reg.json()["token"]
    ask = client.post(
        "/api/v1/assistant/ask",
        json={"sessionId": "sess-anon", "stepIndex": 2, "question": "内存插不进去"},
    )
    assert ask.status_code == 200

    records = client.get("/api/v1/me/records", headers=_auth(token)).json()
    assert records["total"] == 0
    assert records["items"] == []


def test_explain_and_finish_records_with_stats(client):
    reg, _, _ = _register(client)
    token = reg.json()["token"]

    explain = client.post(
        "/api/v1/assistant/explain",
        json={
            "sessionId": "sess-e1",
            "stepIndex": 2,
            "errorType": "missing_part",
            "partId": "ram",
        },
        headers=_auth(token),
    )
    assert explain.status_code == 200

    finish = client.post(
        "/api/v1/session/finish",
        json={"sessionId": "sess-e1", "score": 88, "durationSec": 420, "errors": []},
        headers=_auth(token),
    )
    assert finish.status_code == 200

    records = client.get("/api/v1/me/records", headers=_auth(token)).json()
    assert records["total"] == 2
    types = {item["type"] for item in records["items"]}
    assert types == {"explain", "finish"}

    stats = client.get("/api/v1/auth/me", headers=_auth(token)).json()["stats"]
    assert stats["explainCount"] == 1
    assert stats["finishCount"] == 1
    assert stats["bestScore"] == 88
    assert stats["lastScore"] == 88


def test_records_support_type_filter_and_pagination(client):
    reg, _, _ = _register(client)
    token = reg.json()["token"]
    for index in range(3):
        resp = client.post(
            "/api/v1/assistant/ask",
            json={
                "sessionId": f"sess-page-{index}",
                "stepIndex": 1,
                "question": f"第{index}个问题",
            },
            headers=_auth(token),
        )
        assert resp.status_code == 200

    only_ask = client.get("/api/v1/me/records?type=ask", headers=_auth(token)).json()
    assert only_ask["total"] == 3
    assert all(item["type"] == "ask" for item in only_ask["items"])

    page = client.get("/api/v1/me/records?limit=2&offset=1", headers=_auth(token)).json()
    assert page["total"] == 3
    assert len(page["items"]) == 2
    assert page["limit"] == 2 and page["offset"] == 1

    no_finish = client.get("/api/v1/me/records?type=finish", headers=_auth(token)).json()
    assert no_finish["total"] == 0


def test_logout_revokes_token(client):
    reg, _, _ = _register(client)
    token = reg.json()["token"]
    assert client.get("/api/v1/auth/me", headers=_auth(token)).status_code == 200

    out = client.post("/api/v1/auth/logout", headers=_auth(token))
    assert out.status_code == 200
    assert out.json()["ok"] is True

    assert client.get("/api/v1/auth/me", headers=_auth(token)).status_code == 401


def test_require_auth_blocks_anonymous_when_enabled(client, monkeypatch):
    from app.config import Settings
    import app.deps as deps

    monkeypatch.setattr(deps, "get_settings", lambda: Settings(require_auth=True))

    anonymous = client.post(
        "/api/v1/assistant/ask",
        json={"sessionId": "sess-req", "stepIndex": 1, "question": "电源怎么装"},
    )
    assert anonymous.status_code == 401
    assert anonymous.json()["error"] == "unauthorized"

    reg, _, _ = _register(client)
    token = reg.json()["token"]
    allowed = client.post(
        "/api/v1/assistant/ask",
        json={"sessionId": "sess-req", "stepIndex": 1, "question": "电源怎么装"},
        headers=_auth(token),
    )
    assert allowed.status_code == 200
