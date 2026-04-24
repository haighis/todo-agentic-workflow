"""Shared httpx clients for the .NET API.

Two flavours:

* Cookie-forwarding client — for tool calls. The user's session cookie
  is attached per-request via :func:`app.auth.attach_cookie`.
* (Service-token client lives in :mod:`app.internal_client`.)

Both share a common timeout policy and a one-retry-on-5xx transport.

Mutating ``/api/v1/*`` calls require the same ``RequestVerificationToken``
header as the SPA — see :func:`csrf_headers_for_cookie_client`.
"""

from __future__ import annotations

import httpx

from app.config import AgentSettings, get_settings

_DEFAULT_TIMEOUT = httpx.Timeout(connect=2.0, read=30.0, write=10.0, pool=2.0)

CSRF_HEADER = "RequestVerificationToken"
_ANTIFORGERY_PATH = "/api/v1/auth/antiforgery"


async def csrf_headers_for_cookie_client(client: httpx.AsyncClient) -> dict[str, str]:
    """Mint a request token (and antiforgery cookie) for unsafe API verbs.

    The public API enables anti-forgery on POST/PATCH/DELETE under ``/api/v1``.
    Browser clients obtain the token via :func:`GET /api/v1/auth/antiforgery`;
    the sidecar must do the same before each cookie-authenticated mutation.
    """

    r = await client.get(_ANTIFORGERY_PATH)
    r.raise_for_status()
    data = r.json()
    token = data.get("requestToken")
    if not isinstance(token, str) or not token.strip():
        raise RuntimeError(
            "GET /api/v1/auth/antiforgery returned no usable requestToken"
        )
    return {CSRF_HEADER: token}


def _retrying_transport() -> httpx.AsyncHTTPTransport:
    """Build an async transport that retries once on a transport error.

    httpx's built-in ``retries=`` kwarg only retries on connection
    failures (transport errors); 5xx is not transparently retried, which
    is the right default for non-idempotent calls. Tool calls treat 5xx
    as a tool error and surface it to the model.
    """

    return httpx.AsyncHTTPTransport(retries=1)


def build_cookie_client(settings: AgentSettings | None = None) -> httpx.AsyncClient:
    """Build a per-request cookie-forwarding client targeting the .NET API."""

    s = settings or get_settings()
    return httpx.AsyncClient(
        base_url=s.api_base_url,
        timeout=_DEFAULT_TIMEOUT,
        transport=_retrying_transport(),
    )
