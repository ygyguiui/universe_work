"""Optional voice I/O for the AI teaching assistant.

TTS (``/api/v1/assistant/speak``) uses the built-in Windows SAPI voice through
PowerShell ``System.Speech`` — no extra pip packages and no model download.
ASR (``/api/v1/assistant/transcribe``) uses ``faster-whisper`` when it is
installed; otherwise the endpoint reports a clear "asr_unavailable" error so the
rest of the assistant keeps working with text input.

Both helpers are synchronous/CPU-bound; the router runs them through
``asyncio.to_thread`` and the module-level locks serialize concurrent calls.
"""

from __future__ import annotations

import hashlib
import importlib.util
import io
import logging
import os
import subprocess
import tempfile
import threading
import wave
from pathlib import Path

from app.config import BASE_DIR, get_settings

logger = logging.getLogger(__name__)

MAX_TTS_CHARS = 240
MAX_ASR_SECONDS = 30.0
MIN_ASR_SECONDS = 0.2
TTS_CACHE_KEEP = 200

_tts_lock = threading.Lock()
_asr_lock = threading.Lock()
_asr_model = None

_SAPI_SCRIPT = r"""
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Speech
$text = [System.IO.File]::ReadAllText($env:SF_TTS_TEXT, [System.Text.Encoding]::UTF8)
$synth = New-Object System.Speech.Synthesis.SpeechSynthesizer
$voiceName = $env:SF_TTS_VOICE
if ([string]::IsNullOrWhiteSpace($voiceName)) {
  $zh = $synth.GetInstalledVoices() | Where-Object { $_.Enabled -and $_.VoiceInfo.Culture.Name -like 'zh*' } | Select-Object -First 1
  if ($zh) { $voiceName = $zh.VoiceInfo.Name }
}
if ([string]::IsNullOrWhiteSpace($voiceName)) { throw 'NO_ZH_VOICE' }
$synth.SelectVoice($voiceName)
$synth.Rate = 1
$synth.SetOutputToWaveFile($env:SF_TTS_OUT)
$synth.Speak($text)
$synth.Dispose()
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
Write-Output $voiceName
"""


class VoiceUnavailable(RuntimeError):
    """Raised when the local TTS/ASR stack is missing or fails to start."""


def clean_speech_text(text: str) -> str:
    """Collapse whitespace/newlines and strip markdown noise before synthesis."""
    cleaned = " ".join((text or "").replace("*", "").replace("`", "").split())
    return cleaned.strip()[:MAX_TTS_CHARS]


# ---------------------------------------------------------------------------
# Text-to-speech (Windows SAPI / System.Speech)
# ---------------------------------------------------------------------------


def tts_available() -> bool:
    return os.name == "nt"


def _tts_cache_dir() -> Path:
    path = Path(get_settings().tts_cache_dir)
    if not path.is_absolute():
        path = BASE_DIR / path
    path.mkdir(parents=True, exist_ok=True)
    return path


def _trim_cache(cache_dir: Path, keep: int = TTS_CACHE_KEEP) -> None:
    try:
        wavs = sorted(cache_dir.glob("*.wav"), key=lambda p: p.stat().st_mtime, reverse=True)
        for old in wavs[keep:]:
            try:
                old.unlink()
            except OSError:
                pass
    except OSError:
        pass


def synthesize(text: str, voice: str = "") -> tuple[bytes, str]:
    """Render ``text`` to 16-bit WAV bytes using the first installed zh-CN voice.

    Results are cached under ``data/tts_cache/<sha1>.wav`` so repeated answers
    (cache hits / common errors) replay instantly.
    """
    if os.name != "nt":
        raise VoiceUnavailable("语音播报当前只支持 Windows 的 System.Speech（SAPI）语音")
    cleaned = clean_speech_text(text)
    if not cleaned:
        raise VoiceUnavailable("没有可朗读的文本")
    settings = get_settings()
    requested = (voice or settings.tts_voice or "").strip()
    cache_dir = _tts_cache_dir()
    key = hashlib.sha1((requested + "\n" + cleaned).encode("utf-8")).hexdigest()
    cached = cache_dir / f"{key}.wav"

    with _tts_lock:
        if cached.exists() and cached.stat().st_size > 1000:
            return cached.read_bytes(), requested or "zh-CN"

        txt_path = cache_dir / f".{key}.txt"
        tmp_wav = cache_dir / f".{key}.tmp.wav"
        txt_path.write_text(cleaned, encoding="utf-8")
        env = os.environ.copy()
        env["SF_TTS_TEXT"] = str(txt_path)
        env["SF_TTS_OUT"] = str(tmp_wav)
        env["SF_TTS_VOICE"] = requested
        flags = getattr(subprocess, "CREATE_NO_WINDOW", 0)
        try:
            proc = subprocess.run(
                [
                    "powershell",
                    "-NoProfile",
                    "-NonInteractive",
                    "-ExecutionPolicy",
                    "Bypass",
                    "-Command",
                    _SAPI_SCRIPT,
                ],
                env=env,
                capture_output=True,
                timeout=20,
                creationflags=flags,
            )
            stdout = (proc.stdout or b"").decode("utf-8", "ignore")
            stderr = (proc.stderr or b"").decode("utf-8", "ignore")
            if proc.returncode != 0 or not tmp_wav.exists() or tmp_wav.stat().st_size < 500:
                combined = (stderr + "\n" + stdout).strip()
                if "NO_ZH_VOICE" in combined:
                    raise VoiceUnavailable(
                        "系统未安装中文语音（如 Microsoft Huihui），请先在 Windows 语言设置里安装中文语音包"
                    )
                raise VoiceUnavailable("语音合成失败：" + (combined[-200:] or "unknown error"))
            os.replace(tmp_wav, cached)
            used_voice = stdout.strip().splitlines()[-1].strip() if stdout.strip() else (requested or "zh-CN")
            _trim_cache(cache_dir)
            return cached.read_bytes(), used_voice
        except VoiceUnavailable:
            raise
        except subprocess.TimeoutExpired as exc:
            raise VoiceUnavailable("语音合成超时（Windows 语音服务没有响应）") from exc
        except OSError as exc:
            raise VoiceUnavailable("无法启动 Windows 语音合成：" + str(exc)) from exc
        finally:
            for leftover in (txt_path, tmp_wav):
                try:
                    if leftover.exists():
                        leftover.unlink()
                except OSError:
                    pass


