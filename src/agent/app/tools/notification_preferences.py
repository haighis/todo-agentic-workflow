"""Notification preference tools."""

from __future__ import annotations

from typing import Any

import httpx

from app.tools import tool


@tool(
    name="get_notification_preferences",
    description="Get the calling user's notification preferences.",
    parameters={"type": "object", "additionalProperties": False, "properties": {}},
)
async def get_notification_preferences(
    args: dict[str, Any], client: httpx.AsyncClient
) -> dict[str, Any]:
    response = await client.get("/api/v1/notification-preferences")
    response.raise_for_status()
    payload = response.json()
    bindings = payload.get("channelBindings") or []
    return {
        "ok": True,
        "summary": f"User has {len(bindings)} channel binding(s) configured.",
        "payload": payload,
    }
