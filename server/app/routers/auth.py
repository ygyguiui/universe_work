"""Account endpoints: register, login, logout, profile and records."""

from __future__ import annotations

from typing import Any, Literal

from fastapi import APIRouter, Depends, HTTPException, Query

from app import db
from app.deps import bearer_token, require_user
from app.models import (
    AccountResponse,
    LoginRequest,
    MeResponse,
    OkResponse,
    RecordsResponse,
    RegisterRequest,
)
from app.services import accounts
from app.services.accounts import AccountError

auth_router = APIRouter(prefix="/api/v1/auth", tags=["account"])
me_router = APIRouter(prefix="/api/v1/me", tags=["account"])


def _raise(exc: AccountError) -> HTTPException:
    return HTTPException(
        status_code=exc.status_code,
        detail={"error": exc.error, "detail": exc.message},
    )


@auth_router.post("/register", response_model=AccountResponse)
async def register(req: RegisterRequest) -> AccountResponse:
    """Create an account and return a bearer token."""
    try:
        result = accounts.register(req.username, req.password, req.displayName)
    except AccountError as exc:
        raise _raise(exc) from None
    return AccountResponse(**result)


@auth_router.post("/login", response_model=AccountResponse)
async def login(req: LoginRequest) -> AccountResponse:
    """Exchange username + password for a bearer token."""
    try:
        result = accounts.login(req.username, req.password)
    except AccountError as exc:
        raise _raise(exc) from None
    return AccountResponse(**result)


@auth_router.post("/logout", response_model=OkResponse)
async def logout(token: str | None = Depends(bearer_token)) -> OkResponse:
    """Revoke the current token (idempotent)."""
    accounts.logout(token)
    return OkResponse()


@auth_router.get("/me", response_model=MeResponse)
async def me(user: dict[str, Any] = Depends(require_user)) -> MeResponse:
    """Return the logged-in account and usage statistics."""
    try:
        return MeResponse(**accounts.profile(int(user["userId"])))
    except AccountError as exc:
        raise _raise(exc) from None


@me_router.get("/records", response_model=RecordsResponse)
async def my_records(
    limit: int = Query(default=50, ge=1, le=200),
    offset: int = Query(default=0, ge=0),
    type: Literal["ask", "explain", "finish"] | None = Query(default=None),
    user: dict[str, Any] = Depends(require_user),
) -> RecordsResponse:
    """List this account's persisted Q&A, explanation and finish records."""
    items, total = db.list_records(
        int(user["userId"]),
        limit=limit,
        offset=offset,
        record_type=type,
    )
    return RecordsResponse(items=items, total=total, limit=limit, offset=offset)
