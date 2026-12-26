"""Pydantic request/response models.

The API contract is deliberately small and stable.  New optional fields may be
added later; existing fields must not be renamed or removed without a version
bump.
"""

from typing import Any, Literal

from pydantic import BaseModel, Field

Source = Literal["ai", "cache", "fallback", "mock"]


class AskContext(BaseModel):
    installedParts: list[str] = Field(default_factory=list)
    lastError: str | None = None


class AskRequest(BaseModel):
    sessionId: str = Field(min_length=1, max_length=64)
    stepIndex: int = Field(ge=1, le=8)
    question: str = Field(min_length=1, max_length=500)
    context: AskContext = Field(default_factory=AskContext)


class AskResponse(BaseModel):
    answer: str
    source: Source
    fallback: bool
    latencyMs: int
    model: str
    promptVersion: str


class ExplainRequest(BaseModel):
    sessionId: str = Field(min_length=1, max_length=64)
    stepIndex: int = Field(ge=1, le=8)
    errorType: str = Field(min_length=1, max_length=64)
    partId: str = Field(min_length=1, max_length=64)


class ExplainResponse(BaseModel):
    explanation: str
    cause: str
    source: Source
    fallback: bool
    latencyMs: int
    model: str
    promptVersion: str


class ErrorItem(BaseModel):
    stepIndex: int = Field(ge=1, le=8)
    errorType: str = Field(min_length=1, max_length=64)
    partId: str | None = None


class FinishRequest(BaseModel):
    sessionId: str = Field(min_length=1, max_length=64)
    score: int = Field(ge=0, le=100)
    durationSec: int = Field(ge=0)
    errors: list[ErrorItem] = Field(default_factory=list)


class FinishResponse(BaseModel):
    comment: str
    tips: list[str]
    source: Source
    fallback: bool
    latencyMs: int
    model: str
    promptVersion: str


class TranscribeResponse(BaseModel):
    """Result of POST /api/v1/assistant/transcribe (optional voice input)."""

    text: str
    language: str = ""
    durationMs: int = 0


class HealthResponse(BaseModel):
    status: Literal["ok", "degraded"]
    model: str
    ollamaReachable: bool
    modelAvailable: bool
    warmedUp: bool
    avgLatencyMs: int
    queueDepth: int
    mockMode: bool
    promptVersion: str


class ErrorResponse(BaseModel):
    ok: bool = False
    error: str
    detail: str | None = None


# ---------------------------------------------------------------------------
# Accounts and persisted records (added 2026-12-19)
# ---------------------------------------------------------------------------


class RegisterRequest(BaseModel):
    username: str = Field(min_length=3, max_length=32, pattern=r"^[A-Za-z0-9_]+$")
    password: str = Field(min_length=6, max_length=128)
    displayName: str = Field(default="", max_length=32)


class LoginRequest(BaseModel):
    username: str = Field(min_length=1, max_length=32)
    password: str = Field(min_length=1, max_length=128)


class AccountResponse(BaseModel):
    userId: int
    username: str
    displayName: str
    token: str
    expiresAt: str
    isAdmin: bool = False


class UserStats(BaseModel):
    askCount: int
    explainCount: int
    finishCount: int
    bestScore: int | None = None
    lastScore: int | None = None
    lastActiveAt: str | None = None


class MeResponse(BaseModel):
    userId: int
    username: str
    displayName: str
    createdAt: str
    isAdmin: bool = False
    stats: UserStats


class RecordItem(BaseModel):
    type: Literal["ask", "explain", "finish"]
    id: int
    createdAt: str
    stepIndex: int | None = None
    text: str
    response: str
    source: str
    fallback: bool
    latencyMs: int


class RecordsResponse(BaseModel):
    items: list[RecordItem]
    total: int
    limit: int
    offset: int


class OkResponse(BaseModel):
    ok: bool = True


# Admin console (added 2026-12-19)
class AdminUserItem(BaseModel):
    userId: int
    username: str
    displayName: str
    isAdmin: bool
    disabled: bool
    createdAt: str
    askCount: int
    explainCount: int
    finishCount: int
    bestScore: int | None = None
    lastActiveAt: str | None = None


class AdminUsersResponse(BaseModel):
    items: list[AdminUserItem]
    total: int
    limit: int
    offset: int


class AdminUserUpdate(BaseModel):
    disabled: bool | None = None
    displayName: str | None = None


class AdminResetPasswordRequest(BaseModel):
    newPassword: str


class AdminRecordItem(BaseModel):
    type: Literal["ask", "explain", "finish"]
    id: int
    userId: int | None = None
    username: str | None = None
    displayName: str | None = None
    createdAt: str
    stepIndex: int | None = None
    text: str
    response: str
    source: str
    fallback: bool
    latencyMs: int


class AdminRecordsResponse(BaseModel):
    items: list[AdminRecordItem]
    total: int
    limit: int
    offset: int


class AdminOverview(BaseModel):
    totalUsers: int
    activeUsers: int
    disabledUsers: int
    adminUsers: int
    totalRecords: int
    askCount: int
    explainCount: int
    finishCount: int
    anonymousRecords: int
    fallbackCount: int
    fallbackRate: float
    avgLatencyMs: float
    todayRecords: int
    todayUsers: int
    last7Days: list[dict[str, Any]]
    sourceBreakdown: dict[str, int]
    recentUsers: list[AdminUserItem]
