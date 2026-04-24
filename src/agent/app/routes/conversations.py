"""SSE chat endpoint — the only public route the sidecar owns."""

from __future__ import annotations

import asyncio
import time
from collections.abc import AsyncIterator
from typing import Any
from uuid import UUID

import httpx
import structlog
from fastapi import APIRouter, Depends, HTTPException, Request, status
from fastapi.responses import StreamingResponse
from pydantic import BaseModel, Field

from app import tools as tool_registry
from app.auth import User
from app.dependencies import get_cookie_client, get_current_user, get_internal_client
from app.harness import (
    DEFAULT_TOOL_CALL_LIMIT,
    Done,
    Error,
    TokenDelta,
    ToolCallRequest,
    ToolCallResult,
    TurnLoop,
)
from app.internal_client import InternalClient
from app.metrics import (
    LLM_FIRST_TOKEN_SECONDS,
    LLM_TOTAL_SECONDS,
    TOOL_CALLS_TOTAL,
    TOOL_ERRORS_TOTAL,
)
from app.models import resolve_model
from app.prompts import build_context_preamble, build_system_messages, wrap_user_message
from app.provider import OpenRouterProvider
from app.rate_limit import default_limiter
from app.sse import emit
from app.field_max_lengths import POST_MESSAGE_CONTENT_MAX

logger = structlog.get_logger().bind(component="routes.conversations")

router = APIRouter(prefix="/api/v1/conversations", tags=["conversations"])

HEARTBEAT_SECONDS = 15.0
CONTEXT_MESSAGE_CAP = 20


def _http_tool_error_summary(name: str, exc: httpx.HTTPStatusError) -> str:
    """Surface API problem details to the model (and operator logs) on 4xx/5xx."""
    code = exc.response.status_code
    try:
        body = exc.response.json()
        if isinstance(body, dict):
            title = body.get("title")
            detail = body.get("detail")
            if title and detail:
                return f"Tool {name} failed: HTTP {code} — {title}: {str(detail)[:500]}"
            if title:
                return f"Tool {name} failed: HTTP {code} — {str(title)[:500]}"
            if detail:
                return f"Tool {name} failed: HTTP {code} — {str(detail)[:500]}"
    except Exception:
        pass
    text = (exc.response.text or "").strip()
    if text:
        return f"Tool {name} failed: HTTP {code} — {text[:500]}"
    return f"Tool {name} failed: HTTP {code}"


class PostMessageBody(BaseModel):
    content: str = Field(min_length=1, max_length=POST_MESSAGE_CONTENT_MAX)


@router.post("/{conversation_id}/messages")
async def post_message(
    conversation_id: UUID,
    body: PostMessageBody,
    request: Request,
    user: User = Depends(get_current_user),
    cookie_client: httpx.AsyncClient = Depends(get_cookie_client),
    internal: InternalClient = Depends(get_internal_client),
) -> StreamingResponse:
    """Stream the assistant's reply for a new user message."""

    if not default_limiter().check_and_record(UUID(str(user.id))):
        # Surface the rate limit as a one-event SSE stream so the SPA
        # gets the structured ``error`` shape it knows how to handle.
        async def rate_limited_stream() -> AsyncIterator[bytes]:
            yield emit(
                "error",
                {"code": "rate_limited", "title": "Too many turns this hour."},
            )

        return StreamingResponse(
            rate_limited_stream(),
            media_type="text/event-stream",
            status_code=status.HTTP_429_TOO_MANY_REQUESTS,
        )

    log = logger.bind(
        conversation_id=str(conversation_id),
        acting_user_id=str(user.id),
    )

    return StreamingResponse(
        _stream_turn(
            request=request,
            conversation_id=conversation_id,
            user=user,
            user_message=body.content,
            cookie_client=cookie_client,
            internal=internal,
            log=log,
        ),
        media_type="text/event-stream",
    )


