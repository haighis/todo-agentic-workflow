"""Tests for the inline turn loop."""

from __future__ import annotations

from typing import Any

import pytest
import respx

from app.config import AgentSettings
from app.harness import (
    Done,
    Error,
    TokenDelta,
    ToolCallRequest,
    ToolCallResult,
    TurnLoop,
)
from app.provider import OpenRouterProvider


def _sse(*events: str) -> str:
    return "".join(f"data: {e}\n\n" for e in events) + "data: [DONE]\n\n"


@pytest.mark.asyncio
async def test_turnloop_streams_token_deltas_then_done() -> None:
    body = _sse(
        '{"choices":[{"delta":{"content":"Hello"}}]}',
        '{"choices":[{"delta":{"content":" world"},"finish_reason":"stop"}]}',
    )
    async with respx.mock(assert_all_called=True) as router:
        router.post("https://openrouter.ai/api/v1/chat/completions").respond(
            status_code=200,
            headers={"content-type": "text/event-stream"},
            content=body,
        )
        provider = OpenRouterProvider(settings=AgentSettings(openrouter_api_key="x"))
        try:
            loop = TurnLoop(provider=provider)
            events: list[Any] = []
            gen = loop.run(
                system_messages=[{"role": "system", "content": "x"}],
                messages=[{"role": "user", "content": "hi"}],
                tools=[],
                model="moonshotai/kimi-k2.5",
            )
            async for event in gen:
                events.append(event)
        finally:
            await provider.aclose()
    deltas = [e.delta for e in events if isinstance(e, TokenDelta)]
    assert deltas == ["Hello", " world"]
    assert isinstance(events[-1], Done)


@pytest.mark.asyncio
async def test_turnloop_yields_tool_call_then_resumes_after_send() -> None:
    first_round = _sse(
        '{"choices":[{"delta":{"tool_calls":[{"index":0,"id":"tc-1",'
        '"function":{"name":"list_todos","arguments":"{}"}}]},'
        '"finish_reason":"tool_calls"}]}'
    )
    second_round = _sse(
        '{"choices":[{"delta":{"content":"Found three."},'
        '"finish_reason":"stop"}]}'
    )
    async with respx.mock(assert_all_called=True) as router:
        route = router.post("https://openrouter.ai/api/v1/chat/completions")
        route.side_effect = [
            __import__("httpx").Response(
                200, headers={"content-type": "text/event-stream"}, content=first_round
            ),
            __import__("httpx").Response(
                200, headers={"content-type": "text/event-stream"}, content=second_round
            ),
        ]

        provider = OpenRouterProvider(settings=AgentSettings(openrouter_api_key="x"))
        try:
            loop = TurnLoop(provider=provider)
            gen = loop.run(
                system_messages=[{"role": "system", "content": "x"}],
                messages=[{"role": "user", "content": "list please"}],
                tools=[
                    {"name": "list_todos", "description": "x", "parameters": {}}
                ],
                model="moonshotai/kimi-k2.5",
            )
            events: list[Any] = []
            send_value: ToolCallResult | None = None
            while True:
                try:
                    event = await gen.asend(send_value)
                except StopAsyncIteration:
                    break
                send_value = None
                events.append(event)
                if isinstance(event, ToolCallRequest):
                    send_value = ToolCallResult(
                        id=event.id, ok=True, summary="ok", payload={}
                    )
        finally:
            await provider.aclose()
    tool_requests = [e for e in events if isinstance(e, ToolCallRequest)]
    assert len(tool_requests) == 1
    assert tool_requests[0].name == "list_todos"
    deltas = [e.delta for e in events if isinstance(e, TokenDelta)]
    assert deltas == ["Found three."]


@pytest.mark.asyncio
async def test_turnloop_enforces_tool_call_limit() -> None:
    """A loop that keeps emitting tool_calls past the limit emits Error and stops."""

    chunk = _sse(
        '{"choices":[{"delta":{"tool_calls":[{"index":0,"id":"tc-x",'
        '"function":{"name":"list_todos","arguments":"{}"}}]},'
        '"finish_reason":"tool_calls"}]}'
    )
    async with respx.mock(assert_all_called=False) as router:
        router.post("https://openrouter.ai/api/v1/chat/completions").respond(
            status_code=200,
            headers={"content-type": "text/event-stream"},
            content=chunk,
        )
        provider = OpenRouterProvider(settings=AgentSettings(openrouter_api_key="x"))
        try:
            loop = TurnLoop(provider=provider, tool_call_limit=2)
            gen = loop.run(
                system_messages=[],
                messages=[{"role": "user", "content": "go"}],
                tools=[{"name": "list_todos", "description": "x", "parameters": {}}],
                model="moonshotai/kimi-k2.5",
            )
            events: list[Any] = []
            send_value: ToolCallResult | None = None
            while True:
                try:
                    event = await gen.asend(send_value)
                except StopAsyncIteration:
                    break
                send_value = None
                events.append(event)
                if isinstance(event, ToolCallRequest):
                    send_value = ToolCallResult(
                        id=event.id, ok=True, summary="ok"
                    )
                if isinstance(event, Error):
                    break
        finally:
            await provider.aclose()
    errors = [e for e in events if isinstance(e, Error)]
    assert errors and errors[0].code == "tool_limit_exceeded"
