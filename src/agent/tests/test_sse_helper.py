"""Tests for the SSE wire-format helper."""

from __future__ import annotations

from app.sse import emit


def test_emit_produces_event_stream_format() -> None:
    frame = emit("token", {"delta": "hello"})
    assert frame == b'event: token\ndata: {"delta":"hello"}\n\n'


def test_emit_serializes_arbitrary_payloads_compactly() -> None:
    frame = emit("tool_call", {"id": "tc-1", "name": "x", "arguments": {"a": 1}})
    text = frame.decode()
    assert text.startswith("event: tool_call\n")
    assert text.endswith("\n\n")
    assert '"id":"tc-1"' in text
    assert '"arguments":{"a":1}' in text
