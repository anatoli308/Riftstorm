"""Service configuration, read once from environment variables."""

from __future__ import annotations

from collections.abc import Mapping
from dataclasses import dataclass, field

DEFAULT_DB_PATH = "./riftstorm_accounts.sqlite3"
DEFAULT_HOST = "127.0.0.1"
DEFAULT_PORT = 8010
DEV_SERVER_KEY = "dev-server-key"
MIN_SERVER_KEY_LENGTH = 16


class ConfigError(Exception):
    """The environment does not describe a startable service."""


@dataclass(frozen=True)
class Settings:
    db_path: str
    host: str
    port: int
    server_key: str = field(repr=False)
    dev_mode: bool
    uses_dev_key: bool
    cors_origins: tuple[str, ...]
    session_seconds: int
    max_characters: int
    presence_ttl_seconds: int


def load_settings(env: Mapping[str, str]) -> Settings:
    dev_mode = env.get("RIFTSTORM_AUTH_DEV", "").strip() == "1"
    server_key, uses_dev_key = _server_key(env, dev_mode)
    return Settings(
        db_path=env.get("RIFTSTORM_AUTH_DB", "").strip() or DEFAULT_DB_PATH,
        host=env.get("RIFTSTORM_AUTH_HOST", "").strip() or DEFAULT_HOST,
        port=_integer(env, "RIFTSTORM_AUTH_PORT", DEFAULT_PORT, 1, 65535),
        server_key=server_key,
        dev_mode=dev_mode,
        uses_dev_key=uses_dev_key,
        cors_origins=_cors_origins(env),
        session_seconds=_session_seconds(env),
        max_characters=_integer(env, "RIFTSTORM_MAX_CHARACTERS", 8, 1, 1000),
        presence_ttl_seconds=_integer(env, "RIFTSTORM_PRESENCE_TTL_SECONDS", 90, 1, 86400),
    )


def _server_key(env: Mapping[str, str], dev_mode: bool) -> tuple[str, bool]:
    key = env.get("RIFTSTORM_SERVER_KEY", "").strip()
    if not key:
        if dev_mode:
            return DEV_SERVER_KEY, True
        raise ConfigError(
            "RIFTSTORM_SERVER_KEY is not set. Set the shared game-server secret, "
            "or RIFTSTORM_AUTH_DEV=1 for local development."
        )
    if not dev_mode and len(key) < MIN_SERVER_KEY_LENGTH:
        raise ConfigError(
            f"RIFTSTORM_SERVER_KEY must have at least {MIN_SERVER_KEY_LENGTH} characters."
        )
    return key, False


def _integer(env: Mapping[str, str], name: str, default: int, minimum: int, maximum: int) -> int:
    raw = env.get(name, "").strip()
    if not raw:
        return default
    try:
        value = int(raw)
    except ValueError:
        raise ConfigError(f"{name} must be a whole number.") from None
    if not minimum <= value <= maximum:
        raise ConfigError(f"{name} must be between {minimum} and {maximum}.")
    return value


def _session_seconds(env: Mapping[str, str]) -> int:
    name = "RIFTSTORM_SESSION_HOURS"
    raw = env.get(name, "").strip()
    if not raw:
        return 12 * 3600
    try:
        hours = float(raw)
    except ValueError:
        raise ConfigError(f"{name} must be a number.") from None
    seconds = int(hours * 3600) if 0 < hours <= 24 * 365 else 0
    if seconds < 1:
        raise ConfigError(f"{name} must be a positive number of hours (at most one year).")
    return seconds


def _cors_origins(env: Mapping[str, str]) -> tuple[str, ...]:
    origins: list[str] = []
    for raw in env.get("RIFTSTORM_AUTH_CORS_ORIGINS", "").split(","):
        origin = raw.strip().rstrip("/")
        if not origin:
            continue
        if "*" in origin:
            raise ConfigError("RIFTSTORM_AUTH_CORS_ORIGINS must list exact origins, no wildcard.")
        if not origin.startswith(("http://", "https://")):
            raise ConfigError(f"CORS origin '{origin}' must start with http:// or https://.")
        origins.append(origin)
    return tuple(origins)
