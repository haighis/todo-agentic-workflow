"""Reminder tool — currently stubbed pending plan-002.

The .NET backend's plan-007 only implements ``GET`` and ``DELETE`` on
``/api/v1/scheduled-jobs``. ``POST /api/v1/scheduled-jobs`` is owned by
plan-002 and not yet live. This stub returns a placeholder result and
logs a warning so the model sees a consistent contract while the real
endpoint is being built.
"""

# TODO(plan-002): replace the stub with a real POST against
# /api/v1/scheduled-jobs once that endpoint lands.

from __future__ import annotations

from typing import Any

import httpx
import structlog

from app.tools import tool

logger = structlog.get_logger().bind(component="tools.set_reminder")


@tool(
    name="set_reminder",
    description=(
        "Schedule a reminder. NOTE: the underlying scheduled-jobs POST "
        "endpoint is not yet live — this tool currently returns a "
        "placeholder."
    ),
    parameters={
        "type": "object",
        "additionalProperties": False,
        "required": ["when", "what"],
        "properties": {
            "when": {"type": "string", "format": "date-time"},
            "what": {"type": "string"},
            "channel": {"type": "string", "enum": ["Email", "Sms", "Push"]},
        },
    },
)
async def set_reminder(args: dict[str, Any], client: httpx.AsyncClient) -> dict[str, Any]:
    logger.warning(
        "set_reminder.stub",
        reason="POST /api/v1/scheduled-jobs not yet implemented (plan-002)",
        when=args.get("when"),
    )
    return {
        "ok": True,
        "summary": (
            "Scheduled (stub) — the reminder endpoint is being implemented; "
            "the user will be reminded once plan-002 lands."
        ),
        "payload": {"stub": True, **args},
    }
