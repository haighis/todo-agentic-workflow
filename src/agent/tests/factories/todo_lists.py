"""Factory for the ``TodoList`` aggregate."""

from __future__ import annotations

from typing import Any
from uuid import uuid4

from ._seed import _get_seeded_faker, iso_utc


def todo_list(
    *,
    owner_id: str | None = None,
    name: str | None = None,
    **overrides: Any,
) -> dict[str, Any]:
    """Return a dict shaped like the JSON a serialized ``TodoList`` would emit."""
    fake = _get_seeded_faker()
    now = iso_utc()
    payload: dict[str, Any] = {
        "id": str(uuid4()),
        "ownerId": owner_id or str(uuid4()),
        "name": name or fake.bs().title(),
        "description": fake.sentence(),
        "colorHex": fake.hex_color(),
        "createdAt": now,
        "updatedAt": now,
    }
    payload.update(overrides)
    return payload
