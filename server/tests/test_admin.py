"""Admin console tests: auth, overview, user management, records, CSV export."""

from __future__ import annotations

import uuid

ADMIN_USER = "admin"
ADMIN_PASS = "admin-test-pass"


def _name(prefix: str = "u") -> str:
    return f"{prefix}_{uuid.uuid4().hex[:10]}"


def _auth(token: str) -> dict[str, str]:
    return {"Authorization": f"Bearer {token}"}


def _admin_token(client) -> str:
    resp = client.post("/api/v1/auth/login", json={"username": ADMIN_USER, "password": ADMIN_PASS})
    assert resp.status_code == 200, resp.text
    body = resp.json()
    assert body["isAdmin"] is True
    return body["token"]


def _register(client, password: str = "secret123"):
    username = _name()
    resp = client.post(
        "/api/v1/auth/register",
        json={"username": username, "password": password, "displayName": "同学"},
    )
    assert resp.status_code == 200, resp.text
    return resp.json(), username, password


def test_admin_page_is_served(client):
    resp = client.get("/admin")
    assert resp.status_code == 200
    assert "text/html" in resp.headers["content-type"]
    assert "BuildIt VR 管理后台" in resp.text
    assert "/api/v1/admin/overview" in resp.text
    # Self-contained: no external CDN dependency on a LAN without internet.
    assert "http://" not in resp.text and "https://" not in resp.text


def test_admin_endpoints_require_admin_role(client):
    anonymous = client.get("/api/v1/admin/overview")
    assert anonymous.status_code == 401
    assert anonymous.json()["error"] == "unauthorized"

    user, _, _ = _register(client)
    forbidden = client.get("/api/v1/admin/overview", headers=_auth(user["token"]))
    assert forbidden.status_code == 403
    assert forbidden.json()["error"] == "forbidden"

    assert client.get("/api/v1/admin/users", headers=_auth(user["token"])).status_code == 403
    assert client.get("/api/v1/admin/records", headers=_auth(user["token"])).status_code == 403
    assert client.get("/api/v1/admin/records/export.csv", headers=_auth(user["token"])).status_code == 403


def test_admin_login_returns_is_admin_flag(client):
    resp = client.post("/api/v1/auth/login", json={"username": ADMIN_USER, "password": ADMIN_PASS})
    assert resp.status_code == 200
    assert resp.json()["isAdmin"] is True

    wrong = client.post("/api/v1/auth/login", json={"username": ADMIN_USER, "password": "nope-nope"})
    assert wrong.status_code == 401

    user, _, _ = _register(client)
    assert user["isAdmin"] is False
    me = client.get("/api/v1/auth/me", headers=_auth(user["token"])).json()
    assert me["isAdmin"] is False


def test_overview_counts_users_and_records(client):
    admin = _admin_token(client)
    user, _, _ = _register(client)
    token = user["token"]
    for index in range(2):
        assert client.post(
            "/api/v1/assistant/ask",
            json={"sessionId": f"sess-ov-{index}", "stepIndex": 1, "question": f"概览问题{index}"},
            headers=_auth(token),
        ).status_code == 200
    assert client.post(
        "/api/v1/assistant/explain",
        json={"sessionId": "sess-ov-e", "stepIndex": 2, "errorType": "missing_part", "partId": "ram"},
        headers=_auth(token),
    ).status_code == 200
    assert client.post(
        "/api/v1/session/finish",
        json={"sessionId": "sess-ov-e", "score": 90, "durationSec": 300, "errors": []},
        headers=_auth(token),
    ).status_code == 200

    data = client.get("/api/v1/admin/overview", headers=_auth(admin)).json()
    assert data["totalUsers"] >= 2  # admin + the new user
    assert data["adminUsers"] >= 1
    assert data["askCount"] >= 2 and data["explainCount"] >= 1 and data["finishCount"] >= 1
    assert data["totalRecords"] == data["askCount"] + data["explainCount"] + data["finishCount"]
    assert data["todayRecords"] >= 4
    assert data["todayUsers"] >= 1
    assert data["sourceBreakdown"].get("mock", 0) >= 4
    assert 0.0 <= data["fallbackRate"] <= 1.0
    assert data["avgLatencyMs"] >= 0
    assert len(data["last7Days"]) == 7
    assert sum(day["ask"] + day["explain"] + day["finish"] for day in data["last7Days"]) >= 4
    assert len(data["recentUsers"]) >= 1
    assert all("username" in u and "isAdmin" in u for u in data["recentUsers"])


