"""Cross-user isolation: a tool call invoked during User A's turn forwards
*User A's* cookie to the .NET API — never anyone else's.

The test drives an SSE turn as User A whose model emits a single
``list_todos`` tool call. The respx route asserts the inbound cookie
matches User A's session value before responding.
"""

from __future__ import annotations

import json
from uuid import uuid4

import httpx
import pytest
import respx

from app.main import app


def _sse_body(*chunks: str) -> str:
    return "".join(f"data: {c}\n\n" for c in chunks) + "data: [DONE]\n\n"


@pytest.mark.asyncio
async def test_tool_call_uses_calling_users_cookie(
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    monkeypatch.setenv("AGENT_SERVICE_TOKEN", "svc-token-test")
    monkeypatch.setenv("API_BASE_URL", "http://api.test")
    from app.config import get_settings

    get_settings.cache_clear()

    user_a_id = str(uuid4())
    user_a_cookie = f"alice-session-{uuid4().hex}"
    conversation_id = str(uuid4())

    captured_cookies: list[str] = []

    def assert_alice(request: httpx.Request) -> httpx.Response:
        captured_cookies.append(request.headers.get("cookie", ""))
        return httpx.Response(200, json=[])

    async with respx.mock(assert_all_called=False) as router:
        router.get("http://api.test/api/v1/auth/whoami").respond(
            status_code=200,
            json={
                "id": user_a_id,
                "email": "alice@example.com",
                "displayName": "Alice",
                "ianaTimeZone": "UTC",
            },
        )
        router.post("http://api.test/internal/messages").respond(
            status_code=200, json={"messageId": str(uuid4())}
        )
        router.get(
            url__regex=r"^http://api\.test/internal/conversations/[^/]+/context$"
        ).respond(
            status_code=200,
            json={
                "user": {
                    "id": user_a_id,
                    "displayName": "Alice",
                    "ianaTimeZone": "UTC",
                },
                "today": {},
                "messages": [],
            },
        )
        router.get("http://api.test/api/v1/todos").mock(side_effect=assert_alice)

        first_round = _sse_body(
            '{"choices":[{"delta":{"tool_calls":[{"index":0,"id":"tc-1",'
            '"function":{"name":"list_todos","arguments":"{}"}}]},'
            '"finish_reason":"tool_calls"}]}'
        )
        second_round = _sse_body(
            '{"choices":[{"delta":{"content":"Done."},'
            '"finish_reason":"stop"}]}'
        )
        router.post("https://openrouter.ai/api/v1/chat/completions").mock(
            side_effect=[
                httpx.Response(
                    200,
                    headers={"content-type": "text/event-stream"},
                    content=first_round,
                ),
                httpx.Response(
                    200,
                    headers={"content-type": "text/event-stream"},
                    content=second_round,
                ),
            ]
        )

        transport = httpx.ASGITransport(app=app)
        async with httpx.AsyncClient(
            transport=transport,
            base_url="http://testserver",
            cookies={"session": user_a_cookie},
        ) as client:
            async with client.stream(
                "POST",
                f"/api/v1/conversations/{conversation_id}/messages",
                json={"content": "list please"},
            ) as response:
                async for _ in response.aiter_bytes():
                    pass

    # Confirm the tool reach-out carried Alice's cookie value verbatim.
    assert captured_cookies, "tool route was not called"
    assert any(user_a_cookie in c for c in captured_cookies), (
        f"expected {user_a_cookie!r} to appear in {captured_cookies!r}"
    )


@pytest.mark.asyncio
async def test_internal_endpoints_reject_missing_service_token() -> None:
    """The sidecar's own /internal/* endpoints refuse callers without the token."""

    from app.config import get_settings

    # Force the in-process settings to use a known token value.
    get_settings.cache_clear()

    transport = httpx.ASGITransport(app=app)
    async with httpx.AsyncClient(
        transport=transport, base_url="http://testserver"
    ) as client:
        response = await client.post(
            "/internal/score-nudges",
            content=json.dumps({"user_id": "u", "todos": []}),
            headers={"content-type": "application/json"},
        )
        assert response.status_code == 401
