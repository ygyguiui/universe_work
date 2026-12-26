"""FastAPI entry point.

Run:
    uvicorn app.main:app --host 127.0.0.1 --port 8000

OpenAPI:
    http://127.0.0.1:8000/docs
"""

from __future__ import annotations

import asyncio
import sys
from contextlib import asynccontextmanager

from fastapi import FastAPI, Request
from fastapi.encoders import jsonable_encoder
from fastapi.exceptions import RequestValidationError
from fastapi.middleware.cors import CORSMiddleware
from fastapi.responses import JSONResponse
from starlette.exceptions import HTTPException as StarletteHTTPException

from app.config import get_settings
from app.routers import admin, assistant, auth, health, session, voice
from app.services import accounts
from app.services import voice as voice_service
from app.services.ai import close_ai_service, get_ai_service

settings = get_settings()


@asynccontextmanager
async def lifespan(_: FastAPI):
    # Make sure the built-in administrator for /admin exists before serving.
    accounts.ensure_admin()
    await get_ai_service().startup()
    # Preload the optional Whisper model in the background so the first voice question is fast.
    warm_task = None
    if "pytest" not in sys.modules and settings.asr_enabled and voice_service.faster_whisper_installed():
        warm_task = asyncio.create_task(asyncio.to_thread(voice_service.warmup_asr))
    try:
        yield
    finally:
        if warm_task is not None and not warm_task.done():
            warm_task.cancel()
        await close_ai_service()


app = FastAPI(
    title=settings.app_name,
    version=settings.app_version,
    description=(
        "Local AI teaching assistant for the BuildIt VR PC assembly simulator. "
        "Deterministic assembly rules live in Unity; this service only explains "
        "and answers questions."
    ),
    lifespan=lifespan,
)

app.add_middleware(
    CORSMiddleware,
    allow_origins=settings.cors_origins,
    allow_credentials=False,
    allow_methods=["*"],
    allow_headers=["*"],
)

app.include_router(assistant.router)
app.include_router(voice.router)
app.include_router(session.router)
app.include_router(health.router)
app.include_router(auth.auth_router)
app.include_router(auth.me_router)
app.include_router(admin.admin_router)
app.include_router(admin.page_router)


@app.exception_handler(StarletteHTTPException)
async def http_exception_handler(_: Request, exc: StarletteHTTPException):
    detail = exc.detail
    if isinstance(detail, dict) and "error" in detail:
        content = {"ok": False, "error": detail["error"], "detail": detail.get("detail")}
    else:
        content = {"ok": False, "error": "http_error", "detail": str(detail)}
    return JSONResponse(
        status_code=exc.status_code,
        content=content,
        headers=getattr(exc, "headers", None),
    )


@app.exception_handler(RequestValidationError)
async def validation_exception_handler(_: Request, exc: RequestValidationError):
    return JSONResponse(
        status_code=422,
        content={
            "ok": False,
            "error": "validation_error",
            "detail": jsonable_encoder(exc.errors()),
        },
    )


@app.exception_handler(Exception)
async def unhandled_exception_handler(_: Request, exc: Exception):
    return JSONResponse(
        status_code=500,
        content={
            "ok": False,
            "error": "internal_error",
            "detail": str(exc),
        },
    )


@app.get("/", tags=["meta"])
async def root():
    return {
        "name": settings.app_name,
        "version": settings.app_version,
        "docs": "/docs",
        "health": "/api/v1/health",
        "accounts": "/api/v1/auth/login",
        "admin": "/admin",
        "mockMode": settings.mock_mode,
    }
