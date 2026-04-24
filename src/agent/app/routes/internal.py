"""Hangfire-invoked internal endpoints hosted on the sidecar.

These are *inbound* to the Python sidecar — Hangfire on the .NET side
calls them. They use the sidecar's own service token for authentication
(same token Plan-007's commit-side endpoints use) and run a short
``plan`` or ``score`` LLM turn to produce structured output.
"""

from __future__ import annotations

from typing import Any

from fastapi import APIRouter, Depends, Header, HTTPException, status
from pydantic import BaseModel

from app.config import AgentSettings, get_settings
from app.harness import Done, Error, TokenDelta, ToolCallRequest, TurnLoop
from app.models import resolve_model
from app.prompts import build_system_messages
from app.provider import OpenRouterProvider

router = APIRouter(prefix="/internal", tags=["internal"])


def _require_service_token(
    authorization: str | None = Header(default=None),
    settings: AgentSettings = Depends(get_settings),
) -> None:
    """Reject anything that doesn't carry the configured service token."""

    expected = f"Bearer {settings.agent_service_token}"
    if not authorization or authorization != expected or not settings.agent_service_token:
        raise HTTPException(
            status_code=status.HTTP_401_UNAUTHORIZED,
            detail="invalid service token",
        )


class ScoreNudgesRequest(BaseModel):
    user_id: str
    todos: list[dict[str, Any]] = []


class ScoreNudgesResponse(BaseModel):
    user_id: str
    summary: str


@router.post("/score-nudges", response_model=ScoreNudgesResponse)
async def score_nudges(
    body: ScoreNudgesRequest,
    _: None = Depends(_require_service_token),
) -> ScoreNudgesResponse:
    """Run the cheap scoring model over a candidate set of todos.

    Returns a single short string for now; the structure can grow as
    plan-002's nudge pipeline matures.
    """

    summary = await _run_oneoff_turn(
        use="score",
        instructions=(
            "You are scoring which of the user's todos most deserves a nudge. "
            "Return one short sentence naming the todo and the reason."
        ),
        user_input=str(body.todos),
    )
    return ScoreNudgesResponse(user_id=body.user_id, summary=summary)


class WeeklyReviewRequest(BaseModel):
    user_id: str
    completed: list[dict[str, Any]] = []
    open: list[dict[str, Any]] = []


class WeeklyReviewResponse(BaseModel):
    user_id: str
    review: str


@router.post("/weekly-review", response_model=WeeklyReviewResponse)
async def weekly_review(
    body: WeeklyReviewRequest,
    _: None = Depends(_require_service_token),
) -> WeeklyReviewResponse:
    """Run the planning model over the past week's completed + open todos."""

    review = await _run_oneoff_turn(
        use="plan",
        instructions=(
            "You are composing the user's weekly review. "
            "Cover wins, misses, and one suggested focus for next week. "
            "Keep it under 150 words. Plain text, no headings."
        ),
        user_input=f"Completed: {body.completed}\nOpen: {body.open}",
    )
    return WeeklyReviewResponse(user_id=body.user_id, review=review)


async def _run_oneoff_turn(*, use: str, instructions: str, user_input: str) -> str:
    """Drive a non-tool turn purely for its text output."""

    from typing import cast

    from app.models import ModelUse

    provider = OpenRouterProvider()
    loop = TurnLoop(provider=provider)
    system_messages = [
        *build_system_messages(tools=[]),
        {"role": "system", "content": instructions},
    ]
    parts: list[str] = []
    gen = loop.run(
        system_messages=system_messages,
        messages=[{"role": "user", "content": user_input}],
        tools=[],
        model=resolve_model(cast(ModelUse, use)),
    )
    try:
        send_value = None
        while True:
            try:
                event = await gen.asend(send_value)
            except StopAsyncIteration:
                break
            send_value = None
            if isinstance(event, TokenDelta):
                parts.append(event.delta)
            elif isinstance(event, Error):
                # Surface as plain text — caller is Hangfire, not a user.
                parts.append(f"[error: {event.code}]")
                break
            elif isinstance(event, ToolCallRequest):
                # No tools available in one-off turns; tell the loop to stop.
                break
            elif isinstance(event, Done):
                break
    finally:
        await gen.aclose()
        await provider.aclose()
    return "".join(parts).strip()


__all__ = ["router"]