def test_users_list_search_and_stats(client):
    admin = _admin_token(client)
    user, username, _ = _register(client)
    token = user["token"]
    client.post(
        "/api/v1/assistant/ask",
        json={"sessionId": "sess-ul-1", "stepIndex": 1, "question": "列表问题"},
        headers=_auth(token),
    )
    client.post(
        "/api/v1/session/finish",
        json={"sessionId": "sess-ul-1", "score": 77, "durationSec": 100, "errors": []},
        headers=_auth(token),
    )

    listing = client.get("/api/v1/admin/users?limit=200", headers=_auth(admin)).json()
    assert listing["total"] >= 2
    found = next(item for item in listing["items"] if item["username"] == username)
    assert found["userId"] == user["userId"]
    assert found["askCount"] == 1
    assert found["finishCount"] == 1
    assert found["bestScore"] == 77
    assert found["disabled"] is False
    assert found["isAdmin"] is False
    assert found["lastActiveAt"]

    searched = client.get(f"/api/v1/admin/users?q={username}", headers=_auth(admin)).json()
    assert searched["total"] == 1
    assert searched["items"][0]["username"] == username

    page = client.get("/api/v1/admin/users?limit=1&offset=0", headers=_auth(admin)).json()
    assert len(page["items"]) == 1 and page["limit"] == 1


def test_disable_and_enable_user(client):
    admin = _admin_token(client)
    user, username, password = _register(client)
    token = user["token"]

    # The admin cannot disable itself.
    self_disable = client.patch(
        f"/api/v1/admin/users/{_admin_id(client, admin)}",
        json={"disabled": True},
        headers=_auth(admin),
    )
    assert self_disable.status_code == 400
    assert self_disable.json()["error"] == "cannot_disable_self"

    off = client.patch(
        f"/api/v1/admin/users/{user['userId']}",
        json={"disabled": True},
        headers=_auth(admin),
    )
    assert off.status_code == 200
    assert off.json()["disabled"] is True

    # Existing token is revoked and login is refused while disabled.
    assert client.get("/api/v1/auth/me", headers=_auth(token)).status_code == 401
    login = client.post("/api/v1/auth/login", json={"username": username, "password": password})
    assert login.status_code == 403
    assert login.json()["error"] == "account_disabled"

    on = client.patch(
        f"/api/v1/admin/users/{user['userId']}",
        json={"disabled": False},
        headers=_auth(admin),
    )
    assert on.status_code == 200
    assert on.json()["disabled"] is False
    relogin = client.post("/api/v1/auth/login", json={"username": username, "password": password})
    assert relogin.status_code == 200


def test_rename_reset_password_and_delete_user(client):
    admin = _admin_token(client)
    user, username, password = _register(client)
    token = user["token"]

    renamed = client.patch(
        f"/api/v1/admin/users/{user['userId']}",
        json={"displayName": "新昵称"},
        headers=_auth(admin),
    )
    assert renamed.status_code == 200
    assert renamed.json()["displayName"] == "新昵称"

    weak = client.post(
        f"/api/v1/admin/users/{user['userId']}/reset-password",
        json={"newPassword": "123"},
        headers=_auth(admin),
    )
    assert weak.status_code == 422
    assert weak.json()["error"] == "weak_password"

    reset = client.post(
        f"/api/v1/admin/users/{user['userId']}/reset-password",
        json={"newPassword": "newpass456"},
        headers=_auth(admin),
    )
    assert reset.status_code == 200
    # Old token revoked, old password rejected, new password accepted.
    assert client.get("/api/v1/auth/me", headers=_auth(token)).status_code == 401
    assert client.post("/api/v1/auth/login", json={"username": username, "password": password}).status_code == 401
    fresh = client.post("/api/v1/auth/login", json={"username": username, "password": "newpass456"})
    assert fresh.status_code == 200

    # Self deletion is refused.
    self_delete = client.delete(
        f"/api/v1/admin/users/{_admin_id(client, admin)}", headers=_auth(admin)
    )
    assert self_delete.status_code == 400
    assert self_delete.json()["error"] == "cannot_delete_self"

    deleted = client.delete(f"/api/v1/admin/users/{user['userId']}", headers=_auth(admin))
    assert deleted.status_code == 200
    assert deleted.json()["ok"] is True
    assert client.delete(
        f"/api/v1/admin/users/{user['userId']}", headers=_auth(admin)
    ).status_code == 404
    assert client.post("/api/v1/auth/login", json={"username": username, "password": "newpass456"}).status_code == 401


def _admin_id(client, token: str) -> int:
    return client.get("/api/v1/auth/me", headers=_auth(token)).json()["userId"]


def test_admin_records_filter_and_pagination(client):
    admin = _admin_token(client)
    user, username, _ = _register(client)
    token = user["token"]
    marker = _name("mark")
    for index in range(3):
        client.post(
            "/api/v1/assistant/ask",
            json={"sessionId": f"sess-ar-{index}", "stepIndex": 3, "question": f"{marker} 问题{index}"},
            headers=_auth(token),
        )
    client.post(
        "/api/v1/session/finish",
        json={"sessionId": "sess-ar-f", "score": 66, "durationSec": 120, "errors": []},
        headers=_auth(token),
    )

    by_user = client.get(
        f"/api/v1/admin/records?userId={user['userId']}&limit=200", headers=_auth(admin)
    ).json()
    assert by_user["total"] == 4
    assert all(item["username"] == username for item in by_user["items"])
    assert all(item["displayName"] == "同学" for item in by_user["items"])

    by_type = client.get(
        f"/api/v1/admin/records?userId={user['userId']}&type=finish", headers=_auth(admin)
    ).json()
    assert by_type["total"] == 1
    assert by_type["items"][0]["type"] == "finish"
    assert "score=66" in by_type["items"][0]["text"]

    by_q = client.get(
        f"/api/v1/admin/records?q={marker}&limit=200", headers=_auth(admin)
    ).json()
    assert by_q["total"] == 3
    assert all(marker in item["text"] for item in by_q["items"])

    paged = client.get(
        f"/api/v1/admin/records?userId={user['userId']}&type=ask&limit=2&offset=1",
        headers=_auth(admin),
    ).json()
    assert paged["total"] == 3
    assert len(paged["items"]) == 2
    assert paged["limit"] == 2 and paged["offset"] == 1


