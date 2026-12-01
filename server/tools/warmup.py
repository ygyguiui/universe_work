"""Preload the Ollama model before a demo.

Usage:
    python tools/warmup.py

A cold 7B model can take 20+ seconds to answer the first request.  Run this
10 minutes before the defense and keep the model alive with keep_alive=30m.
"""

from __future__ import annotations

import asyncio
import sys

from app.config import get_settings
from app.services.ollama import OllamaClient


async def main() -> int:
    settings = get_settings()
    client = OllamaClient(
        base_url=settings.ollama_base_url,
        model=settings.ollama_model,
        keep_alive=settings.ollama_keep_alive,
        num_predict=settings.ollama_num_predict,
        num_ctx=settings.ollama_num_ctx,
    )
    await client.startup()
    try:
        health = await client.health()
        print(f"ollama reachable: {health['reachable']}")
        print(f"model available: {health['modelAvailable']}")
        print(f"models: {', '.join(health['models']) or '(none)'}")
        if not health["reachable"]:
            print("Ollama is not reachable. Start it with: ollama serve", file=sys.stderr)
            return 1
        if not health["modelAvailable"]:
            print(
                f"Model {settings.ollama_model} is not pulled. "
                f"Run: ollama pull {settings.ollama_model}",
                file=sys.stderr,
            )
            return 2

        print("warming up...")
        await client.warmup()
        print("warmup ok")
        return 0
    finally:
        await client.close()


if __name__ == "__main__":
    raise SystemExit(asyncio.run(main()))
