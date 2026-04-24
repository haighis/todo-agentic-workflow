"""Per-use-case model resolver.

Three named uses (chat, plan, score) map to three OpenRouter model ids
configured via env vars. Centralising the lookup keeps the rest of the
codebase from sprinkling string literals or env reads.
"""

from __future__ import annotations

from typing import Literal

from app.config import AgentSettings, get_settings

ModelUse = Literal["chat", "plan", "score"]


def resolve_model(use: ModelUse, settings: AgentSettings | None = None) -> str:
    """Return the OpenRouter model id configured for the given use case."""

    s = settings or get_settings()
    if use == "chat":
        return s.agent_chat_model
    if use == "plan":
        return s.agent_plan_model
    if use == "score":
        return s.agent_score_model
    # Unreachable under the Literal type but keeps mypy happy if a caller
    # widens the argument by accident.
    raise ValueError(f"unknown model use: {use!r}")
