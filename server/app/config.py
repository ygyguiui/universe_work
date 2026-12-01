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
    ollama_model: str = "qwen2.5:7b-instruct"
    ollama_timeout_ask: float = 3.0
    ollama_timeout_finish: float = 8.0
    ollama_keep_alive: str = "30m"
    ollama_num_predict: int = 128
    ollama_num_ctx: int = 2048

    prompt_version: str = "v1.2"
    log_dir: str = "logs"
    cache_ttl_sec: int = 600
    cache_max: int = 200

    # Comma-separated origins for the optional web demo. Unity does not need CORS.
    allow_origins: str = "*"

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
    def cors_origins(self) -> list[str]:
        origins = [item.strip() for item in self.allow_origins.split(",") if item.strip()]
        return origins or ["*"]


@lru_cache(maxsize=1)
def get_settings() -> Settings:
    return Settings()
