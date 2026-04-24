"""Per-user turn rate limit.

Single-process counter — keyed on the resolved user id (not the cookie
or the ``X-Acting-User-Id`` header value, both of which are caller-set
on the wire). Sufficient for MVP single-pod deployment; future scale-out
will require a Redis-backed rolling window.
"""

# TODO(scale-out): swap the in-process counter for a Redis ZSET keyed
# on user id when the agent service runs more than one pod.

from __future__ import annotations

import time
from collections import deque
from threading import Lock
from uuid import UUID

DEFAULT_WINDOW_SECONDS = 60 * 60
DEFAULT_LIMIT = 60


class TurnRateLimiter:
    """In-process rolling-window counter."""

    def __init__(
        self, *, limit: int = DEFAULT_LIMIT, window_seconds: int = DEFAULT_WINDOW_SECONDS
    ) -> None:
        self._limit = limit
        self._window = window_seconds
        self._buckets: dict[UUID, deque[float]] = {}
        self._lock = Lock()

    def check_and_record(self, user_id: UUID) -> bool:
        """Return ``True`` if the call is allowed, ``False`` if rate-limited."""

        now = time.monotonic()
        with self._lock:
            bucket = self._buckets.setdefault(user_id, deque())
            cutoff = now - self._window
            while bucket and bucket[0] < cutoff:
                bucket.popleft()
            if len(bucket) >= self._limit:
                return False
            bucket.append(now)
            return True


_default_limiter = TurnRateLimiter()


def default_limiter() -> TurnRateLimiter:
    """Return the process-wide default limiter."""

    return _default_limiter
