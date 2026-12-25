"""AI orchestration layer.

Responsibilities:
- retrieve local knowledge;
- build prompts;
- enforce one in-flight LLM request;
- apply timeout / retry / cache / fallback;
- write latency logs.
"""

from __future__ import annotations

import asyncio
import time
from collections import deque
from pathlib import Path
from typing import Any

from app.config import Settings, get_settings
from app.models import (
    AskRequest,
    AskResponse,
    ExplainRequest,
    ExplainResponse,
    FinishRequest,
    FinishResponse,
    HealthResponse,
)
from app.services.cache import TTLCache
from app.services.fallback import FallbackService
from app.services.guard import find_unsafe_claim
from app.services.jsonl_logger import JsonlLogger
from app.services.knowledge import KnowledgeBase
from app.services.ollama import OllamaClient, OllamaError
from app.services.prompt import (
    build_ask_messages,
    build_explain_messages,
    build_finish_messages,
    clean_text,
    parse_finish_text,
)

KNOWLEDGE_DIR = Path(__file__).resolve().parent.parent / "knowledge"


class AsyncRequestQueue:
    """Allow exactly one LLM request in flight.

    Ollama on a small GPU can be killed by two concurrent generations.  The VR
    client already drops duplicate taps, but the server enforces the same rule
    so a second client cannot accidentally OOM the machine.
    """

    def __init__(self) -> None:
        self._semaphore = asyncio.Semaphore(1)
        self._waiting = 0
        self._lock = asyncio.Lock()

    async def __aenter__(self) -> "AsyncRequestQueue":
        async with self._lock:
            self._waiting += 1
        await self._semaphore.acquire()
        async with self._lock:
            self._waiting -= 1
        return self

    async def __aexit__(self, exc_type, exc, tb) -> None:  # noqa: ANN001
        self._semaphore.release()

    @property
    def depth(self) -> int:
        return self._waiting


