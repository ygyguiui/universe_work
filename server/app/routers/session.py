import logging
from typing import Any

from fastapi import APIRouter, Depends

from app import db
from app.deps import optional_user
from app.models import FinishRequest, FinishResponse
from app.services.ai import get_ai_service

router = APIRouter(prefix="/api/v1/session", tags=["session"])
logger = logging.getLogger(__name__)


@router.post("/finish", response_model=FinishResponse)
async def finish(
    req: FinishRequest,
    user: dict[str, Any] | None = Depends(optional_user),
) -> FinishResponse:
    """Generate a personalized comment for the result screen."""
    resp = await get_ai_service().finish(req)
    try:
        db.record_finish(
            int(user["userId"]) if user else None,
            req.sessionId,
            req.score,
            req.durationSec,
            [item.model_dump() for item in req.errors],
            resp.comment,
            resp.tips,
            resp.source,
            resp.fallback,
            resp.latencyMs,
            resp.model,
            resp.promptVersion,
        )
    except Exception:  # noqa: BLE001 - persistence must never break answering
        logger.exception("failed to persist finish record")
    return resp
