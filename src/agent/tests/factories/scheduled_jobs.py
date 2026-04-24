"""Factory for the ``ScheduledJob`` aggregate."""

from __future__ import annotations

from typing import Any
from uuid import uuid4

from ._seed import iso_utc


def scheduled_job(
    *,
    owner_id: str | None = None,
    job_type: str = "Reminder",
    status: str = "Pending",
    **overrides: Any,
) -> dict[str, Any]:
    """Return a dict shaped like the JSON a serialized ``ScheduledJob`` would emit."""
    now = iso_utc()
    payload: dict[str, Any] = {
        "id": str(uuid4()),
        "ownerId": owner_id or str(uuid4()),
        "hangfireJobId": None,
        "jobType": job_type,
        "scheduledFor": now,
        "status": status,
        "relatedEntityId": None,
        "createdAt": now,
        "updatedAt": now,
    }
    payload.update(overrides)
    return payload
