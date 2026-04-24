"""OpenRouter (OpenAI-compatible) streaming chat-completions client.

Wraps `httpx.AsyncClient.stream("POST", "/chat/completions", json=...)`,
parses `data: {...}\n\n` SSE frames, and yields parsed chunk dicts.
Termination signal is the upstream `data: [DONE]\n\n` sentinel.
"""

from __future__ import annotations

import json
from collections.abc import AsyncIterator
from typing import Any

import httpx

from app.config import AgentSettings, get_settings

OPENROUTER_BASE_URL = "https://openrouter.ai/api/v1"
DEPLOYMENT_REFERER = "https://violet.example"
PRODUCT_TITLE = "Violet"


class OpenRouterProvider:
    """Thin SSE-streaming provider for OpenRouter's chat-completions endpoint.

    The provider does not own the turn loop — it only produces parsed
    streaming chunks. The harness consumes them.
    """

    def __init__(
        self,
        *,
        settings: AgentSettings | None = None,
        client: httpx.AsyncClient | None = None,
    ) -> None:
        self._settings = settings or get_settings()
        self._owns_client = client is None
        self._client = client or httpx.AsyncClient(
            base_url=OPENROUTER_BASE_URL,
            timeout=httpx.Timeout(connect=5.0, read=120.0, write=30.0, pool=5.0),
        )

    async def aclose(self) -> None:
        if self._owns_client:
            await self._client.aclose()

    def _headers(self) -> dict[str, str]:
        return {
            "Authorization": f"Bearer {self._settings.openrouter_api_key}",
            "HTTP-Referer": DEPLOYMENT_REFERER,
            "X-Title": PRODUCT_TITLE,
            "Content-Type": "application/json",
            "Accept": "text/event-stream",
        }

    async def stream_chat(
        self,
        *,
        model: str,
        messages: list[dict[str, Any]],
        tools: list[dict[str, Any]] | None = None,
    ) -> AsyncIterator[dict[str, Any]]:
        """Stream chat-completion chunks parsed from upstream SSE.

        Yields each ``ChatCompletionChunk``-shaped dict in order. The
        ``[DONE]`` sentinel ends iteration silently.
        """

        body: dict[str, Any] = {
            "model": model,
            "stream": True,
            "messages": messages,
        }
        if tools:
            body["tools"] = [{"type": "function", "function": t} for t in tools]

        async with self._client.stream(
            "POST", "/chat/completions", headers=self._headers(), json=body
        ) as response:
            response.raise_for_status()
            async for line in response.aiter_lines():
                if not line:
                    continue
                if not line.startswith("data:"):
                    continue
                data = line[5:].strip()
                if data == "[DONE]":
                    return
                try:
                    chunk: dict[str, Any] = json.loads(data)
                except json.JSONDecodeError:
                    # Upstream occasionally emits keep-alive comments or
                    # malformed lines; skip rather than abort the stream.
                    continue
                yield chunk
