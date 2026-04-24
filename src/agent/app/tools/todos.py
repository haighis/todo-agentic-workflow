"""Todo-related tools — list, today summary, CRUD."""

from __future__ import annotations

from typing import Any

import httpx

from app.api_client import csrf_headers_for_cookie_client
from app.paged_response import items_from_paged_json
from app.field_max_lengths import TODO_DESCRIPTION_MAX, TODO_TITLE_MAX
from app.tools import tool


@tool(
    name="list_todos",
    description="List the calling user's todos, optionally filtered.",
    parameters={
        "type": "object",
        "additionalProperties": False,
        "properties": {
            "completed": {"type": "boolean"},
            "list_id": {"type": "string"},
            "due_before": {"type": "string", "format": "date"},
        },
    },
)
async def list_todos(args: dict[str, Any], client: httpx.AsyncClient) -> dict[str, Any]:
    params = {k: v for k, v in args.items() if v is not None}
    response = await client.get("/api/v1/todos", params=params)
    response.raise_for_status()
    payload = response.json()
    items = items_from_paged_json(payload)
    return {
        "ok": True,
        "summary": f"Returned {len(items)} todo(s).",
        "items": items,
    }


@tool(
    name="get_today_summary",
    description="Get the user's overdue + due-today todo summary.",
    parameters={"type": "object", "additionalProperties": False, "properties": {}},
)
async def get_today_summary(
    args: dict[str, Any], client: httpx.AsyncClient
) -> dict[str, Any]:
    response = await client.get("/api/v1/today")
    response.raise_for_status()
    payload = response.json()
    overdue = len(payload.get("overdue") or [])
    due_today = len(payload.get("dueToday") or [])
    return {
        "ok": True,
        "summary": f"{overdue} overdue, {due_today} due today.",
        "payload": payload,
    }


@tool(
    name="create_todo",
    description=(
        "Create a new todo for the calling user. list_id must be a UUID from list_lists or a "
        "prior create_list result. If the list was just created, wait until that tool has returned "
        "and use item.id; never guess a list_id in the same turn as create_list."
    ),
    parameters={
        "type": "object",
        "additionalProperties": False,
        "required": ["title"],
        "properties": {
            "title": {"type": "string", "maxLength": TODO_TITLE_MAX},
            "description": {"type": "string", "maxLength": TODO_DESCRIPTION_MAX},
            "list_id": {"type": "string"},
            "goal_id": {"type": "string"},
            "due_date": {"type": "string", "format": "date-time"},
            "priority": {"type": "string", "enum": ["None", "Low", "Medium", "High"]},
        },
    },
)
async def create_todo(args: dict[str, Any], client: httpx.AsyncClient) -> dict[str, Any]:
    body = {
        "title": args["title"],
        "description": args.get("description"),
        "listId": args.get("list_id"),
        "goalId": args.get("goal_id"),
        "dueDate": args.get("due_date"),
        "priority": args.get("priority", "None"),
    }
    headers = await csrf_headers_for_cookie_client(client)
    response = await client.post("/api/v1/todos", json=body, headers=headers)
    response.raise_for_status()
    created = response.json()
    return {
        "ok": True,
        "summary": f"Created todo '{args['title']}'.",
        "item": created,
    }


@tool(
    name="update_todo",
    description="Update an existing todo.",
    parameters={
        "type": "object",
        "additionalProperties": False,
        "required": ["id"],
        "properties": {
            "id": {"type": "string"},
            "title": {"type": "string", "maxLength": TODO_TITLE_MAX},
            "description": {"type": "string", "maxLength": TODO_DESCRIPTION_MAX},
            "due_date": {"type": "string", "format": "date-time"},
            "priority": {"type": "string", "enum": ["None", "Low", "Medium", "High"]},
        },
    },
)
async def update_todo(args: dict[str, Any], client: httpx.AsyncClient) -> dict[str, Any]:
    todo_id = args["id"]
    body = {k: v for k, v in args.items() if k != "id"}
    headers = await csrf_headers_for_cookie_client(client)
    response = await client.patch(f"/api/v1/todos/{todo_id}", json=body, headers=headers)
    response.raise_for_status()
    return {"ok": True, "summary": f"Updated todo {todo_id}.", "item": response.json()}


@tool(
    name="complete_todo",
    description="Mark a todo as completed.",
    parameters={
        "type": "object",
        "additionalProperties": False,
        "required": ["id"],
        "properties": {"id": {"type": "string"}},
    },
)
async def complete_todo(args: dict[str, Any], client: httpx.AsyncClient) -> dict[str, Any]:
    todo_id = args["id"]
    headers = await csrf_headers_for_cookie_client(client)
    response = await client.post(
        f"/api/v1/todos/{todo_id}/complete", headers=headers
    )
    response.raise_for_status()
    return {"ok": True, "summary": f"Completed todo {todo_id}."}


@tool(
    name="defer_todo",
    description="Defer a todo to a new due date.",
    parameters={
        "type": "object",
        "additionalProperties": False,
        "required": ["id", "until"],
        "properties": {
            "id": {"type": "string"},
            "until": {"type": "string", "format": "date-time"},
        },
    },
)
async def defer_todo(args: dict[str, Any], client: httpx.AsyncClient) -> dict[str, Any]:
    todo_id = args["id"]
    headers = await csrf_headers_for_cookie_client(client)
    response = await client.post(
        f"/api/v1/todos/{todo_id}/defer",
        json={"until": args["until"]},
        headers=headers,
    )
    response.raise_for_status()
    return {"ok": True, "summary": f"Deferred todo {todo_id}."}


@tool(
    name="delete_todo",
    description="Delete a todo.",
    parameters={
        "type": "object",
        "additionalProperties": False,
        "required": ["id"],
        "properties": {"id": {"type": "string"}},
    },
)
async def delete_todo(args: dict[str, Any], client: httpx.AsyncClient) -> dict[str, Any]:
    todo_id = args["id"]
    headers = await csrf_headers_for_cookie_client(client)
    response = await client.delete(f"/api/v1/todos/{todo_id}", headers=headers)
    response.raise_for_status()
    return {"ok": True, "summary": f"Deleted todo {todo_id}."}
