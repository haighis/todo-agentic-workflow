"""Tests for the OpenRouter streaming provider."""

from __future__ import annotations

import httpx
import pytest
import respx

from app.config import AgentSettings
from app.provider import OpenRouterProvider


@pytest.mark.asyncio
async def test_stream_chat_parses_sse_chunks_and_stops_on_done() -> None:
    body = (
        'data: {"choices":[{"delta":{"content":"hi"}}]}\n\n'
        'data: {"choices":[{"delta":{"content":" there"}}]}\n\n'
        "data: [DONE]\n\n"
    )
    async with respx.mock(assert_all_called=True) as router:
        router.post("https://openrouter.ai/api/v1/chat/completions").respond(
            status_code=200,
            headers={"content-type": "text/event-stream"},
            content=body,
        )
        provider = OpenRouterProvider(
            settings=AgentSettings(openrouter_api_key="test-key")
        )
        try:
            chunks = [
                c
                async for c in provider.stream_chat(
                    model="moonshotai/kimi-k2.5",
                    messages=[{"role": "user", "content": "hi"}],
                )
            ]
        finally:
            await provider.aclose()
    assert [c["choices"][0]["delta"]["content"] for c in chunks] == ["hi", " there"]


@pytest.mark.asyncio
async def test_stream_chat_sends_required_headers() -> None:
    async with respx.mock(assert_all_called=True) as router:
        route = router.post("https://openrouter.ai/api/v1/chat/completions").respond(
            status_code=200,
            headers={"content-type": "text/event-stream"},
            content="data: [DONE]\n\n",
        )
        provider = OpenRouterProvider(
            settings=AgentSettings(openrouter_api_key="abc")
        )
        try:
            async for _ in provider.stream_chat(
                model="moonshotai/kimi-k2.5",
                messages=[],
            ):
                pass
        finally:
            await provider.aclose()
    request = route.calls.last.request
    assert request.headers["authorization"] == "Bearer abc"
    assert request.headers["x-title"] == "Violet"
    assert request.headers["http-referer"]


@pytest.mark.asyncio
async def test_stream_chat_raises_on_5xx() -> None:
    async with respx.mock(assert_all_called=True) as router:
        router.post("https://openrouter.ai/api/v1/chat/completions").respond(
            status_code=503
        )
        provider = OpenRouterProvider(
            settings=AgentSettings(openrouter_api_key="abc")
        )
        try:
            with pytest.raises(httpx.HTTPStatusError):
                async for _ in provider.stream_chat(
                    model="moonshotai/kimi-k2.5",
                    messages=[],
                ):
                    pass
        finally:
            await provider.aclose()