def test_admin_records_export_csv(client):
    admin = _admin_token(client)
    user, username, _ = _register(client)
    token = user["token"]
    marker = _name("csv")
    client.post(
        "/api/v1/assistant/ask",
        json={"sessionId": "sess-csv-1", "stepIndex": 1, "question": f"{marker} 怎么装"},
        headers=_auth(token),
    )
    # A leading '=' must be neutralised so Excel does not treat it as a formula.
    client.post(
        "/api/v1/assistant/ask",
        json={"sessionId": "sess-csv-2", "stepIndex": 1, "question": "=1+1"},
        headers=_auth(token),
    )

    resp = client.get(
        f"/api/v1/admin/records/export.csv?q={marker}", headers=_auth(admin)
    )
    assert resp.status_code == 200
    assert "text/csv" in resp.headers["content-type"]
    assert "attachment" in resp.headers["content-disposition"]
    text = resp.content.decode("utf-8")
    assert text.startswith("\ufeff")
    lines = text.strip().splitlines()
    assert lines[0].lstrip("\ufeff").startswith("id,type,createdAt,userId,username")
    assert len(lines) == 2
    assert username in lines[1]
    assert marker in lines[1]

    formula = client.get(
        "/api/v1/admin/records/export.csv?q=%3D1%2B1", headers=_auth(admin)
    )
    assert formula.status_code == 200
    assert "'=1+1" in formula.content.decode("utf-8")

    all_rows = client.get(
        f"/api/v1/admin/records/export.csv?userId={user['userId']}", headers=_auth(admin)
    )
    assert all_rows.headers["x-total-rows"] == "2"


def test_old_database_is_migrated_with_admin_columns(tmp_path, monkeypatch):
    """A database created before the admin console must gain the new columns."""
    import sqlite3

    from app import db
    from app.config import Settings

    legacy = tmp_path / "legacy.db"
    conn = sqlite3.connect(legacy)
    conn.executescript(
        """
        CREATE TABLE users (
          id INTEGER PRIMARY KEY AUTOINCREMENT,
          username TEXT NOT NULL UNIQUE COLLATE NOCASE,
          display_name TEXT NOT NULL DEFAULT '',
          password_hash TEXT NOT NULL,
          password_salt TEXT NOT NULL,
          created_at TEXT NOT NULL
        );
        INSERT INTO users (username, display_name, password_hash, password_salt, created_at)
        VALUES ('olduser', '老用户', 'hash', 'salt', '2026-12-01T00:00:00+00:00');
        """
    )
    conn.commit()
    conn.close()

    fake = Settings(admin_username="admin", admin_password="pw123456")
    monkeypatch.setattr(db, "get_settings", lambda: fake)
    monkeypatch.setattr(db, "_ready_paths", set())
    # Point the connection at the legacy file without touching global settings.
    monkeypatch.setattr(type(fake), "db_file", property(lambda self: legacy))

    with db.connect() as c:
        columns = {row["name"] for row in c.execute("PRAGMA table_info(users)")}
        assert {"is_admin", "disabled"} <= columns
        row = dict(c.execute("SELECT * FROM users WHERE username = 'olduser'").fetchone())
    assert row["is_admin"] == 0 and row["disabled"] == 0


def test_ensure_admin_syncs_password_from_settings(client, monkeypatch):
    """Changing ADMIN_PASSWORD and restarting must update the admin password."""
    from app.config import Settings
    from app.services import accounts

    monkeypatch.setattr(
        accounts, "get_settings", lambda: Settings(admin_username="admin", admin_password="rotated-pass-789")
    )
    accounts.ensure_admin()

    assert client.post(
        "/api/v1/auth/login", json={"username": "admin", "password": ADMIN_PASS}
    ).status_code == 401
    ok = client.post("/api/v1/auth/login", json={"username": "admin", "password": "rotated-pass-789"})
    assert ok.status_code == 200
    assert ok.json()["isAdmin"] is True

    # Restore the shared fixture password for any later test in this session.
    monkeypatch.undo()
    accounts.ensure_admin()
    assert client.post(
        "/api/v1/auth/login", json={"username": "admin", "password": ADMIN_PASS}
    ).status_code == 200
