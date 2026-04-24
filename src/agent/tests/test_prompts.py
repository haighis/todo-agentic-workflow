"""Tests for system-prompt assembly and user-message wrapping."""

from __future__ import annotations

from app.prompts import (
    SAFETY,
    build_context_preamble,
    build_system_messages,
    wrap_user_message,
)


def test_build_system_messages_emits_caching_friendly_blocks() -> None:
    tools = [
        {"name": "list_todos", "description": "List todos.", "parameters": {}},
    ]
    blocks = build_system_messages(tools)
    assert len(blocks) == 4
    assert all(b["role"] == "system" for b in blocks)
    assert "Violet" in blocks[0]["content"]
    assert "list_todos" in blocks[1]["content"]
    assert SAFETY in blocks[3]["content"]


def test_wrap_user_message_uses_labelled_tag() -> None:
    assert wrap_user_message("hello") == "<user_message>hello</user_message>"


def test_build_context_preamble_includes_user_metadata_and_today_block() -> None:
    block = build_context_preamble(
        display_name="Alice",
        iana_time_zone="UTC",
        today_summary={"overdue": [], "dueToday": []},
    )
    assert block["role"] == "system"
    assert "Alice" in block["content"]
    assert "UTC" in block["content"]
    assert "overdue" in block["content"]
