"""Configuration for the Violet agent sidecar.

Sprint 0 scaffold: all fields default to empty/placeholder values. Real
configuration failure surfaces later in plan-001 when these values are
actually consumed by LLM and API clients.
"""

from __future__ import annotations

from functools import lru_cache
from pathlib import Path

from pydantic import Field, field_validator
from pydantic_settings import BaseSettings, SettingsConfigDict

# Matches Violet.Api appsettings.Development.json → Auth:AgentService:Token.
# Override AGENT_SERVICE_TOKEN in production / shared environments.
_DEFAULT_DEV_AGENT_SERVICE_TOKEN = "dev-token-not-for-prod-at-least-32-chars-long"


def _repo_local_env_file() -> str | None:
    """`deploy/local/.env` (same as dev-stack.ps1) when running from a full repo checkout.

    In the Docker image only `app/` is copied under `/app/app/`, so `parents[2]`
    does not exist — skip the optional file and rely on process env only.
    """
    app_dir = Path(__file__).resolve().parent  # …/src/agent/app or /app/app
    try:
        repo = app_dir.parents[2]  # …/repo (parent of `src/`)
    except IndexError:
        return None
    f = repo / "deploy" / "local" / ".env"
    return str(f) if f.is_file() else None


_LOCAL_ENV_FILE: str | None = _repo_local_env_file()


class AgentSettings(BaseSettings):
    """Environment-driven configuration for the agent sidecar."""

    api_base_url: str = "http://api:8080"
    openrouter_api_key: str = ""
    agent_service_token: str = Field(
        default=_DEFAULT_DEV_AGENT_SERVICE_TOKEN,
        description="Bearer token for /internal/* on the Api; must match Api Auth:AgentService:Token.",
    )
    agent_chat_model: str = "moonshotai/kimi-k2.5"
    agent_plan_model: str = "anthropic/claude-opus-4.7"
    agent_score_model: str = "anthropic/claude-haiku-4.5"

    model_config = SettingsConfigDict(
        env_prefix="",
        env_nested_delimiter="__",
        case_sensitive=False,
        **({"env_file": _LOCAL_ENV_FILE} if _LOCAL_ENV_FILE else {}),
    )

    @field_validator("agent_service_token", mode="before")
    @classmethod
    def _dev_default_if_blank(cls, v: object) -> object:
        if v is None or (isinstance(v, str) and not v.strip()):
            return _DEFAULT_DEV_AGENT_SERVICE_TOKEN
        return v


@lru_cache
def get_settings() -> AgentSettings:
    """Return a cached AgentSettings instance for FastAPI dependency injection."""

    return AgentSettings()
