"""Test factories for the Violet agent sidecar.

Each module returns plain ``dict`` payloads shaped like the JSON the .NET
API emits (camelCase keys, ISO-8601 timestamps, string GUID ids). The
sidecar never sees C# objects — only serialized JSON — so dicts are the
right level of fidelity for tests.

Factories are seeded off the current pytest node id via
``_get_seeded_faker()`` so repeated runs of the same test produce the same
randomized data. Callers may override any field through ``**overrides``.
"""

from __future__ import annotations

from .conversations import conversation, message
from .goals import goal
from .notifications import channel_binding, notification_preference
from .scheduled_jobs import scheduled_job
from .todo_lists import todo_list
from .todos import todo
from .users import user

__all__ = [
    "channel_binding",
    "conversation",
    "goal",
    "message",
    "notification_preference",
    "scheduled_job",
    "todo",
    "todo_list",
    "user",
]
