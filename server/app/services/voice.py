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

# Bias prompt for Mandarin ASR: keeps the transcript in simplified characters and seeds the
# hardware vocabulary so short one-line questions ("内存怎么装") are not guessed away.
ASR_ZH_PROMPT = (
    "以下是普通话的装机问答，使用简体中文。涉及硬件名词：CPU、显卡、内存、主板、机箱、"
    "散热器、电源、硬盘、固态硬盘、IO 挡板、螺丝、硅脂、卡扣、插槽、铜柱、供电线、开机。"
)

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


def _enable_cuda_dll_dirs() -> None:
    """Register the pip-installed NVIDIA runtime DLL folders (cublas/cudnn) for ctranslate2.

    ctranslate2 loads cublas64_12.dll / cudnn*.dll lazily at the first CUDA inference. The pip wheels
    nvidia-cublas-cu12 and nvidia-cudnn-cu12 drop them under site-packages/nvidia/*/bin, which is not
    on the Windows DLL search path by default, so add it here (Python 3.8+ ignores PATH for DLL deps).
    """
    if os.name != "nt":
        return
    try:
        import site
        import sys

        roots = list(site.getsitepackages())
        user_site = site.getusersitepackages()
        if user_site:
            roots.append(user_site)
        roots.append(os.path.join(sys.prefix, "Lib", "site-packages"))
        added = []
        for root in dict.fromkeys(roots):
            nvidia_dir = os.path.join(root, "nvidia")
            if not os.path.isdir(nvidia_dir):
                continue
            for pkg in os.listdir(nvidia_dir):
                bin_dir = os.path.join(nvidia_dir, pkg, "bin")
                if os.path.isdir(bin_dir) and bin_dir not in added:
                    added.append(bin_dir)
                    try:
                        os.add_dll_directory(bin_dir)
                    except OSError:
                        logger.debug("add_dll_directory failed: %s", bin_dir)
                    os.environ["PATH"] = bin_dir + os.pathsep + os.environ.get("PATH", "")
        if not added:
            logger.warning(
                "CUDA requested but no nvidia/*/bin DLL folders found; "
                "install nvidia-cublas-cu12 and nvidia-cudnn-cu12 into the server venv"
            )
    except Exception as exc:  # noqa: BLE001 - never block ASR startup on DLL path probing
        logger.debug("CUDA DLL dir setup skipped: %s", exc)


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
    device = (settings.asr_device or "cpu").strip()
    if device.lower().startswith("cuda"):
        _enable_cuda_dll_dirs()
    kwargs: dict = {
        "device": device,
        "compute_type": (settings.asr_compute_type or "int8").strip(),
    }
    model_dir = _resolve_model_dir()
    if model_dir:
        kwargs["download_root"] = model_dir
    # ASR_MODEL may also point at a local converted model folder (e.g. "data/whisper/large-v3-turbo"),
    # which lets a downloaded model be used offline without any Hugging Face hub round-trip.
    model_name = (settings.asr_model or "small").strip()
    local_model = Path(model_name)
    if not local_model.is_absolute():
        local_model = BASE_DIR / local_model
    if local_model.is_dir() and (local_model / "model.bin").exists():
        model_name = str(local_model)
    try:
        _asr_model = WhisperModel(model_name, **kwargs)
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


def _polish_zh_text(text: str) -> str:
    """Half-width punctuation and trailing full stops read oddly in the chat bubble."""
    if not text:
        return text
    out = text.replace(",", "，").replace("?", "？").replace("!", "！").replace(":", "：")
    return out.rstrip("。").strip()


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
            is_zh = (lang or "").lower().startswith("zh")
            # Whisper's multilingual models drift to traditional characters on zh without a hint;
            # the prompt also carries the domain vocabulary so short questions keep their nouns.
            prompt = ASR_ZH_PROMPT if is_zh else None
            hotwords = (settings.asr_hotwords or "").strip() if is_zh else ""
            segments, info = model.transcribe(
                tmp_path,
                language=lang,
                beam_size=max(1, int(settings.asr_beam_size or 1)),
                vad_filter=True,
                condition_on_previous_text=False,
                initial_prompt=prompt,
                hotwords=hotwords or None,
                # Keep short clips intact: the default 2 s silence cut can swallow a whole one-line question.
                vad_parameters={"min_silence_duration_ms": 300},
            )
            text = "".join(segment.text for segment in segments).strip()
            if (lang or "").lower().startswith("zh"):
                text = _polish_zh_text(text)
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