# ---------------------------------------------------------------------------
# Speech-to-text (faster-whisper, optional dependency)
# ---------------------------------------------------------------------------


def faster_whisper_installed() -> bool:
    return importlib.util.find_spec("faster_whisper") is not None


def asr_install_hint() -> str:
    return "未安装 faster-whisper：请在 server 虚拟环境执行 pip install -r requirements-voice.txt，然后重启后端"


def _resolve_model_dir() -> str | None:
    raw = (get_settings().asr_model_dir or "").strip()
    if not raw:
        return None
    path = Path(raw)
    if not path.is_absolute():
        path = BASE_DIR / path
    path.mkdir(parents=True, exist_ok=True)
    return str(path)


def _get_asr_model():
    global _asr_model
    if _asr_model is not None:
        return _asr_model
    if not faster_whisper_installed():
        raise VoiceUnavailable(asr_install_hint())
    try:
        from faster_whisper import WhisperModel  # type: ignore[import-not-found]
    except Exception as exc:  # noqa: BLE001
        raise VoiceUnavailable(asr_install_hint() + "（导入失败：" + str(exc)[:120] + "）") from exc
    settings = get_settings()
    kwargs: dict = {
        "device": (settings.asr_device or "cpu").strip(),
        "compute_type": (settings.asr_compute_type or "int8").strip(),
    }
    model_dir = _resolve_model_dir()
    if model_dir:
        kwargs["download_root"] = model_dir
    try:
        _asr_model = WhisperModel((settings.asr_model or "small").strip(), **kwargs)
    except Exception as exc:  # noqa: BLE001
        raise VoiceUnavailable(
            "语音识别模型加载失败（首次使用需要联网下载模型；国内网络可设置 HF_ENDPOINT=https://hf-mirror.com 或手动下载到 ASR_MODEL_DIR）："
            + str(exc)[:200]
        ) from exc
    return _asr_model


def warmup_asr() -> None:
    """Load the Whisper model and warm the encoder/VAD sessions in the background.

    ctranslate2 takes ~20 s to initialise on CPU while a warm transcription of a
    short clip takes ~2 s, so the FastAPI lifespan starts this right after boot
    to keep the first voice question fast.
    """
    try:
        with _asr_lock:
            _get_asr_model()
        buf = io.BytesIO()
        with wave.open(buf, "wb") as wav:
            wav.setnchannels(1)
            wav.setsampwidth(2)
            wav.setframerate(16000)
            wav.writeframes(b"\x00\x00" * 8000)
        transcribe_wav_bytes(buf.getvalue(), get_settings().asr_language or "zh")
        logger.info("ASR model warmed up (%s)", get_settings().asr_model)
    except Exception as exc:  # noqa: BLE001 - warmup must never block the API
        logger.warning("ASR warmup skipped: %s", exc)


def _validate_wav(data: bytes) -> float:
    if len(data) < 44 or not data.startswith(b"RIFF") or data[8:12] != b"WAVE":
        raise ValueError("音频必须是 RIFF/WAVE 格式")
    try:
        with wave.open(io.BytesIO(data), "rb") as wav:
            frames = wav.getnframes()
            rate = wav.getframerate() or 1
            duration = frames / float(rate)
    except (wave.Error, EOFError) as exc:
        raise ValueError("音频 WAV 头无效：" + str(exc)) from exc
    if frames <= 0 or duration < MIN_ASR_SECONDS:
        raise ValueError("录音太短，请靠近麦克风再说一次")
    if duration > MAX_ASR_SECONDS:
        raise ValueError("录音过长（最长 10 秒）")
    return duration


def transcribe_wav_bytes(data: bytes, language: str | None = None) -> tuple[str, str, int]:
    """Return ``(text, language, duration_ms)`` for a WAV clip."""
    duration = _validate_wav(data)
    settings = get_settings()
    tmp_path = None
    with _asr_lock:
        model = _get_asr_model()
        try:
            with tempfile.NamedTemporaryFile(suffix=".wav", delete=False) as tmp:
                tmp.write(data)
                tmp_path = tmp.name
            lang = (language or settings.asr_language or "").strip() or None
            segments, info = model.transcribe(
                tmp_path,
                language=lang,
                beam_size=1,
                vad_filter=True,
                condition_on_previous_text=False,
            )
            text = "".join(segment.text for segment in segments).strip()
            detected = getattr(info, "language", None) or (lang or "")
            info_duration = getattr(info, "duration", None)
            duration_ms = int(round(float(info_duration if info_duration else duration) * 1000))
            return text, detected, duration_ms
        except VoiceUnavailable:
            raise
        except Exception as exc:  # noqa: BLE001
            raise VoiceUnavailable("语音识别失败：" + str(exc)[:200]) from exc
        finally:
            if tmp_path:
                try:
                    os.unlink(tmp_path)
                except OSError:
                    pass
