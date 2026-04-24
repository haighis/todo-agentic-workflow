"""Tests for the per-use-case model resolver."""

from __future__ import annotations

import pytest

from app.config import AgentSettings
from app.models import resolve_model


def test_resolve_model_returns_chat_default() -> None:
    s = AgentSettings(
        agent_chat_model="moonshotai/kimi-k2.5",
        agent_plan_model="anthropic/claude-opus-4.7",
        agent_score_model="anthropic/claude-haiku-4.5",
    )
    assert resolve_model("chat", s) == "moonshotai/kimi-k2.5"
    assert resolve_model("plan", s) == "anthropic/claude-opus-4.7"
    assert resolve_model("score", s) == "anthropic/claude-haiku-4.5"


def test_resolve_model_rejects_unknown_use() -> None:
    with pytest.raises(ValueError, match="unknown model use"):
        resolve_model("nope", AgentSettings())  # type: ignore[arg-type]
