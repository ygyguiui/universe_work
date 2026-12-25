from fastapi import APIRouter

from app.models import HealthResponse
from app.services.ai import get_ai_service

router = APIRouter(prefix="/api/v1", tags=["health"])


@router.get("/health", response_model=HealthResponse)
async def health() -> HealthResponse:
    """Report backend, Ollama and queue status."""
    return await get_ai_service().health()
