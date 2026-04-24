"""Cookie-forwarding helpers and ``/api/v1/auth/whoami`` resolution."""

from __future__ import annotations

from uuid import UUID

import httpx
from fastapi import HTTPException, Request, status
from pydantic import BaseModel, Field

SESSION_COOKIE_NAME = "violet.session"

# ASP.NET Core cookie authentication default — must be recognised when forwarding
# browser cookies to ``GET /api/v1/auth/whoami``.
ASP_NET_SESSION_COOKIE_NAME = ".AspNetCore.Cookies"


class User(BaseModel):
    """Resolved identity for the in-flight SSE request."""

    id: UUID
    display_name: str = Field(alias="displayName")
    iana_time_zone: str = Field(alias="ianaTimeZone")
    email: str | None = None

    model_config = {"populate_by_name": True}


def extract_session_cookie(request: Request) -> str | None:
    """Return the session cookie value, or ``None`` if absent.

    Prefer the ASP.NET Core default cookie name (what OAuth issues), then
    Violet's prefixed name and the generic ``session`` fallback used in tests.
    """

    return (
        request.cookies.get(ASP_NET_SESSION_COOKIE_NAME)
        or request.cookies.get(SESSION_COOKIE_NAME)
        or request.cookies.get("session")
    )


def attach_cookie(client: httpx.AsyncClient, session_cookie: str) -> None:
    """Attach the user's session cookie to subsequent requests on this client."""

    # Emit all aliases so ``GET /api/v1/auth/whoami`` sees the ASP.NET cookie jar.
    client.cookies.set(ASP_NET_SESSION_COOKIE_NAME, session_cookie)
    client.cookies.set(SESSION_COOKIE_NAME, session_cookie)
    client.cookies.set("session", session_cookie)


async def resolve_user(client: httpx.AsyncClient, session_cookie: str) -> User:
    """Resolve the calling user via ``GET /api/v1/auth/whoami``.

    The cookie is attached to the client beforehand. Failure modes:

    * Network/HTTP errors → ``HTTPException(503)``.
    * 401/403 from the backend → ``HTTPException(401)``.
    """

    if not session_cookie:
        raise HTTPException(
            status_code=status.HTTP_401_UNAUTHORIZED,
            detail="missing session cookie",
        )
    attach_cookie(client, session_cookie)
    try:
        response = await client.get("/api/v1/auth/whoami")
    except httpx.HTTPError as exc:
        raise HTTPException(
            status_code=status.HTTP_503_SERVICE_UNAVAILABLE,
            detail="upstream auth unavailable",
        ) from exc
    if response.status_code in (401, 403):
        raise HTTPException(
            status_code=status.HTTP_401_UNAUTHORIZED,
            detail="session invalid",
        )
    response.raise_for_status()
    return User.model_validate(response.json())
