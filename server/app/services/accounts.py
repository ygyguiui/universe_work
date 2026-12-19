"""Account service: registration, password hashing and bearer tokens.

Passwords are stored as PBKDF2-HMAC-SHA256 hashes with a per-user random salt
(stdlib only, no extra dependency).  Tokens are opaque random strings kept in
SQLite, so revoking a token is a single DELETE.
"""

from __future__ import annotations

import hashlib
import hmac
import re
import secrets
import sqlite3
from datetime import datetime, timedelta, timezone
from typing import Any

from app import db
from app.config import get_settings

PBKDF2_ITERATIONS = 120_000
USERNAME_RE = re.compile(r"^[A-Za-z0-9_]{3,32}$")


class AccountError(Exception):
    def __init__(self, status_code: int, error: str, message: str) -> None:
        super().__init__(message)
        self.status_code = status_code
        self.error = error
        self.message = message


def _now() -> datetime:
    return datetime.now(timezone.utc)


def _iso(dt: datetime) -> str:
    return dt.isoformat(timespec="seconds")


def hash_password(password: str, salt: str | None = None) -> tuple[str, str]:
    salt_hex = salt or secrets.token_hex(16)
    digest = hashlib.pbkdf2_hmac(
        "sha256",
        password.encode("utf-8"),
        bytes.fromhex(salt_hex),
        PBKDF2_ITERATIONS,
    ).hex()
    return digest, salt_hex


def verify_password(password: str, salt_hex: str, expected_hash: str) -> bool:
    digest, _ = hash_password(password, salt_hex)
    return hmac.compare_digest(digest, expected_hash)


def _issue_token(user_id: int) -> tuple[str, str]:
    settings = get_settings()
    now = _now()
    expires = now + timedelta(days=settings.token_ttl_days)
    token = secrets.token_urlsafe(32)
    db.save_token(token, user_id, _iso(now), _iso(expires))
    return token, _iso(expires)


def _public(user: dict[str, Any]) -> dict[str, Any]:
    return {
        "userId": int(user["id"]),
        "username": user["username"],
        "displayName": user["display_name"] or user["username"],
        "createdAt": user["created_at"],
        "isAdmin": bool(user.get("is_admin", 0)),
    }


def register(username: str, password: str, display_name: str = "") -> dict[str, Any]:
    username = username.strip()
    if not USERNAME_RE.match(username):
        raise AccountError(422, "invalid_username", "用户名需为 3–32 位字母、数字或下划线")
    if len(password) < 6:
        raise AccountError(422, "weak_password", "密码至少 6 位")
    if len(password) > 128:
        raise AccountError(422, "invalid_password", "密码不能超过 128 位")
    display = display_name.strip() or username
    if len(display) > 32:
        raise AccountError(422, "invalid_display_name", "昵称不能超过 32 个字符")

    digest, salt = hash_password(password)
    try:
        user_id = db.create_user(username, display, digest, salt, _iso(_now()))
    except sqlite3.IntegrityError:
        raise AccountError(409, "username_taken", "用户名已被占用") from None

    token, expires_at = _issue_token(user_id)
    user = db.get_user_by_id(user_id) or {}
    result = _public(user)
    result.update({"token": token, "expiresAt": expires_at})
    return result


def login(username: str, password: str) -> dict[str, Any]:
    user = db.get_user_by_username(username.strip())
    # Always run the hash once so "user not found" and "wrong password" cost
    # roughly the same time.
    stored_hash = user["password_hash"] if user else "0" * 64
    stored_salt = user["password_salt"] if user else "00" * 16
    ok = verify_password(password, stored_salt, stored_hash)
    if not user or not ok:
        raise AccountError(401, "invalid_credentials", "用户名或密码错误")
    if user.get("disabled"):
        raise AccountError(403, "account_disabled", "账号已被管理员停用")
    token, expires_at = _issue_token(int(user["id"]))
    result = _public(user)
    result.update({"token": token, "expiresAt": expires_at})
    return result


def authenticate(token: str | None) -> dict[str, Any] | None:
    if not token:
        return None
    row = db.get_token(token)
    if not row:
        return None
    if row["expires_at"] <= _iso(_now()):
        db.delete_token(token)
        return None
    user = db.get_user_by_id(int(row["user_id"]))
    if not user or user.get("disabled"):
        return None
    return _public(user)


def logout(token: str | None) -> None:
    if token:
        db.delete_token(token)


def profile(user_id: int) -> dict[str, Any]:
    user = db.get_user_by_id(user_id)
    if not user:
        raise AccountError(401, "unauthorized", "账号不存在或已失效")
    result = _public(user)
    result["stats"] = db.user_stats(user_id)
    return result


# ---------------------------------------------------------------------------
# administration
# ---------------------------------------------------------------------------

def ensure_admin() -> dict[str, Any]:
    """Make sure the configured administrator account exists.

    Called on startup.  If ``ADMIN_PASSWORD`` is empty a random password is
    generated once and written to ``data/ADMIN_PASSWORD.txt`` next to the
    SQLite file so the operator can log in to the web console.
    """
    settings = get_settings()
    username = (settings.admin_username or "admin").strip() or "admin"
    existing = db.get_user_by_username(username)
    if existing and existing.get("is_admin"):
        # Keep the password in sync with ADMIN_PASSWORD when it is configured:
        # changing .env and restarting is the documented way to recover a
        # forgotten admin password.  Only touch the row when it actually
        # differs, so ordinary restarts do not revoke admin tokens.
        configured = settings.admin_password or ""
        if configured and not verify_password(
            configured, existing["password_salt"], existing["password_hash"]
        ):
            digest, salt = hash_password(configured)
            db.update_user_password(int(existing["id"]), digest, salt)
        return _public(existing)

    password = settings.admin_password or ""
    generated = False
    if not password:
        password = secrets.token_urlsafe(12)
        generated = True
    digest, salt = hash_password(password)

    if existing:
        db.update_user_password(int(existing["id"]), digest, salt)
        db.set_user_admin(int(existing["id"]), True)
        user_id = int(existing["id"])
    else:
        user_id = db.create_user(username, "管理员", digest, salt, _iso(_now()))
        db.set_user_admin(user_id, True)

    if generated:
        try:
            path = settings.db_file.parent / "ADMIN_PASSWORD.txt"
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_text(
                f"username={username}\npassword={password}\n"
                "（首次启动时自动生成；修改 .env 的 ADMIN_PASSWORD 并重启后以新密码为准）\n",
                encoding="utf-8",
            )
        except OSError:
            pass

    user = db.get_user_by_id(user_id) or {}
    return _public(user)


def change_password(user_id: int, new_password: str) -> None:
    if len(new_password) < 6:
        raise AccountError(422, "weak_password", "密码至少 6 位")
    if len(new_password) > 128:
        raise AccountError(422, "invalid_password", "密码不能超过 128 位")
    digest, salt = hash_password(new_password)
    db.update_user_password(user_id, digest, salt)
