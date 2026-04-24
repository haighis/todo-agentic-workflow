"""Factories for ``Conversation`` and ``Message``."""

from __future__ import annotations

from typing import Any
from uuid import uuid4

from ._seed import _get_seeded_faker, iso_utc


def conversation(
    *,
    owner_id: str | None = None,
    **overrides: Any,
) -> dict[str, Any]:
    """Return a dict shaped like the JSON a serialized ``Conversation`` would emit."""
    now = iso_utc()
    payload: dict[str, Any] = {
        "id": str(uuid4()),
        "ownerId": owner_id or str(uuid4()),
        "startedAt": now,
        "lastMessageAt": now,
        "messages": [],
        "createdAt": now,
        "updatedAt": now,
    }
    payload.update(overrides)
    return payload


def message(
    *,
    conversation_id: str | None = None,
    role: str = "user",
    content: str | None = None,
    **overrides: Any,
) -> dict[str, Any]:
    """Return a dict shaped like the JSON a serialized ``Message`` would emit."""
    fake = _get_seeded_faker()
    now = iso_utc()
    payload: dict[str, Any] = {
        "id": str(uuid4()),
        "conversationId": conversation_id or str(uuid4()),
        "role": role,
        "content": content or fake.paragraph(),
        "tokensIn": 0,
        "tokensOut": 0,
        "toolCallsJson": None,
        "createdAt": now,
    }
    payload.update(overrides)
    return payload
