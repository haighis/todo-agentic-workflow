"""FastAPI dependency providers.

Each provider yields a per-request instance and cleans it up on
generator return. The underlying clients close their httpx pools on
exit.
"""

from __future__ import annotations

from collections.abc import AsyncIterator
from uuid import UUID

import httpx
from fastapi import Depends, HTTPException, Request, status

from app.api_client import build_cookie_client
from app.auth import User, extract_session_cookie, resolve_user
from app.internal_client import InternalClient


async def get_session_cookie(request: Request) -> str:
    """Pull the session cookie off the incoming request or 401."""

    cookie = extract_session_cookie(request)
    if not cookie:
        raise HTTPException(
            status_code=status.HTTP_401_UNAUTHORIZED,
            detail="missing session cookie",
        )
    return cookie


async def get_cookie_client(
    session_cookie: str = Depends(get_session_cookie),
) -> AsyncIterator[httpx.AsyncClient]:
    """Per-request cookie-forwarding client. Closed on generator exit."""

    client = build_cookie_client()
    # auth.attach_cookie sets the cookie on the client jar.
    from app.auth import attach_cookie

    attach_cookie(client, session_cookie)
    try:
        yield client
    finally:
        await client.aclose()


async def get_current_user(
    cookie_client: httpx.AsyncClient = Depends(get_cookie_client),
    session_cookie: str = Depends(get_session_cookie),
) -> User:
    """Resolve the calling user once per request and cache via Depends."""

    return await resolve_user(cookie_client, session_cookie)


async def get_internal_client(
    user: User = Depends(get_current_user),
) -> AsyncIterator[InternalClient]:
    """Per-request service-token client scoped to the resolved user."""

    client = InternalClient(acting_user_id=UUID(str(user.id)))
    try:
        yield client
    finally:
        await client.aclose()
