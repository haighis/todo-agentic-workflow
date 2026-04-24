"""Factory for the ``User`` aggregate."""

from __future__ import annotations

from typing import Any
from uuid import uuid4

from ._seed import _get_seeded_faker, iso_utc


def user(
    *,
    id: str | None = None,
    display_name: str | None = None,
    email: str | None = None,
    iana_time_zone: str = "UTC",
    **overrides: Any,
) -> dict[str, Any]:
    """Return a dict shaped like the JSON a serialized ``User`` would emit."""
    fake = _get_seeded_faker()
    now = iso_utc()
    payload: dict[str, Any] = {
        "id": id or str(uuid4()),
        "displayName": display_name or fake.name(),
        "email": email or fake.email(),
        "ianaTimeZone": iana_time_zone,
        "externalIdentities": [],
        "createdAt": now,
        "updatedAt": now,
    }
    payload.update(overrides)
    return payload
