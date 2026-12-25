import logging
from typing import Any

from fastapi import APIRouter, Depends

from app import db
from app.deps import optional_user
from app.models import AskRequest, AskResponse, ExplainRequest, ExplainResponse
from app.services.ai import get_ai_service

router = APIRouter(prefix="/api/v1/assistant", tags=["assistant"])
logger = logging.getLogger(__name__)


@router.post("/ask", response_model=AskResponse)
async def ask(
    req: AskRequest,
    user: dict[str, Any] | None = Depends(optional_user),
) -> AskResponse:
    """Answer a player's question with current-step context."""
    resp = await get_ai_service().ask(req)
    try:
        db.record_ask(
            int(user["userId"]) if user else None,
            req.sessionId,
            req.stepIndex,
            req.question.strip(),
            resp.answer,
            resp.source,
            resp.fallback,
            resp.latencyMs,
            resp.model,
            resp.promptVersion,
        )
    except Exception:  # noqa: BLE001 - persistence must never break answering
        logger.exception("failed to persist ask record")
    return resp


@router.post("/explain", response_model=ExplainResponse)
async def explain(
    req: ExplainRequest,
    user: dict[str, Any] | None = Depends(optional_user),
) -> ExplainResponse:
    """Turn a deterministic rule violation into a human explanation."""
    resp = await get_ai_service().explain(req)
    try:
        db.record_explain(
            int(user["userId"]) if user else None,
            req.sessionId,
            req.stepIndex,
            req.errorType,
            req.partId,
            resp.explanation,
            resp.cause,
            resp.source,
            resp.fallback,
            resp.latencyMs,
            resp.model,
            resp.promptVersion,
        )
    except Exception:  # noqa: BLE001
        logger.exception("failed to persist explain record")
    return resp
