"""FastAPI entry point.

Run:
    uvicorn app.main:app --host 127.0.0.1 --port 8000

OpenAPI:
    http://127.0.0.1:8000/docs
"""

from __future__ import annotations

from contextlib import asynccontextmanager

from fastapi import FastAPI, Request
from fastapi.encoders import jsonable_encoder
from fastapi.exceptions import RequestValidationError
from fastapi.middleware.cors import CORSMiddleware
from fastapi.responses import JSONResponse

from app.config import get_settings
from app.routers import assistant, health, session
from app.services.ai import close_ai_service, get_ai_service

settings = get_settings()


@asynccontextmanager
async def lifespan(_: FastAPI):
    await get_ai_service().startup()
    try:
        yield
    finally:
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
app.include_router(session.router)
app.include_router(health.router)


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
        "mockMode": settings.mock_mode,
    }
