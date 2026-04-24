"""Goal-related tools."""

from __future__ import annotations

from typing import Any

import httpx

from app.api_client import csrf_headers_for_cookie_client
from app.paged_response import items_from_paged_json
from app.field_max_lengths import GOAL_DESCRIPTION_MAX, GOAL_TITLE_MAX
from app.tools import tool


@tool(
    name="list_goals",
    description="List the calling user's goals.",
    parameters={"type": "object", "additionalProperties": False, "properties": {}},
)
async def list_goals(args: dict[str, Any], client: httpx.AsyncClient) -> dict[str, Any]:
    response = await client.get("/api/v1/goals")
    response.raise_for_status()
    payload = response.json()
    items = items_from_paged_json(payload)
    return {
        "ok": True,
        "summary": f"Returned {len(items)} goal(s).",
        "items": items,
    }


@tool(
    name="create_goal",
    description="Create a new goal for the calling user.",
    parameters={
        "type": "object",
        "additionalProperties": False,
        "required": ["title"],
        "properties": {
            "title": {"type": "string", "maxLength": GOAL_TITLE_MAX},
            "description": {"type": "string", "maxLength": GOAL_DESCRIPTION_MAX},
            "target_date": {"type": "string", "format": "date"},
        },
    },
)
async def create_goal(args: dict[str, Any], client: httpx.AsyncClient) -> dict[str, Any]:
    body = {
        "title": args["title"],
        "description": args.get("description"),
        "targetDate": args.get("target_date"),
    }
    headers = await csrf_headers_for_cookie_client(client)
    response = await client.post("/api/v1/goals", json=body, headers=headers)
    response.raise_for_status()
    return {
        "ok": True,
        "summary": f"Created goal '{args['title']}'.",
        "item": response.json(),
    }


@tool(
    name="decompose_goal",
    description="Decompose a goal into a draft list of todos.",
    parameters={
        "type": "object",
        "additionalProperties": False,
        "required": ["id"],
        "properties": {"id": {"type": "string"}},
    },
)
async def decompose_goal(
    args: dict[str, Any], client: httpx.AsyncClient
) -> dict[str, Any]:
    goal_id = args["id"]
    headers = await csrf_headers_for_cookie_client(client)
    response = await client.post(
        f"/api/v1/goals/{goal_id}/decompose", headers=headers
    )
    response.raise_for_status()
    return {
        "ok": True,
        "summary": f"Decomposed goal {goal_id}.",
        "payload": response.json(),
    }
