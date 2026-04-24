"""Tool registry.

Each tool is an async function:

    async def tool_fn(args: dict, cookie_client: httpx.AsyncClient) -> dict

Registered via the ``@tool(...)`` decorator with a JSON schema. The
schema is the source of truth for both the harness's tool catalogue and
the system-prompt tools block.
"""

from __future__ import annotations

from collections.abc import Awaitable, Callable
from dataclasses import dataclass
from typing import Any

import httpx

ToolFn = Callable[[dict[str, Any], httpx.AsyncClient], Awaitable[dict[str, Any]]]


@dataclass
class ToolSpec:
    name: str
    description: str
    parameters: dict[str, Any]
    fn: ToolFn

    def schema(self) -> dict[str, Any]:
        return {
            "name": self.name,
            "description": self.description,
            "parameters": self.parameters,
        }


_REGISTRY: dict[str, ToolSpec] = {}


def tool(
    *, name: str, description: str, parameters: dict[str, Any]
) -> Callable[[ToolFn], ToolFn]:
    """Register an async function as a tool. Idempotent within a process."""

    def decorator(fn: ToolFn) -> ToolFn:
        _REGISTRY[name] = ToolSpec(
            name=name, description=description, parameters=parameters, fn=fn
        )
        return fn

    return decorator


def registered_tools() -> list[ToolSpec]:
    """Return the current registry as a stable, name-sorted list."""

    return sorted(_REGISTRY.values(), key=lambda s: s.name)


def all_schemas() -> list[dict[str, Any]]:
    """Return the JSON schemas for every registered tool."""

    return [spec.schema() for spec in registered_tools()]


def get(name: str) -> ToolSpec | None:
    return _REGISTRY.get(name)


def reset_for_tests() -> None:
    """Clear the registry. Test-only — production never calls this."""

    _REGISTRY.clear()


# Importing the modules below has the side effect of registering each tool.
# Keep the imports at the bottom so the decorator runs after the registry
# helpers are defined.

from app.tools import (  # noqa: E402, F401  (side-effect imports)
    goals,
    lists,
    notification_preferences,
    reminders,
    todos,
)

__all__ = [
    "ToolFn",
    "ToolSpec",
    "all_schemas",
    "get",
    "registered_tools",
    "reset_for_tests",
    "tool",
]
