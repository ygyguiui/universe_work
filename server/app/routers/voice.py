"""Optional voice endpoints: TTS playback (SAPI) and speech-to-text (faster-whisper)."""

from __future__ import annotations

import asyncio
import logging
from typing import Any

from fastapi import APIRouter, Depends, HTTPException, Query, Request
from fastapi.responses import Response

from app.config import get_settings
from app.deps import optional_user
from app.models import TranscribeResponse
from app.services import voice as voice_service

router = APIRouter(prefix="/api/v1/assistant", tags=["voice"])
logger = logging.getLogger(__name__)

MAX_AUDIO_BYTES = 2_000_000


@router.get("/speak")
async def speak(
    text: str = Query(..., min_length=1, max_length=voice_service.MAX_TTS_CHARS),
    voice: str | None = Query(default=None, max_length=64),
    user: dict[str, Any] | None = Depends(optional_user),
) -> Response:
    """Synthesize an assistant reply to WAV (audio/wav) using the Windows zh-CN voice."""
    settings = get_settings()
    if not settings.tts_enabled:
        raise HTTPException(
            status_code=503,
            detail={"error": "tts_disabled", "detail": "语音播报已在服务端关闭（TTS_ENABLED=false）"},
        )
    cleaned = voice_service.clean_speech_text(text)
    if not cleaned:
        raise HTTPException(
            status_code=422,
            detail={"error": "empty_text", "detail": "朗读文本不能为空"},
        )
    try:
        wav, used_voice = await asyncio.to_thread(
            voice_service.synthesize, cleaned, voice or settings.tts_voice
        )
    except voice_service.VoiceUnavailable as exc:
        raise HTTPException(
            status_code=503,
            detail={"error": "tts_unavailable", "detail": str(exc)},
        ) from exc
    except Exception as exc:  # noqa: BLE001 - never break the chat over audio
        logger.exception("tts failed: %s", exc)
        raise HTTPException(
            status_code=503,
            detail={"error": "tts_failed", "detail": "语音合成失败，请查看后端日志"},
        ) from exc
    headers = {"Cache-Control": "public, max-age=86400"}
    if used_voice and used_voice.isascii():
        headers["X-TTS-Voice"] = used_voice
    return Response(content=wav, media_type="audio/wav", headers=headers)


@router.post("/transcribe", response_model=TranscribeResponse)
async def transcribe(
    request: Request,
    language: str | None = Query(default=None, max_length=16),
    user: dict[str, Any] | None = Depends(optional_user),
) -> TranscribeResponse:
    """Transcribe a raw 16 kHz mono WAV body (``Content-Type: audio/wav``) to Chinese text."""
    settings = get_settings()
    if not settings.asr_enabled:
        raise HTTPException(
            status_code=503,
            detail={"error": "asr_disabled", "detail": "语音识别已在服务端关闭（ASR_ENABLED=false）"},
        )
    if not voice_service.faster_whisper_installed():
        raise HTTPException(
            status_code=503,
            detail={"error": "asr_unavailable", "detail": voice_service.asr_install_hint()},
        )
    declared = request.headers.get("content-length")
    if declared and declared.isdigit() and int(declared) > MAX_AUDIO_BYTES:
        raise HTTPException(
            status_code=413,
            detail={"error": "audio_too_large", "detail": "音频文件过大（最长 10 秒）"},
        )
    data = await request.body()
    if len(data) > MAX_AUDIO_BYTES:
        raise HTTPException(
            status_code=413,
            detail={"error": "audio_too_large", "detail": "音频文件过大（最长 10 秒）"},
        )
    if len(data) < 44:
        raise HTTPException(
            status_code=422,
            detail={"error": "invalid_audio", "detail": "音频数据为空或不是 WAV 格式"},
        )
    try:
        text, detected, duration_ms = await asyncio.to_thread(
            voice_service.transcribe_wav_bytes, data, language or settings.asr_language
        )
    except ValueError as exc:
        raise HTTPException(
            status_code=422,
            detail={"error": "invalid_audio", "detail": str(exc)},
        ) from exc
    except voice_service.VoiceUnavailable as exc:
        raise HTTPException(
            status_code=503,
            detail={"error": "asr_unavailable", "detail": str(exc)},
        ) from exc
    except Exception as exc:  # noqa: BLE001
        logger.exception("transcribe failed: %s", exc)
        raise HTTPException(
            status_code=503,
            detail={"error": "asr_failed", "detail": "语音识别失败，请查看后端日志"},
        ) from exc
    return TranscribeResponse(text=text, language=detected, durationMs=duration_ms)