async def _stream_turn(
    *,
    request: Request,
    conversation_id: UUID,
    user: User,
    user_message: str,
    cookie_client: httpx.AsyncClient,
    internal: InternalClient,
    log: Any,
) -> AsyncIterator[bytes]:
    """Drive one turn end-to-end and yield SSE byte frames."""

    # Persist the user's message *before* the model runs so a later
    # crash still leaves a coherent transcript.
    try:
        created = await internal.post(
            "/internal/messages",
            json={
                "conversationId": str(conversation_id),
                "role": "user",
                "body": user_message,
                "status": "Completed",
            },
        )
        created.raise_for_status()
    except Exception as exc:
        log.warning("persist.user.failed", error=str(exc))
        yield emit(
            "error",
            {
                "code": "persistence_unavailable",
                "title": "Could not record the message.",
            },
        )
        return

    # Pull conversation context (capped) + today summary.
    context_payload: dict[str, Any] = {}
    try:
        ctx_response = await internal.get(
            f"/internal/conversations/{conversation_id}/context"
        )
        ctx_response.raise_for_status()
        context_payload = ctx_response.json()
    except Exception as exc:
        log.warning("context.fetch.failed", error=str(exc))

    history = (context_payload.get("messages") or [])[-CONTEXT_MESSAGE_CAP:]
    today_summary = context_payload.get("today")

    schemas = tool_registry.all_schemas()
    system_messages = build_system_messages(schemas)
    system_messages.append(
        build_context_preamble(
            display_name=user.display_name,
            iana_time_zone=user.iana_time_zone,
            today_summary=today_summary,
        )
    )

    chat_messages: list[dict[str, Any]] = []
    for msg in history:
        chat_messages.append(
            {
                "role": msg.get("role", "user"),
                "content": (
                    wrap_user_message(msg.get("content", ""))
                    if msg.get("role") == "user"
                    else msg.get("content", "")
                ),
            }
        )
    chat_messages.append({"role": "user", "content": wrap_user_message(user_message)})

    provider = OpenRouterProvider()
    loop = TurnLoop(provider=provider, tool_call_limit=DEFAULT_TOOL_CALL_LIMIT)

    assistant_buffer: list[str] = []
    final_status = "Completed"
    message_id = ""
    turn_started = time.monotonic()
    first_token_at: float | None = None

    heartbeat_queue: asyncio.Queue[bytes] = asyncio.Queue()
    stop_heartbeat = asyncio.Event()

    async def heartbeat() -> None:
        try:
            while not stop_heartbeat.is_set():
                try:
                    await asyncio.wait_for(
                        stop_heartbeat.wait(), timeout=HEARTBEAT_SECONDS
                    )
                    return
                except TimeoutError:
                    await heartbeat_queue.put(emit("heartbeat", {}))
        except asyncio.CancelledError:
            return

    heartbeat_task = asyncio.create_task(heartbeat())

    gen = loop.run(
        system_messages=system_messages,
        messages=chat_messages,
        tools=schemas,
        model=resolve_model("chat"),
    )

    async def drain_heartbeats() -> AsyncIterator[bytes]:
        while not heartbeat_queue.empty():
            yield heartbeat_queue.get_nowait()

    try:
        send_value: ToolCallResult | None = None
        while True:
            if await request.is_disconnected():
                final_status = "Truncated"
                log.info("client.disconnected")
                break

            try:
                event = await gen.asend(send_value)
            except StopAsyncIteration:
                break
            send_value = None

            async for hb in drain_heartbeats():
                yield hb

            if isinstance(event, TokenDelta):
                if first_token_at is None:
                    first_token_at = time.monotonic()
                    LLM_FIRST_TOKEN_SECONDS.observe(first_token_at - turn_started)
                assistant_buffer.append(event.delta)
                yield emit("token", {"delta": event.delta})
            elif isinstance(event, ToolCallRequest):
                yield emit(
                    "tool_call",
                    {
                        "id": event.id,
                        "name": event.name,
                        "arguments": event.arguments,
                    },
                )
                spec = tool_registry.get(event.name)
                if spec is None:
                    TOOL_ERRORS_TOTAL.labels(
                        name=event.name, code="unknown_tool"
                    ).inc()
                    result = ToolCallResult(
                        id=event.id, ok=False, summary=f"Unknown tool: {event.name}"
                    )
                else:
                    TOOL_CALLS_TOTAL.labels(name=event.name).inc()
                    try:
                        outcome = await spec.fn(event.arguments, cookie_client)
                        result = ToolCallResult(
                            id=event.id,
                            ok=bool(outcome.get("ok", True)),
                            summary=str(outcome.get("summary", "")),
                            payload=outcome,
                        )
                    except httpx.HTTPStatusError as exc:
                        msg = _http_tool_error_summary(event.name, exc)
                        log.warning("tool.http.error", tool=event.name, summary=msg)
                        TOOL_ERRORS_TOTAL.labels(
                            name=event.name, code=str(exc.response.status_code)
                        ).inc()
                        result = ToolCallResult(id=event.id, ok=False, summary=msg)
                    except Exception as exc:
                        TOOL_ERRORS_TOTAL.labels(
                            name=event.name, code="exception"
                        ).inc()
                        result = ToolCallResult(
                            id=event.id,
                            ok=False,
                            summary=f"Tool {event.name} failed: {type(exc).__name__}",
                        )
                yield emit(
                    "tool_result",
                    {
                        "id": result.id,
                        "name": event.name,
                        "ok": result.ok,
                        "summary": result.summary,
                    },
                )
                send_value = result
            elif isinstance(event, Error):
                yield emit("error", {"code": event.code, "title": event.title})
                final_status = "Failed"
                break
            elif isinstance(event, Done):
                break
    except asyncio.CancelledError:
        final_status = "Truncated"
        raise
    except Exception as exc:
        log.error("turn.exception", error=str(exc))
        yield emit(
            "error",
            {"code": "internal_error", "title": "Internal error processing turn."},
        )
        final_status = "Failed"
    finally:
        stop_heartbeat.set()
        heartbeat_task.cancel()
        try:
            await heartbeat_task
        except asyncio.CancelledError:
            pass
        await gen.aclose()
        await provider.aclose()
        LLM_TOTAL_SECONDS.observe(time.monotonic() - turn_started)

        # Persist the assistant message regardless of completion status.
        try:
            persisted = await internal.post(
                "/internal/messages",
                json={
                    "conversationId": str(conversation_id),
                    "role": "assistant",
                    "body": "".join(assistant_buffer) or "(no assistant text)",
                    "status": final_status,
                },
            )
            persisted.raise_for_status()
            raw = persisted.text.strip()
            if not raw:
                raise ValueError(
                    "POST /internal/messages succeeded but returned an empty body "
                    "(expected JSON with messageId)."
                )
            persisted_payload = persisted.json()
            message_id = str(persisted_payload.get("messageId") or "")
        except Exception as exc:
            log.warning("persist.assistant.failed", error=str(exc))

    if final_status == "Completed":
        yield emit("done", {"messageId": message_id})


def _stream_response_for_one_off(events: list[bytes]) -> AsyncIterator[bytes]:
    """Helper used by tests to feed pre-baked SSE byte sequences."""

    async def gen() -> AsyncIterator[bytes]:
        for chunk in events:
            yield chunk

    return gen()


__all__ = ["router"]


def _persistence_check_unused() -> None:
    """Type hint anchor — keeps mypy from complaining about the optional path."""

    _ = HTTPException
