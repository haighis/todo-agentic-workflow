"""Tests for ``InternalClient`` — service-token + path-restriction guarantees."""

from __future__ import annotations

from uuid import uuid4

import pytest
import respx

from app.config import AgentSettings
from app.internal_client import InternalClient


@pytest.mark.asyncio
async def test_internal_client_refuses_non_internal_path() -> None:
    user_id = uuid4()
    client = InternalClient(
        acting_user_id=user_id,
        settings=AgentSettings(
            api_base_url="http://api.test",
            agent_service_token="svc-token-xyz",
        ),
    )
    try:
        with pytest.raises(ValueError, match="cannot call /api/v1/todos"):
            await client.get("/api/v1/todos")
        with pytest.raises(ValueError, match="cannot call /api/v1/whoami"):
            await client.post("/api/v1/whoami", json={})
    finally:
        await client.aclose()


@pytest.mark.asyncio
async def test_internal_client_attaches_service_token_and_acting_user() -> None:
    user_id = uuid4()
    client = InternalClient(
        acting_user_id=user_id,
        settings=AgentSettings(
            api_base_url="http://api.test",
            agent_service_token="svc-token-xyz",
        ),
    )
    try:
        async with respx.mock(assert_all_called=True) as router:
            route = router.get("http://api.test/internal/conversations/abc/context").respond(
                status_code=200, json={"messages": []}
            )
            response = await client.get("/internal/conversations/abc/context")
            assert response.status_code == 200
            sent = route.calls.last.request
            assert sent.headers["authorization"] == "Bearer svc-token-xyz"
            assert sent.headers["x-acting-user-id"] == str(user_id)
    finally:
        await client.aclose()
