from __future__ import annotations

import pytest

from riftstorm_auth.__main__ import main
from riftstorm_auth.config import DEV_SERVER_KEY, ConfigError, load_settings

KEY = "a-long-enough-server-key"


def test_defaults() -> None:
    settings = load_settings({"RIFTSTORM_SERVER_KEY": KEY})

    assert settings.db_path == "./riftstorm_accounts.sqlite3"
    assert (settings.host, settings.port) == ("127.0.0.1", 8010)
    assert settings.server_key == KEY
    assert not settings.dev_mode and not settings.uses_dev_key
    assert settings.cors_origins == ()
    assert settings.session_seconds == 12 * 3600
    assert settings.max_characters == 8
    assert settings.presence_ttl_seconds == 90


def test_refuses_to_start_without_server_key() -> None:
    with pytest.raises(ConfigError, match="RIFTSTORM_SERVER_KEY"):
        load_settings({})
    assert main(env={}) == 2


def test_refuses_to_start_with_blank_or_short_server_key() -> None:
    with pytest.raises(ConfigError):
        load_settings({"RIFTSTORM_SERVER_KEY": "   "})
    with pytest.raises(ConfigError):
        load_settings({"RIFTSTORM_SERVER_KEY": DEV_SERVER_KEY})
    assert main(env={"RIFTSTORM_SERVER_KEY": "short"}) == 2


def test_dev_mode_falls_back_to_the_development_key() -> None:
    settings = load_settings({"RIFTSTORM_AUTH_DEV": "1"})

    assert settings.dev_mode and settings.uses_dev_key
    assert settings.server_key == DEV_SERVER_KEY


def test_dev_mode_prefers_a_configured_key() -> None:
    settings = load_settings({"RIFTSTORM_AUTH_DEV": "1", "RIFTSTORM_SERVER_KEY": KEY})

    assert settings.server_key == KEY and not settings.uses_dev_key


def test_only_the_value_1_enables_dev_mode() -> None:
    with pytest.raises(ConfigError):
        load_settings({"RIFTSTORM_AUTH_DEV": "0"})


def test_reads_all_variables() -> None:
    settings = load_settings(
        {
            "RIFTSTORM_SERVER_KEY": KEY,
            "RIFTSTORM_AUTH_DB": "x.sqlite3",
            "RIFTSTORM_AUTH_HOST": "0.0.0.0",
            "RIFTSTORM_AUTH_PORT": "9000",
            "RIFTSTORM_AUTH_CORS_ORIGINS": "https://play.example.com/, http://localhost:8080 ,",
            "RIFTSTORM_SESSION_HOURS": "0.5",
            "RIFTSTORM_MAX_CHARACTERS": "3",
            "RIFTSTORM_PRESENCE_TTL_SECONDS": "30",
        }
    )

    assert (settings.db_path, settings.host, settings.port) == ("x.sqlite3", "0.0.0.0", 9000)
    assert settings.cors_origins == ("https://play.example.com", "http://localhost:8080")
    assert settings.session_seconds == 1800
    assert (settings.max_characters, settings.presence_ttl_seconds) == (3, 30)


@pytest.mark.parametrize(
    ("name", "value"),
    [
        ("RIFTSTORM_AUTH_PORT", "eighty"),
        ("RIFTSTORM_AUTH_PORT", "70000"),
        ("RIFTSTORM_SESSION_HOURS", "0"),
        ("RIFTSTORM_SESSION_HOURS", "nan"),
        ("RIFTSTORM_MAX_CHARACTERS", "0"),
        ("RIFTSTORM_PRESENCE_TTL_SECONDS", "-5"),
        ("RIFTSTORM_AUTH_CORS_ORIGINS", "*"),
        ("RIFTSTORM_AUTH_CORS_ORIGINS", "https://*.example.com"),
        ("RIFTSTORM_AUTH_CORS_ORIGINS", "play.example.com"),
    ],
)
def test_rejects_invalid_values(name: str, value: str) -> None:
    with pytest.raises(ConfigError):
        load_settings({"RIFTSTORM_SERVER_KEY": KEY, name: value})


def test_repr_hides_the_server_key() -> None:
    assert KEY not in repr(load_settings({"RIFTSTORM_SERVER_KEY": KEY}))