class AIService:
    def __init__(self, settings: Settings | None = None) -> None:
        self.settings = settings or get_settings()
        self.knowledge = KnowledgeBase(KNOWLEDGE_DIR)
        self.fallback = FallbackService(self.knowledge)
        self.cache = TTLCache(
            maxsize=self.settings.cache_max,
            ttl_sec=self.settings.cache_ttl_sec,
        )
        self.logger = JsonlLogger(self.settings.log_path)
        self.ollama = OllamaClient(
            base_url=self.settings.ollama_base_url,
            model=self.settings.ollama_model,
            keep_alive=self.settings.ollama_keep_alive,
            num_predict=self.settings.ollama_num_predict,
            num_ctx=self.settings.ollama_num_ctx,
        )
        self.queue = AsyncRequestQueue()
        self._latencies: deque[int] = deque(maxlen=20)
        self._warmed_up = False
        self._health_cache: tuple[float, dict[str, Any]] | None = None
        self._warmup_task: asyncio.Task[None] | None = None

    async def startup(self) -> None:
        await self.ollama.startup()
        if self.settings.mock_mode:
            self._warmed_up = True
            return
        self._warmup_task = asyncio.create_task(self._warmup())

    async def _warmup(self) -> None:
        try:
            await self.ollama.warmup()
            self._warmed_up = True
            self.logger.log({"event": "warmup_ok", "model": self.settings.ollama_model})
        except Exception as exc:  # noqa: BLE001 - startup must not crash
            self._warmed_up = False
            self.logger.log({"event": "warmup_failed", "error": str(exc)})

    async def close(self) -> None:
        if self._warmup_task and not self._warmup_task.done():
            self._warmup_task.cancel()
        await self.ollama.close()

    def _record_latency(self, latency_ms: int) -> None:
        self._latencies.append(max(0, latency_ms))

    def _avg_latency(self) -> int:
        if not self._latencies:
            return 0
        return int(sum(self._latencies) / len(self._latencies))

    def _log(self, **fields: Any) -> None:
        self.logger.log(fields)

    async def ask(self, req: AskRequest) -> AskResponse:
        start = time.perf_counter()
        question = req.question.strip()
        cache_key = TTLCache.make_key(
            "ask",
            req.stepIndex,
            question.lower(),
            ",".join(sorted(req.context.installedParts)),
            req.context.lastError or "",
        )

        cached = self.cache.get(cache_key)
        if cached:
            latency = int((time.perf_counter() - start) * 1000)
            self._record_latency(latency)
            self._log(
                endpoint="ask",
                sessionId=req.sessionId,
                stepIndex=req.stepIndex,
                question=question[:200],
                source="cache",
                fallback=False,
                latencyMs=latency,
                model=self.settings.ollama_model,
                promptVersion=self.settings.prompt_version,
            )
            return AskResponse(
                answer=cached,
                source="cache",
                fallback=False,
                latencyMs=latency,
                model=self.settings.ollama_model,
                promptVersion=self.settings.prompt_version,
            )

        if self.settings.mock_mode:
            answer = self.fallback.ask(req.stepIndex, question)
            latency = int((time.perf_counter() - start) * 1000)
            self._record_latency(latency)
            self._log(
                endpoint="ask",
                sessionId=req.sessionId,
                stepIndex=req.stepIndex,
                question=question[:200],
                source="mock",
                fallback=False,
                latencyMs=latency,
                model="mock",
                promptVersion=self.settings.prompt_version,
            )
            return AskResponse(
                answer=answer,
                source="mock",
                fallback=False,
                latencyMs=latency,
                model="mock",
                promptVersion=self.settings.prompt_version,
            )

        source = "ai"
        fallback = False
        error_message: str | None = None
        try:
            step_title = self.knowledge.step_title(req.stepIndex)
            references = self.knowledge.retrieve(
                question,
                req.stepIndex,
                error_type=req.context.lastError,
                top_k=2,
            )
            messages = build_ask_messages(req, step_title, references)
            async with self.queue:
                text = await self.ollama.chat(
                    messages,
                    timeout=self.settings.ollama_timeout_ask,
                    num_predict=self.settings.ollama_num_predict,
                )
            answer = clean_text(text, 60)
            if not answer:
                raise OllamaError("empty answer after cleanup")
            unsafe = find_unsafe_claim(answer)
            if unsafe:
                raise OllamaError(f"unsafe hardware claim: {unsafe}")
            self.cache.set(cache_key, answer)
        except Exception as exc:  # noqa: BLE001 - fallback is a feature
            source = "fallback"
            fallback = True
            error_message = str(exc)
            answer = self.fallback.ask(req.stepIndex, question)

        latency = int((time.perf_counter() - start) * 1000)
        self._record_latency(latency)
        self._log(
            endpoint="ask",
            sessionId=req.sessionId,
            stepIndex=req.stepIndex,
            question=question[:200],
            source=source,
            fallback=fallback,
            latencyMs=latency,
            model=self.settings.ollama_model,
            promptVersion=self.settings.prompt_version,
            error=error_message,
        )
        return AskResponse(
            answer=answer,
            source=source,  # type: ignore[arg-type]
            fallback=fallback,
            latencyMs=latency,
            model=self.settings.ollama_model,
            promptVersion=self.settings.prompt_version,
        )

    async def explain(self, req: ExplainRequest) -> ExplainResponse:
        start = time.perf_counter()
        cache_key = TTLCache.make_key(
            "explain",
            req.stepIndex,
            req.errorType.lower(),
            req.partId.lower(),
        )
        entry = self.knowledge.error(
            req.errorType,
            part_id=req.partId,
            step_index=req.stepIndex,
        )

        cached = self.cache.get(cache_key)
        if cached:
            latency = int((time.perf_counter() - start) * 1000)
            self._record_latency(latency)
            self._log(
                endpoint="explain",
                sessionId=req.sessionId,
                stepIndex=req.stepIndex,
                errorType=req.errorType,
                partId=req.partId,
                source="cache",
                fallback=False,
                latencyMs=latency,
                model=self.settings.ollama_model,
                promptVersion=self.settings.prompt_version,
            )
            return ExplainResponse(
                explanation=cached,
                cause=str(entry.get("cause", "")) if entry else "操作不符合规则",
                source="cache",
                fallback=False,
                latencyMs=latency,
                model=self.settings.ollama_model,
                promptVersion=self.settings.prompt_version,
            )

        if self.settings.mock_mode:
            explanation, cause = self.fallback.explain(req.errorType, req.partId, req.stepIndex)
            latency = int((time.perf_counter() - start) * 1000)
            self._record_latency(latency)
            self._log(
                endpoint="explain",
                sessionId=req.sessionId,
                stepIndex=req.stepIndex,
                errorType=req.errorType,
                partId=req.partId,
                source="mock",
                fallback=False,
                latencyMs=latency,
                model="mock",
                promptVersion=self.settings.prompt_version,
            )
            return ExplainResponse(
                explanation=explanation,
                cause=cause,
                source="mock",
                fallback=False,
                latencyMs=latency,
                model="mock",
                promptVersion=self.settings.prompt_version,
            )

        source = "ai"
        fallback = False
        error_message: str | None = None
        cause = str(entry.get("cause", "")) if entry else "操作不符合规则"
        try:
            step_title = self.knowledge.step_title(req.stepIndex)
            messages = build_explain_messages(req, step_title, entry)
            async with self.queue:
                text = await self.ollama.chat(
                    messages,
                    timeout=self.settings.ollama_timeout_ask,
                    num_predict=self.settings.ollama_num_predict,
                )
            explanation = clean_text(text, 80)
            if not explanation:
                raise OllamaError("empty explanation after cleanup")
            unsafe = find_unsafe_claim(explanation)
            if unsafe:
                raise OllamaError(f"unsafe hardware claim: {unsafe}")
            self.cache.set(cache_key, explanation)
        except Exception as exc:  # noqa: BLE001
            source = "fallback"
            fallback = True
            error_message = str(exc)
            explanation, cause = self.fallback.explain(req.errorType, req.partId, req.stepIndex)

        latency = int((time.perf_counter() - start) * 1000)
        self._record_latency(latency)
        self._log(
            endpoint="explain",
            sessionId=req.sessionId,
            stepIndex=req.stepIndex,
            errorType=req.errorType,
            partId=req.partId,
            source=source,
            fallback=fallback,
            latencyMs=latency,
            model=self.settings.ollama_model,
            promptVersion=self.settings.prompt_version,
            error=error_message,
        )
        return ExplainResponse(
            explanation=explanation,
            cause=cause,
            source=source,  # type: ignore[arg-type]
            fallback=fallback,
            latencyMs=latency,
            model=self.settings.ollama_model,
            promptVersion=self.settings.prompt_version,
        )

    async def finish(self, req: FinishRequest) -> FinishResponse:
        start = time.perf_counter()

        if self.settings.mock_mode:
            comment, tips = self.fallback.finish(req)
            latency = int((time.perf_counter() - start) * 1000)
            self._record_latency(latency)
            self._log(
                endpoint="finish",
                sessionId=req.sessionId,
                score=req.score,
                durationSec=req.durationSec,
                errorCount=len(req.errors),
                source="mock",
                fallback=False,
                latencyMs=latency,
                model="mock",
                promptVersion=self.settings.prompt_version,
            )
            return FinishResponse(
                comment=comment,
                tips=tips,
                source="mock",
                fallback=False,
                latencyMs=latency,
                model="mock",
                promptVersion=self.settings.prompt_version,
            )

        source = "ai"
        fallback = False
        error_message: str | None = None
        error_lines: list[str] = []
        for item in req.errors:
            entry = self.knowledge.error(
                item.errorType,
                part_id=item.partId,
                step_index=item.stepIndex,
            )
            if entry:
                error_lines.append(f"第{item.stepIndex}步：{entry.get('cause', item.errorType)}")
            else:
                error_lines.append(f"第{item.stepIndex}步：{item.errorType}")

        step_titles = {index: self.knowledge.step_title(index) for index in range(1, 9)}
        try:
            messages = build_finish_messages(req, step_titles, error_lines)
            async with self.queue:
                text = await self.ollama.chat(
                    messages,
                    timeout=self.settings.ollama_timeout_finish,
                    num_predict=160,
                )
            comment, tips = parse_finish_text(text)
            if not comment:
                raise OllamaError("empty finish comment")
            if not tips:
                _, tips = self.fallback.finish(req)
        except Exception as exc:  # noqa: BLE001
            source = "fallback"
            fallback = True
            error_message = str(exc)
            comment, tips = self.fallback.finish(req)

        latency = int((time.perf_counter() - start) * 1000)
        self._record_latency(latency)
        self._log(
            endpoint="finish",
            sessionId=req.sessionId,
            score=req.score,
            durationSec=req.durationSec,
            errorCount=len(req.errors),
            source=source,
            fallback=fallback,
            latencyMs=latency,
            model=self.settings.ollama_model,
            promptVersion=self.settings.prompt_version,
            error=error_message,
        )
        return FinishResponse(
            comment=comment,
            tips=tips,
            source=source,  # type: ignore[arg-type]
            fallback=fallback,
            latencyMs=latency,
            model=self.settings.ollama_model,
            promptVersion=self.settings.prompt_version,
        )

    async def health(self) -> HealthResponse:
        if self.settings.mock_mode:
            return HealthResponse(
                status="ok",
                model="mock",
                ollamaReachable=False,
                modelAvailable=False,
                warmedUp=True,
                avgLatencyMs=self._avg_latency(),
                queueDepth=self.queue.depth,
                mockMode=True,
                promptVersion=self.settings.prompt_version,
            )

        now = time.monotonic()
        if self._health_cache and now - self._health_cache[0] < 5.0:
            health = self._health_cache[1]
        else:
            health = await self.ollama.health()
            self._health_cache = (now, health)

        reachable = bool(health.get("reachable"))
        available = bool(health.get("modelAvailable"))
        return HealthResponse(
            status="ok" if reachable and available else "degraded",
            model=self.settings.ollama_model,
            ollamaReachable=reachable,
            modelAvailable=available,
            warmedUp=self._warmed_up,
            avgLatencyMs=self._avg_latency(),
            queueDepth=self.queue.depth,
            mockMode=False,
            promptVersion=self.settings.prompt_version,
        )


_service: AIService | None = None


def get_ai_service() -> AIService:
    global _service
    if _service is None:
        _service = AIService()
    return _service


async def close_ai_service() -> None:
    global _service
    if _service is not None:
        await _service.close()
        _service = None
