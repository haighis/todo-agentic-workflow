"""Shared helpers for seeding faker off the current pytest node id.

The pytest runner sets ``PYTEST_CURRENT_TEST`` for the duration of each
test. Seeding off that value means every test gets its own stable sequence
of randomized values while still varying between tests.
"""

from __future__ import annotations

import os
from datetime import UTC, datetime

from faker import Faker


def _get_seeded_faker() -> Faker:
    """Return a ``Faker`` seeded off the current pytest node id (or "default")."""
    seed = os.environ.get("PYTEST_CURRENT_TEST", "default")
    fake = Faker()
    Faker.seed(seed)
    return fake


def iso_utc(dt: datetime | None = None) -> str:
    """Format a UTC datetime as ISO-8601 with a trailing ``Z``."""
    value = dt or datetime.now(UTC)
    if value.tzinfo is None:
        value = value.replace(tzinfo=UTC)
    return value.astimezone(UTC).strftime("%Y-%m-%dT%H:%M:%S.") + f"{value.microsecond:06d}Z"
