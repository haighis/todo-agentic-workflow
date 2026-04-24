"""Inline turn loop for the Violet agent sidecar.

Sprint 4 ships a self-authored loop in lieu of a vendored upstream. See
[`HARNESS.md`](../../HARNESS.md) for the rationale and substitution
procedure.

The loop:

1. Calls OpenRouter via the streaming Chat Completions endpoint.
2. Yields parsed token deltas as they arrive.
3. When the model emits a complete tool-call, yields a ``ToolCallRequest``
   and *suspends* — the caller is expected to ``asend`` a
   ``ToolCallResult`` back into the generator.
4. Re-issues the streaming request with the appended tool message, and
   keeps going until ``finish_reason == "stop"`` or the per-turn
   tool-call limit is hit.

The loop is cancellation-clean: an ``asyncio.CancelledError`` raised in
the consumer propagates through the ``async with .stream(...)`` context
manager, which in turn cancels the upstream HTTP request and releases
the connection.
"""

from __future__ import annotations

from collections.abc import AsyncGenerator
from dataclasses import dataclass, field
from typing import Any, Literal
from uuid import uuid4

from app.provider import OpenRouterProvider

# ---------------------------------------------------------------------------
# Public types
# ---------------------------------------------------------------------------


@dataclass(frozen=True)
class TokenDelta:
    kind: Literal["token"] = field(default="token", init=False)
    delta: str = ""


@dataclass(frozen=True)
class ToolCallRequest:
    kind: Literal["tool_call"] = field(default="tool_call", init=False)
    id: str = ""
    name: str = ""
    arguments: dict[str, Any] = field(default_factory=dict)


@dataclass(frozen=True)
class ToolCallResult:
    """Sent back into the generator via ``asend`` after a ``ToolCallRequest``."""

    kind: Literal["tool_result"] = field(default="tool_result", init=False)
    id: str = ""
    ok: bool = True
    summary: str = ""
    payload: dict[str, Any] = field(default_factory=dict)


@dataclass(frozen=True)
class Done:
    kind: Literal["done"] = field(default="done", init=False)


@dataclass(frozen=True)
class Error:
    kind: Literal["error"] = field(default="error", init=False)
    code: str = "harness_error"
    title: str = "An unexpected error occurred."


TurnEvent = TokenDelta | ToolCallRequest | Done | Error


# ---------------------------------------------------------------------------
# Loop
# ---------------------------------------------------------------------------


# Hard cap shared with the SSE handler — kept here as well so the loop
# refuses to recurse indefinitely if the caller forgets to enforce.
DEFAULT_TOOL_CALL_LIMIT = 30


class TurnLoop:
    """Coordinates the streaming chat-completion + tool-use cycle."""

    def __init__(
        self,
        *,
        provider: OpenRouterProvider,
        tool_call_limit: int = DEFAULT_TOOL_CALL_LIMIT,
    ) -> None:
        self._provider = provider
        self._tool_call_limit = tool_call_limit

    async def run(
        self,
        *,
        system_messages: list[dict[str, Any]],
        messages: list[dict[str, Any]],
        tools: list[dict[str, Any]],
        model: str,
    ) -> AsyncGenerator[TurnEvent, ToolCallResult | None]:
        """Drive a single user-turn through OpenRouter.

        The caller iterates using ``async for`` for token deltas, and
        calls ``gen.asend(ToolCallResult(...))`` after each
        ``ToolCallRequest``. Send ``None`` to skip (no tool was
        executed) — the loop will terminate.
        """

        running_messages: list[dict[str, Any]] = [*system_messages, *messages]
        tool_calls_made = 0

        while True:
            # Accumulate streamed tool-call fragments until the chunk's
            # finish_reason tells us the assistant is done with this round.
            partial_tool_calls: dict[int, dict[str, Any]] = {}
            assistant_text_parts: list[str] = []
            finish_reason: str | None = None

            try:
                async for chunk in self._provider.stream_chat(
                    model=model, messages=running_messages, tools=tools
                ):
                    choices = chunk.get("choices") or []
                    if not choices:
                        continue
                    choice = choices[0]
                    delta = choice.get("delta") or {}

                    text_chunk = delta.get("content")
                    if text_chunk:
                        assistant_text_parts.append(text_chunk)
                        yield TokenDelta(delta=text_chunk)

                    for tc_fragment in delta.get("tool_calls") or []:
                        idx = tc_fragment.get("index", 0)
                        slot = partial_tool_calls.setdefault(
                            idx,
                            {"id": "", "name": "", "arguments": ""},
                        )
                        if tc_id := tc_fragment.get("id"):
                            slot["id"] = tc_id
                        fn = tc_fragment.get("function") or {}
                        if name := fn.get("name"):
                            slot["name"] = name
                        if args := fn.get("arguments"):
                            slot["arguments"] += args

                    if reason := choice.get("finish_reason"):
                        finish_reason = reason
            except Exception as exc:
                yield Error(code="upstream_unavailable", title=str(exc)[:200])
                return

            # Append the assistant turn we just received to the running history.
            assistant_message: dict[str, Any] = {
                "role": "assistant",
                "content": "".join(assistant_text_parts),
            }
            if partial_tool_calls:
                assistant_message["tool_calls"] = [
                    {
                        "id": slot["id"] or f"call_{uuid4().hex[:8]}",
                        "type": "function",
                        "function": {
                            "name": slot["name"],
                            "arguments": slot["arguments"] or "{}",
                        },
                    }
                    for slot in partial_tool_calls.values()
                ]
            running_messages.append(assistant_message)

            if not partial_tool_calls or finish_reason == "stop":
                yield Done()
                return

            # Dispatch each tool call back to the caller, await its result,
            # and feed it back as a tool-role message.
            for slot in partial_tool_calls.values():
                tool_calls_made += 1
                if tool_calls_made > self._tool_call_limit:
                    yield Error(
                        code="tool_limit_exceeded",
                        title=f"Tool call limit ({self._tool_call_limit}) exceeded.",
                    )
                    return

                arguments_obj: dict[str, Any] = _parse_arguments(slot["arguments"])
                request = ToolCallRequest(
                    id=slot["id"] or f"call_{uuid4().hex[:8]}",
                    name=slot["name"],
                    arguments=arguments_obj,
                )
                result = yield request
                if result is None:
                    yield Done()
                    return

                running_messages.append(
                    {
                        "role": "tool",
                        "tool_call_id": request.id,
                        "name": request.name,
                        "content": result.summary
                        or ("ok" if result.ok else "error"),
                    }
                )

            # Loop again — the model now sees the tool results and can
            # either keep calling tools or stop.


def _parse_arguments(raw: str) -> dict[str, Any]:
    """Best-effort parse of streamed tool-call arguments JSON."""

    import json

    if not raw:
        return {}
    try:
        parsed = json.loads(raw)
    except json.JSONDecodeError:
        return {"_raw": raw}
    if isinstance(parsed, dict):
        # mypy needs the explicit narrowing here — JSON loads is `Any`.
        return dict(parsed)
    return {"_value": parsed}


__all__ = [
    "DEFAULT_TOOL_CALL_LIMIT",
    "Done",
    "Error",
    "TokenDelta",
    "ToolCallRequest",
    "ToolCallResult",
    "TurnEvent",
    "TurnLoop",
]
