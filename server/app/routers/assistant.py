from fastapi import APIRouter

from app.models import AskRequest, AskResponse, ExplainRequest, ExplainResponse
from app.services.ai import get_ai_service

router = APIRouter(prefix="/api/v1/assistant", tags=["assistant"])


@router.post("/ask", response_model=AskResponse)
async def ask(req: AskRequest) -> AskResponse:
    """Answer a player's question with current-step context."""
    return await get_ai_service().ask(req)


@router.post("/explain", response_model=ExplainResponse)
async def explain(req: ExplainRequest) -> ExplainResponse:
    """Turn a deterministic rule violation into a human explanation."""
    return await get_ai_service().explain(req)
