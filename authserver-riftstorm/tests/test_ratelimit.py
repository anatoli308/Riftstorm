from __future__ import annotations

from riftstorm_auth.ratelimit import LoginRateLimiter
from support import FakeClock


def test_blocks_after_the_allowed_failures_until_the_window_ends() -> None:
    clock = FakeClock()
    limiter = LoginRateLimiter(clock, max_failures=3, window_seconds=60)
    assert [limiter.begin_attempt("user:a") for _ in range(3)] == [0.0, 0.0, 0.0]

    clock.advance(20)
    assert limiter.begin_attempt("user:a") == 40

    clock.advance(40)
    assert limiter.begin_attempt("user:a") == 0.0


def test_window_starts_with_the_first_failure_not_the_last() -> None:
    clock = FakeClock()
    limiter = LoginRateLimiter(clock, max_failures=2, window_seconds=60)
    limiter.begin_attempt("k")
    clock.advance(59)
    limiter.begin_attempt("k")
    assert limiter.begin_attempt("k") == 1

    clock.advance(1)

    assert limiter.begin_attempt("k") == 0.0


def test_one_blocked_key_blocks_the_attempt_without_counting_the_others() -> None:
    limiter = LoginRateLimiter(FakeClock(), max_failures=1, window_seconds=60)
    limiter.begin_attempt("user:a")

    assert limiter.begin_attempt("user:a", "addr:1") == 60
    assert limiter.begin_attempt("addr:1") == 0.0


def test_keys_are_independent() -> None:
    limiter = LoginRateLimiter(FakeClock(), max_failures=1, window_seconds=60)
    limiter.begin_attempt("user:a")

    assert limiter.begin_attempt("user:b") == 0.0


def test_forgive_takes_back_one_attempt_and_reset_all() -> None:
    limiter = LoginRateLimiter(FakeClock(), max_failures=2, window_seconds=60)
    limiter.begin_attempt("k")
    limiter.begin_attempt("k")
    assert limiter.begin_attempt("k") > 0

    limiter.forgive("k")
    assert limiter.begin_attempt("k") == 0.0
    assert limiter.begin_attempt("k") > 0

    limiter.reset("k")
    limiter.forgive("unknown")
    assert limiter.begin_attempt("k") == 0.0


def test_expired_windows_are_pruned() -> None:
    clock = FakeClock()
    limiter = LoginRateLimiter(clock, window_seconds=60)
    for index in range(8000):
        limiter.begin_attempt(f"user:{index}")

    clock.advance(60)
    for index in range(8000, 8200):
        limiter.begin_attempt(f"user:{index}")

    assert len(limiter._windows) <= 200
