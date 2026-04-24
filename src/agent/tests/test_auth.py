"""Tests for the cookie-forwarding auth helpers."""

from __future__ import annotations

from uuid import uuid4

import httpx
import pytest
import respx
from fastapi import HTTPException

from app.auth import attach_cookie, resolve_user


@pytest.mark.asyncio
async def test_resolve_user_forwards_cookie_and_returns_user() -> None:
    user_id = uuid4()
    async with respx.mock(assert_all_called=True) as router:
        route = router.get("http://api.test/api/v1/auth/whoami").respond(
            status_code=200,
            json={
                "id": str(user_id),
                "email": "alice@example.com",
                "displayName": "Alice",
                "ianaTimeZone": "America/Chicago",
            },
        )
        async with httpx.AsyncClient(base_url="http://api.test") as client:
            user = await resolve_user(client, "session-cookie-value")
            assert str(user.id) == str(user_id)
            assert user.display_name == "Alice"
            assert user.iana_time_zone == "America/Chicago"
            request = route.calls.last.request
            cookie_header = request.headers.get("cookie", "")
            assert "session-cookie-value" in cookie_header


@pytest.mark.asyncio
async def test_resolve_user_missing_cookie_raises_401() -> None:
    async with httpx.AsyncClient(base_url="http://api.test") as client:
        with pytest.raises(HTTPException) as exc:
            await resolve_user(client, "")
        assert exc.value.status_code == 401


@pytest.mark.asyncio
async def test_resolve_user_backend_401_raises_401() -> None:
    async with respx.mock(assert_all_called=True) as router:
        router.get("http://api.test/api/v1/auth/whoami").respond(status_code=401)
        async with httpx.AsyncClient(base_url="http://api.test") as client:
            with pytest.raises(HTTPException) as exc:
                await resolve_user(client, "garbage-cookie")
            assert exc.value.status_code == 401


def test_attach_cookie_sets_aspnet_and_aliases() -> None:
    client = httpx.AsyncClient(base_url="http://api.test")
    try:
        attach_cookie(client, "abc123")
        assert client.cookies.get(".AspNetCore.Cookies") == "abc123"
        assert client.cookies.get("violet.session") == "abc123"
        assert client.cookies.get("session") == "abc123"
    finally:
        # Closing synchronously is fine since no requests have been made.
        pass
