"""FastAPI dependencies for optional / required account authentication."""

from __future__ import annotations

from typing import Any

from fastapi import Header, HTTPException

from app.config import get_settings
from app.services import accounts


def _extract_token(authorization: str | None) -> str | None:
    if not authorization:
        return None
    parts = authorization.split(" ", 1)
    if len(parts) != 2 or parts[0].lower() != "bearer":
        return None
    token = parts[1].strip()
    return token or None


def optional_user(authorization: str | None = Header(default=None)) -> dict[str, Any] | None:
    """Return the logged-in user, or None for anonymous callers.

    When REQUIRE_AUTH=true is configured, anonymous callers are rejected with
    401 instead of being allowed through.
    """
    token = _extract_token(authorization)
    user = accounts.authenticate(token)
    if user is None and get_settings().require_auth:
        raise HTTPException(
            status_code=401,
            detail={"error": "unauthorized", "detail": "需要登录：请先调用 /api/v1/auth/login"},
        )
    return user


def require_user(authorization: str | None = Header(default=None)) -> dict[str, Any]:
    token = _extract_token(authorization)
    user = accounts.authenticate(token)
    if user is None:
        raise HTTPException(
            status_code=401,
            detail={"error": "unauthorized", "detail": "缺少或无效的登录令牌"},
        )
    return user


def bearer_token(authorization: str | None = Header(default=None)) -> str | None:
    return _extract_token(authorization)


def require_admin(authorization: str | None = Header(default=None)) -> dict[str, Any]:
    """Only accounts flagged as admin may reach /api/v1/admin/*."""
    token = _extract_token(authorization)
    user = accounts.authenticate(token)
    if user is None:
        raise HTTPException(
            status_code=401,
            detail={"error": "unauthorized", "detail": "请先以管理员账号登录"},
        )
    if not user.get("isAdmin"):
        raise HTTPException(
            status_code=403,
            detail={"error": "forbidden", "detail": "需要管理员账号"},
        )
    return user
