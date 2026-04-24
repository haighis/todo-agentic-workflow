"""Factory for the ``TodoItem`` aggregate."""

from __future__ import annotations

from typing import Any
from uuid import uuid4

from ._seed import _get_seeded_faker, iso_utc


def todo(
    *,
    owner_id: str | None = None,
    list_id: str | None = None,
    goal_id: str | None = None,
    title: str | None = None,
    is_completed: bool = False,
    priority: str | None = None,
    due_date: str | None = None,
    **overrides: Any,
) -> dict[str, Any]:
    """Return a dict shaped like the JSON a serialized ``TodoItem`` would emit."""
    fake = _get_seeded_faker()
    now = iso_utc()
    payload: dict[str, Any] = {
        "id": str(uuid4()),
        "ownerId": owner_id or str(uuid4()),
        "listId": list_id,
        "goalId": goal_id,
        "title": title or fake.sentence(nb_words=4).rstrip("."),
        "description": fake.sentence(),
        "isCompleted": is_completed,
        "completedAt": now if is_completed else None,
        "priority": priority or "None",
        "dueDate": due_date,
        "sortOrder": fake.random_int(min=0, max=1_000),
        "deferralCount": 0,
        "createdAt": now,
        "updatedAt": now,
    }
    payload.update(overrides)
    return payload
