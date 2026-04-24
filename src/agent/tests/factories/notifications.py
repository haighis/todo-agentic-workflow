"""Factories for the ``NotificationPreference`` aggregate."""

from __future__ import annotations

from typing import Any
from uuid import uuid4

from ._seed import _get_seeded_faker, iso_utc


def notification_preference(
    *,
    owner_id: str | None = None,
    **overrides: Any,
) -> dict[str, Any]:
    """Return a dict shaped like the JSON a serialized ``NotificationPreference`` would emit."""
    now = iso_utc()
    payload: dict[str, Any] = {
        "id": str(uuid4()),
        "ownerId": owner_id or str(uuid4()),
        "channelBindings": [],
        "createdAt": now,
        "updatedAt": now,
    }
    payload.update(overrides)
    return payload


def channel_binding(
    *,
    channel: str = "Email",
    is_enabled: bool = True,
    **overrides: Any,
) -> dict[str, Any]:
    """Return a dict shaped like a ``ChannelBinding`` inside a ``NotificationPreference``."""
    fake = _get_seeded_faker()
    address = fake.email() if channel == "Email" else fake.phone_number()
    payload: dict[str, Any] = {
        "id": str(uuid4()),
        "notificationPreferenceId": str(uuid4()),
        "channel": channel,
        "isEnabled": is_enabled,
        "address": address,
        "quietHoursStartLocal": None,
        "quietHoursEndLocal": None,
        "dailyCap": 10,
    }
    payload.update(overrides)
    return payload
