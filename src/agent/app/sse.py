"""Server-Sent Events serialisation.

The wire format is fixed by ``docs/sse-chat-contract.md``:

    event: <name>\\n
    data: <json>\\n\\n
"""

from __future__ import annotations

import json
from typing import Any


def emit(event: str, payload: dict[str, Any]) -> bytes:
    """Serialise an ``(event, payload)`` pair as a single SSE frame."""

    return f"event: {event}\ndata: {json.dumps(payload, separators=(',', ':'))}\n\n".encode()


def emit_comment(text: str) -> bytes:
    """SSE comment frame — useful as a no-op keep-alive in tests."""

    return f": {text}\n\n".encode()
