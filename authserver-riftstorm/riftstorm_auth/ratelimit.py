"""In-memory limiter for failed logins, per username and per client address."""

from __future__ import annotations

import threading
from collections.abc import Callable
from dataclasses import dataclass

Clock = Callable[[], float]

_PRUNE_THRESHOLD = 4096


@dataclass
class _Window:
    started: float
    failures: int


class LoginRateLimiter:
    """Fixed window per key that starts with the first failed attempt."""

    def __init__(self, clock: Clock, max_failures: int = 5, window_seconds: float = 300.0) -> None:
        self._clock = clock
        self._max_failures = max_failures
        self._window_seconds = window_seconds
        self._windows: dict[str, _Window] = {}
        self._prune_at = _PRUNE_THRESHOLD
        self._lock = threading.Lock()

    def begin_attempt(self, *keys: str) -> float:
        """Returns the seconds to wait when a key is blocked, else counts the attempt and returns 0.

        Counting before the password check keeps parallel requests from slipping past the limit;
        a successful login takes its count back with `forgive` or `reset`.
        """
        now = self._clock()
        with self._lock:
            wait = max((self._remaining(key, now) for key in keys), default=0.0)
            if wait > 0:
                return wait
            if len(self._windows) >= self._prune_at:
                self._prune(now)
            for key in keys:
                window = self._windows.get(key)
                if window is None or self._expired(window, now):
                    self._windows[key] = _Window(started=now, failures=1)
                else:
                    window.failures += 1
            return 0.0

    def forgive(self, key: str) -> None:
        with self._lock:
            window = self._windows.get(key)
            if window is None:
                return
            window.failures -= 1
            if window.failures <= 0:
                del self._windows[key]

    def reset(self, key: str) -> None:
        with self._lock:
            self._windows.pop(key, None)

    def _remaining(self, key: str, now: float) -> float:
        window = self._windows.get(key)
        if window is None or self._expired(window, now):
            return 0.0
        if window.failures < self._max_failures:
            return 0.0
        return window.started + self._window_seconds - now

    def _expired(self, window: _Window, now: float) -> bool:
        return now - window.started >= self._window_seconds

    def _prune(self, now: float) -> None:
        expired = [key for key, window in self._windows.items() if self._expired(window, now)]
        for key in expired:
            del self._windows[key]
        # Doubling keeps the scan amortised when most windows are still running.
        self._prune_at = max(_PRUNE_THRESHOLD, 2 * len(self._windows))
