"""Shared pytest fixtures for the Violet agent sidecar.

Fixtures opt-in only — nothing here auto-starts. Tests wire up what they
need. The ``respx`` router stubs provide network isolation for tests that
exercise agent code which would otherwise fan out to OpenRouter or the
.NET backend's ``/internal/*`` endpoints.
"""

from __future__ import annotations

from collections.abc import AsyncIterator
from typing import Any
from uuid import uuid4

import httpx
import pytest
import respx

from tests import factories


@pytest.fixture
def api_base_url() -> str:
    """Sentinel base URL both the internal-client stub and the cookie client key on."""
    return "http://api.test"


@pytest.fixture
async def openrouter_stub() -> AsyncIterator[respx.MockRouter]:
    """Yield a respx router that stubs OpenRouter's chat-completions endpoint.

    The default handler returns a scripted SSE token stream. Tests that want
    different token scripts can call ``.respond(...)`` on the returned route
    to override.
    """
    sse_body = (
        'data: {"choices":[{"delta":{"content":"Hello"}}]}\n\n'
        'data: {"choices":[{"delta":{"content":" world"}}]}\n\n'
        "data: [DONE]\n\n"
    )
    async with respx.mock(assert_all_called=False) as router:
        router.post("https://openrouter.ai/api/v1/chat/completions").respond(
            status_code=200,
            headers={"content-type": "text/event-stream"},
            content=sse_body,
        )
        yield router


@pytest.fixture
async def internal_client_stub(api_base_url: str) -> AsyncIterator[respx.MockRouter]:
    """Yield a respx router preloaded with handlers for the backend ``/internal/*`` routes.

    Currently covers:
      * ``POST {api_base_url}/internal/messages`` — returns ``{"messageId": "<uuid>"}``
      * ``GET  {api_base_url}/internal/conversations/{id}/context`` — returns a
        context envelope built from the factories.
    """
    context_payload: dict[str, Any] = {
        "user": factories.user(),
        "today": {"overdue": [], "dueToday": []},
        "messages": [],
    }
    async with respx.mock(assert_all_called=False) as router:
        router.post(f"{api_base_url}/internal/messages").respond(
            status_code=200,
            json={"messageId": str(uuid4())},
        )
        router.get(url__regex=rf"^{api_base_url}/internal/conversations/[^/]+/context$").respond(
            status_code=200,
            json=context_payload,
        )
        yield router


@pytest.fixture
def cookie_forwarding_client(api_base_url: str) -> httpx.AsyncClient:
    """Return an ``httpx.AsyncClient`` preloaded with a placeholder session cookie.

    Used by tests that exercise cookie-pass-through against the .NET backend
    (the sidecar forwards the browser-issued session cookie verbatim — it
    does not mint its own).
    """
    return httpx.AsyncClient(
        base_url=api_base_url,
        cookies={"session": "test-session-cookie"},
    )
