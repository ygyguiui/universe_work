"""Minimal async Ollama client.

Uses Ollama's native `/api/chat` endpoint because it supports `keep_alive`
directly.  The OpenAI-compatible endpoint does not expose the same control,
which matters a lot when a cold start can take 20+ seconds.
"""

from __future__ import annotations

import asyncio
from typing import Any

import httpx


class OllamaError(RuntimeError):
    """Raised when Ollama cannot produce a usable response."""


class OllamaClient:
    def __init__(
        self,
        base_url: str,
        model: str,
        keep_alive: str = "30m",
        num_predict: int = 128,
        num_ctx: int = 2048,
    ) -> None:
        self.base_url = base_url.rstrip("/")
        self.model = model
        self.keep_alive = keep_alive
        self.num_predict = num_predict
        self.num_ctx = num_ctx
        self._client: httpx.AsyncClient | None = None

    async def startup(self) -> None:
        if self._client is None:
            self._client = httpx.AsyncClient(
                base_url=self.base_url,
                timeout=httpx.Timeout(8.0, connect=2.0),
            )

    async def close(self) -> None:
        if self._client is not None:
            await self._client.aclose()
            self._client = None

    async def _get_client(self) -> httpx.AsyncClient:
        await self.startup()
        if self._client is None:
            raise OllamaError("Ollama client is not initialized")
        return self._client

    async def chat(
        self,
        messages: list[dict[str, str]],
        timeout: float,
        num_predict: int | None = None,
    ) -> str:
        client = await self._get_client()
        payload: dict[str, Any] = {
            "model": self.model,
            "messages": messages,
            "stream": False,
            # qwen3 系列默认会先跑一遍 thinking 链。VR 助教要的是 3 秒内的短答，
            # 思维链会把 num_predict 预算全部吃掉，导致 message.content 为空串，
            # 最终被判定为 "Ollama returned an empty answer" 而降级到兜底话术。
            # 这里显式关闭 thinking，保证正文稳定非空。
            "think": False,
            "keep_alive": self.keep_alive,
            "options": {
                "temperature": 0.3,
                "num_predict": num_predict or self.num_predict,
                "num_ctx": self.num_ctx,
            },
        }

        last_error: Exception | None = None
        for attempt in range(2):
            try:
                response = await client.post("/api/chat", json=payload, timeout=timeout)
                response.raise_for_status()
                data = response.json()
                content = str(data.get("message", {}).get("content", "")).strip()
                if not content:
                    raise OllamaError("Ollama returned an empty answer")
                return content
            except httpx.TimeoutException as exc:
                # Timeouts are not retried: the VR client has its own 3 s budget.
                raise OllamaError("Ollama request timed out") from exc
            except (httpx.ConnectError, httpx.ReadError, httpx.RemoteProtocolError) as exc:
                last_error = exc
                if attempt == 0:
                    await asyncio.sleep(0.2)
                    continue
                raise OllamaError(f"Ollama connection failed: {exc}") from exc
            except httpx.HTTPStatusError as exc:
                raise OllamaError(f"Ollama HTTP {exc.response.status_code}") from exc

        raise OllamaError(f"Ollama request failed: {last_error}")

    async def health(self) -> dict[str, Any]:
        client = await self._get_client()
        try:
            response = await client.get("/api/tags", timeout=1.5)
            response.raise_for_status()
            data = response.json()
            models = [str(item.get("name") or item.get("model") or "") for item in data.get("models", [])]
            wanted_base = self.model.split(":")[0].lower()
            available = any(
                name.lower() == self.model.lower()
                or name.lower().startswith(self.model.lower() + "-")
                or name.lower().split(":")[0] == wanted_base
                for name in models
            )
            return {
                "reachable": True,
                "modelAvailable": available,
                "models": models,
            }
        except Exception as exc:  # noqa: BLE001 - health must never raise
            return {
                "reachable": False,
                "modelAvailable": False,
                "models": [],
                "error": str(exc),
            }

    async def warmup(self) -> None:
        await self.chat(
            [
                {"role": "system", "content": "只回复：好。"},
                {"role": "user", "content": "预热"},
            ],
            timeout=30.0,
            num_predict=8,
        )
