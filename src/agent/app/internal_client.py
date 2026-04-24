"""Service-token-authenticated client for ``/internal/*`` endpoints.

Wraps ``httpx.AsyncClient`` and **hard-refuses** any path that does not
start with ``/internal/``. This is the only client in the sidecar that
holds the ``AGENT_SERVICE_TOKEN``; making it impossible to misuse for
public-API calls is the entire point.
"""

from __future__ import annotations

from typing import Any
from uuid import UUID

import httpx

from app.api_client import _DEFAULT_TIMEOUT, _retrying_transport
from app.config import AgentSettings, get_settings


class InternalClient:
    """Thin wrapper around ``httpx.AsyncClient`` scoped to ``/internal/*``."""

    def __init__(
        self,
        *,
        acting_user_id: UUID,
        settings: AgentSettings | None = None,
        client: httpx.AsyncClient | None = None,
    ) -> None:
        s = settings or get_settings()
        self._acting_user_id = acting_user_id
        self._owns_client = client is None
        self._client = client or httpx.AsyncClient(
            base_url=s.api_base_url,
            timeout=_DEFAULT_TIMEOUT,
            transport=_retrying_transport(),
        )
        self._headers: dict[str, str] = {
            "Authorization": f"Bearer {s.agent_service_token}",
            "X-Acting-User-Id": str(acting_user_id),
            "Content-Type": "application/json",
        }

    async def aclose(self) -> None:
        if self._owns_client:
            await self._client.aclose()

    @staticmethod
    def _ensure_internal(path: str) -> None:
        if not path.startswith("/internal/"):
            raise ValueError(f"InternalClient cannot call {path}")

    async def get(self, path: str, **kwargs: Any) -> httpx.Response:
        self._ensure_internal(path)
        return await self._client.get(path, headers=self._headers, **kwargs)

    async def post(
        self, path: str, *, json: dict[str, Any] | None = None, **kwargs: Any
    ) -> httpx.Response:
        self._ensure_internal(path)
        return await self._client.post(
            path, headers=self._headers, json=json, **kwargs
        )
