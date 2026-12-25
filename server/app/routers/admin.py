"""Admin console API and the static page that drives it.

All endpoints under /api/v1/admin require an admin bearer token (the built-in
administrator is created on startup from ADMIN_USERNAME / ADMIN_PASSWORD).
The web console itself is a single self-contained HTML file served at /admin,
so it works on a LAN without any external CDN.
"""

from __future__ import annotations

import csv
import io
from pathlib import Path
from typing import Any, Literal

from fastapi import APIRouter, Depends, HTTPException, Query
from fastapi.responses import FileResponse, Response

from app import db
from app.deps import require_admin
from app.models import (
    AdminOverview,
    AdminRecordsResponse,
    AdminResetPasswordRequest,
    AdminUserItem,
    AdminUserUpdate,
    AdminUsersResponse,
    OkResponse,
)
from app.services import accounts
from app.services.accounts import AccountError

admin_router = APIRouter(prefix="/api/v1/admin", tags=["admin"])
page_router = APIRouter(include_in_schema=False)

_STATIC_DIR = Path(__file__).resolve().parent.parent / "static"


@page_router.get("/admin")
async def admin_page() -> FileResponse:
    """Serve the single-file admin console (login is enforced by the API)."""
    path = _STATIC_DIR / "admin.html"
    if not path.exists():
        raise HTTPException(
            status_code=404,
            detail={"error": "not_found", "detail": "admin.html 缺失"},
        )
    return FileResponse(path, media_type="text/html; charset=utf-8")


@admin_router.get("/overview", response_model=AdminOverview)
async def overview(_: dict[str, Any] = Depends(require_admin)) -> AdminOverview:
    return AdminOverview(**db.admin_overview())


@admin_router.get("/users", response_model=AdminUsersResponse)
async def users(
    q: str | None = Query(default=None, max_length=64),
    limit: int = Query(default=20, ge=1, le=200),
    offset: int = Query(default=0, ge=0),
    _: dict[str, Any] = Depends(require_admin),
) -> AdminUsersResponse:
    items, total = db.list_users(q=q, limit=limit, offset=offset)
    return AdminUsersResponse(items=items, total=total, limit=limit, offset=offset)


def _target_user(user_id: int) -> dict[str, Any]:
    user = db.get_user_by_id(user_id)
    if not user:
        raise HTTPException(
            status_code=404,
            detail={"error": "user_not_found", "detail": "账号不存在"},
        )
    return user


@admin_router.patch("/users/{user_id}", response_model=AdminUserItem)
async def update_user(
    user_id: int,
    req: AdminUserUpdate,
    admin: dict[str, Any] = Depends(require_admin),
) -> AdminUserItem:
    """Enable / disable an account or rename its display name."""
    target = _target_user(user_id)
    if req.disabled is True and int(target["id"]) == int(admin["userId"]):
        raise HTTPException(
            status_code=400,
            detail={"error": "cannot_disable_self", "detail": "不能停用当前登录的管理员账号"},
        )
    if req.displayName is not None:
        name = req.displayName.strip()
        if not name or len(name) > 32:
            raise HTTPException(
                status_code=422,
                detail={"error": "invalid_display_name", "detail": "昵称需为 1–32 个字符"},
            )
        db.update_user(user_id, display_name=name)
    if req.disabled is not None:
        db.update_user(user_id, disabled=bool(req.disabled))
    updated = db.get_admin_user(user_id)
    if not updated:
        raise HTTPException(
            status_code=404,
            detail={"error": "user_not_found", "detail": "账号不存在"},
        )
    return AdminUserItem(**updated)


@admin_router.post("/users/{user_id}/reset-password", response_model=OkResponse)
async def reset_password(
    user_id: int,
    req: AdminResetPasswordRequest,
    _: dict[str, Any] = Depends(require_admin),
) -> OkResponse:
    """Set a new password for an account and revoke its existing tokens."""
    _target_user(user_id)
    try:
        accounts.change_password(user_id, req.newPassword)
    except AccountError as exc:
        raise HTTPException(
            status_code=exc.status_code,
            detail={"error": exc.error, "detail": exc.message},
        ) from None
    return OkResponse()


@admin_router.delete("/users/{user_id}", response_model=OkResponse)
async def delete_user(
    user_id: int,
    admin: dict[str, Any] = Depends(require_admin),
) -> OkResponse:
    target = _target_user(user_id)
    if int(target["id"]) == int(admin["userId"]):
        raise HTTPException(
            status_code=400,
            detail={"error": "cannot_delete_self", "detail": "不能删除当前登录的管理员账号"},
        )
    db.delete_user(user_id)
    return OkResponse()


@admin_router.get("/records", response_model=AdminRecordsResponse)
async def records(
    type: Literal["ask", "explain", "finish"] | None = Query(default=None),
    userId: int | None = Query(default=None, ge=1),
    q: str | None = Query(default=None, max_length=128),
    limit: int = Query(default=20, ge=1, le=200),
    offset: int = Query(default=0, ge=0),
    _: dict[str, Any] = Depends(require_admin),
) -> AdminRecordsResponse:
    items, total = db.list_admin_records(
        record_type=type, user_id=userId, q=q, limit=limit, offset=offset
    )
    return AdminRecordsResponse(items=items, total=total, limit=limit, offset=offset)


_CSV_COLUMNS = [
    "id",
    "type",
    "createdAt",
    "userId",
    "username",
    "displayName",
    "stepIndex",
    "text",
    "response",
    "source",
    "fallback",
    "latencyMs",
]


def _csv_cell(value: Any) -> Any:
    """Neutralise spreadsheet formula injection (=, +, -, @ leading cells)."""
    if isinstance(value, str) and value[:1] in ("=", "+", "-", "@"):
        return "'" + value
    return value


@admin_router.get("/records/export.csv")
async def export_records(
    type: Literal["ask", "explain", "finish"] | None = Query(default=None),
    userId: int | None = Query(default=None, ge=1),
    q: str | None = Query(default=None, max_length=128),
    _: dict[str, Any] = Depends(require_admin),
) -> Response:
    rows = db.export_admin_records(record_type=type, user_id=userId, q=q)
    buffer = io.StringIO()
    writer = csv.writer(buffer)
    writer.writerow(_CSV_COLUMNS)
    for row in rows:
        writer.writerow([_csv_cell(row[column]) for column in _CSV_COLUMNS])
    # UTF-8 BOM so Excel on Windows opens Chinese text without mojibake.
    payload = "\ufeff" + buffer.getvalue()
    return Response(
        content=payload.encode("utf-8"),
        media_type="text/csv; charset=utf-8",
        headers={
            "Content-Disposition": 'attachment; filename="buildit-records.csv"',
            "X-Total-Rows": str(len(rows)),
        },
    )
