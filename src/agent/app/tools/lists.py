"""List-related tools."""

from __future__ import annotations

from typing import Any

import httpx

from app.api_client import csrf_headers_for_cookie_client
from app.paged_response import items_from_paged_json
from app.field_max_lengths import (
    LIST_COLOR_HEX_MAX_LENGTH,
    LIST_DESCRIPTION_MAX,
    LIST_NAME_MAX,
)
from app.tools import tool


@tool(
    name="list_lists",
    description="List the calling user's todo lists.",
    parameters={"type": "object", "additionalProperties": False, "properties": {}},
)
async def list_lists(args: dict[str, Any], client: httpx.AsyncClient) -> dict[str, Any]:
    response = await client.get("/api/v1/lists")
    response.raise_for_status()
    payload = response.json()
    items = items_from_paged_json(payload)
    return {
        "ok": True,
        "summary": f"Returned {len(items)} list(s).",
        "items": items,
    }


@tool(
    name="create_list",
    description=(
        "Create a new todo list. The new list's id is only in the tool result — do not call "
        "create_todo with a list_id in the same tool-call batch as this, or the id will be wrong."
    ),
    parameters={
        "type": "object",
        "additionalProperties": False,
        "required": ["name"],
        "properties": {
            "name": {"type": "string", "maxLength": LIST_NAME_MAX},
            "description": {"type": "string", "maxLength": LIST_DESCRIPTION_MAX},
            "color_hex": {"type": "string", "maxLength": LIST_COLOR_HEX_MAX_LENGTH},
        },
    },
)
async def create_list(args: dict[str, Any], client: httpx.AsyncClient) -> dict[str, Any]:
    body = {
        "name": args["name"],
        "description": args.get("description"),
        "colorHex": args.get("color_hex"),
    }
    headers = await csrf_headers_for_cookie_client(client)
    response = await client.post("/api/v1/lists", json=body, headers=headers)
    response.raise_for_status()
    return {
        "ok": True,
        "summary": f"Created list '{args['name']}'.",
        "item": response.json(),
    }
