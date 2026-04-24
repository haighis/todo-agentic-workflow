"""Placeholder for the SSE/chat contract test suite.

This file exists so pytest collection has something to report for the
contract package. The real ``SseChatContractTests`` lands alongside
plan-007's ``/internal/*`` endpoints and plan-001's SSE handler.
"""

from __future__ import annotations

import pytest


@pytest.mark.skip(reason="awaits plan-007 internal endpoints + plan-001 SSE handler")
def test_sse_chat_contract_not_yet_implemented() -> None:
    assert True
