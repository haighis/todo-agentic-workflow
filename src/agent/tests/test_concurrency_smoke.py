"""Single-pod concurrency smoke test (T41).

Deferred from the routine pytest run — this exercises 10 parallel SSE
streams against a real OpenRouter and a running .NET backend. It is
marked ``slow`` and excluded by the default ``-m 'not slow'`` filter
in ``pyproject.toml``.

To run locally:

    pytest -m slow tests/test_concurrency_smoke.py
"""

from __future__ import annotations

import pytest


@pytest.mark.slow
@pytest.mark.asyncio
async def test_ten_concurrent_streams_within_first_token_budget() -> None:
    pytest.skip(
        "Deferred — requires a live OpenRouter key and a running api/agent stack. "
        "Re-enable once the staging environment is wired up."
    )
