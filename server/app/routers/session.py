from fastapi import APIRouter

from app.models import FinishRequest, FinishResponse
from app.services.ai import get_ai_service

router = APIRouter(prefix="/api/v1/session", tags=["session"])


@router.post("/finish", response_model=FinishResponse)
async def finish(req: FinishRequest) -> FinishResponse:
    """Generate a personalized comment for the result screen."""
    return await get_ai_service().finish(req)
