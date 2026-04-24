"""Violet API list endpoints return a PagedResult<T> JSON envelope."""

from __future__ import annotations

from typing import Any


def items_from_paged_json(body: Any) -> list[Any]:
    """Extract the ``items`` array from ``GET /api/v1/*`` list responses.

    Shape: ``{ "items": [...], "page", "pageSize", "totalCount", "nextCursor" }``.
    A bare JSON array is accepted for tests or legacy mocks.
    """

    if isinstance(body, list):
        return body
    if isinstance(body, dict):
        inner = body.get("items")
        if isinstance(inner, list):
            return inner
    return []
