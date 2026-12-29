"""Application configuration.

All values can be overridden through environment variables or a local `.env`
file.  The defaults are intentionally safe: the server binds to localhost and
runs in mock mode, so a fresh checkout can be started without Ollama.
"""

from functools import lru_cache
from pathlib import Path

from pydantic_settings import BaseSettings, SettingsConfigDict

BASE_DIR = Path(__file__).resolve().parent.parent


class Settings(BaseSettings):
    app_name: str = "BuildIt VR Assistant API"
    app_version: str = "1.2.0"
    app_host: str = "127.0.0.1"
    app_port: int = 8000

    # Mock mode returns deterministic local answers and never calls Ollama.
    # Set MOCK_MODE=false after Ollama and the model are ready.
    mock_mode: bool = True

    ollama_base_url: str = "http://127.0.0.1:11434"
    # 与组内实际部署的模型保持一致；改模型时必须同步 .env.example 与本文档
    ollama_model: str = "qwen3:8b"
    # 15s 是"兜住一次冷启动"的服务端上限，不是体验预算：
    # 热态实测 0.6–0.9s，客户端的 3s 预算由 Unity 侧控制（TC-35）
    ollama_timeout_ask: float = 15.0
    ollama_timeout_finish: float = 45.0
    ollama_keep_alive: str = "30m"
    ollama_num_predict: int = 256
    ollama_num_ctx: int = 2048

    prompt_version: str = "v1.3"
    log_dir: str = "logs"
    cache_ttl_sec: int = 600
    cache_max: int = 200

    # SQLite file for accounts and assistant records.  Relative paths are
    # resolved against the server/ directory.  The file stays on the host
    # machine that runs this service; other LAN devices only talk HTTP.
    db_path: str = "data/app.db"
    # When true, /ask /explain /finish require a valid Bearer token.
    # Default false keeps the frozen client contract working during the demo.
    require_auth: bool = False
    token_ttl_days: int = 30

    # Built-in administrator for the web console (/admin).  On startup the
    # server makes sure a user with ADMIN_USERNAME exists and is flagged as
    # admin.  If ADMIN_PASSWORD is empty a random one is generated once and
    # written to data/ADMIN_PASSWORD.txt.
    admin_username: str = "admin"
    admin_password: str = ""

    # Comma-separated origins for the optional web demo. Unity does not need CORS.
    allow_origins: str = "*"

    # ===== Optional voice I/O (P1) =====
    # TTS uses the Windows built-in SAPI voice (System.Speech) through PowerShell.
    tts_enabled: bool = True
    tts_voice: str = ""  # empty = first installed zh-CN voice (e.g. Microsoft Huihui Desktop)
    tts_cache_dir: str = "data/tts_cache"
    # ASR uses faster-whisper (see requirements-voice.txt). The model is loaded lazily.
    asr_enabled: bool = True
    asr_model: str = "small"  # faster-whisper model name or local model path
    asr_model_dir: str = ""  # optional download/cache directory, relative to server/
    asr_language: str = "zh"
    asr_device: str = "cpu"
    asr_compute_type: str = "int8"
    # Beam width for decoding. 1 = greedy (fastest, most error-prone on short clips);
    # 5 costs ~0.3s more on CPU and noticeably reduces homophone slips.
    asr_beam_size: int = 5
    # Domain vocabulary bias for Chinese ASR (逗号/顿号分隔）。faster-whisper 的 hotwords 会直接参与解码，
    # 比 initial_prompt 更能把同音词拉回装机领域用语。
    asr_hotwords: str = ""

    model_config = SettingsConfigDict(
        env_file=str(BASE_DIR / ".env"),
        env_file_encoding="utf-8",
        extra="ignore",
    )

    @property
    def log_path(self) -> Path:
        path = Path(self.log_dir)
        return path if path.is_absolute() else BASE_DIR / path

    @property
    def db_file(self) -> Path:
        path = Path(self.db_path)
        return path if path.is_absolute() else BASE_DIR / path

    @property
    def cors_origins(self) -> list[str]:
        origins = [item.strip() for item in self.allow_origins.split(",") if item.strip()]
        return origins or ["*"]


@lru_cache(maxsize=1)
def get_settings() -> Settings:
    return Settings()
