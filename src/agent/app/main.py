"""Violet agent sidecar — FastAPI entrypoint.

Exposes:

* ``/health`` — liveness
* ``/health/ready`` — readiness (503 until startup completes)
* ``/metrics`` — Prometheus exposition
* ``POST /api/v1/conversations/{id}/messages`` — SSE chat (plan-001)
* ``POST /internal/score-nudges`` — Hangfire-invoked scoring turn
* ``POST /internal/weekly-review`` — Hangfire-invoked weekly review turn
"""

from __future__ import annotations

from collections.abc import AsyncIterator
from contextlib import asynccontextmanager

import structlog
from fastapi import FastAPI, Response
from prometheus_client import CONTENT_TYPE_LATEST, generate_latest

from app.config import get_settings
from app.routes import conversations as conversations_routes
from app.routes import internal as internal_routes

structlog.configure(
    processors=[
        structlog.contextvars.merge_contextvars,
        structlog.processors.add_log_level,
        structlog.processors.TimeStamper(fmt="iso"),
        # Critical: never log prompt/completion text. The processors below
        # are deliberately limited to structural fields.
        structlog.processors.JSONRenderer(),
    ]
)

logger: structlog.stdlib.BoundLogger = structlog.get_logger().bind(service="violet-agent")

_ready: bool = False


@asynccontextmanager
async def lifespan(app: FastAPI) -> AsyncIterator[None]:
    """Run startup/shutdown hooks; flips the readiness flag on boot."""

    global _ready
    settings = get_settings()
    logger.info(
        "agent.startup",
        api_base_url=settings.api_base_url,
        chat_model=settings.agent_chat_model,
        plan_model=settings.agent_plan_model,
        score_model=settings.agent_score_model,
        agent_service_token_length=len(settings.agent_service_token.strip()),
    )
    if len(settings.agent_service_token.strip()) < 32:
        logger.warning(
            "agent.config.agent_service_token_short",
            hint=(
                "Api validates Auth:AgentService:Token with min length 32; "
                "a shorter token usually means 401 on /internal/* (context fetch + message persistence)."
            ),
        )
    _ready = True
    try:
        yield
    finally:
        _ready = False
        logger.info("agent.shutdown")


app = FastAPI(title="Violet Agent Sidecar", version="0.1.0", lifespan=lifespan)
app.include_router(conversations_routes.router)
app.include_router(internal_routes.router)


@app.get("/health")
async def health() -> dict[str, str]:
    """Liveness probe — always returns 200 while the process is up."""

    return {"status": "ok"}


@app.get("/health/ready")
async def health_ready(response: Response) -> dict[str, str]:
    """Readiness probe — 200 once startup is complete, 503 beforehand."""

    if _ready:
        return {"status": "ready"}
    response.status_code = 503
    return {"status": "starting"}


@app.get("/metrics")
async def metrics() -> Response:
    """Prometheus exposition on the default registry."""

    payload = generate_latest()
    return Response(content=payload, media_type=CONTENT_TYPE_LATEST)
