"""Factory for the ``Goal`` aggregate."""

from __future__ import annotations

from typing import Any
from uuid import uuid4

from ._seed import _get_seeded_faker, iso_utc


def goal(
    *,
    owner_id: str | None = None,
    title: str | None = None,
    status: str = "Active",
    **overrides: Any,
) -> dict[str, Any]:
    """Return a dict shaped like the JSON a serialized ``Goal`` would emit."""
    fake = _get_seeded_faker()
    now = iso_utc()
    payload: dict[str, Any] = {
        "id": str(uuid4()),
        "ownerId": owner_id or str(uuid4()),
        "title": title or fake.catch_phrase(),
        "description": fake.sentence(),
        "targetDate": None,
        "status": status,
        "lastDecomposedAt": None,
        "createdAt": now,
        "updatedAt": now,
    }
    payload.update(overrides)
    return payload
