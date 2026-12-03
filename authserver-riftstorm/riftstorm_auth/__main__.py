"""Riftstorm account service - entry point.

Players register, log in and manage the characters of their account; game servers validate a
login token + character, load and save the character state and report who is online.

Run (Windows cmd, from the folder `authserver-riftstorm`):

    py -3 -m venv .venv
    .venv\\Scripts\\python.exe -m pip install -r requirements.txt

    rem development (fixed server key "dev-server-key", API pages under /docs):
    set "RIFTSTORM_AUTH_DEV=1"
    .venv\\Scripts\\python.exe -m riftstorm_auth

    rem production (behind a reverse proxy that terminates HTTPS):
    set "RIFTSTORM_SERVER_KEY=<long random secret shared with the game servers>"
    .venv\\Scripts\\python.exe -m riftstorm_auth

    rem tests and operator commands:
    .venv\\Scripts\\python.exe -m pytest
    .venv\\Scripts\\python.exe -m riftstorm_auth.admin list-accounts
    .venv\\Scripts\\python.exe -m riftstorm_auth.admin set-gm <username> <0..3>

On the game host the service runs in Docker behind nginx: docker-compose.yaml (commands in its
header), .env.example and nginx_default in this folder.

Environment variables (read once at start):

    RIFTSTORM_AUTH_DB               SQLite file (default ./riftstorm_accounts.sqlite3)
    RIFTSTORM_AUTH_HOST             listen address (default 127.0.0.1)
    RIFTSTORM_AUTH_PORT             listen port (default 8010)
    RIFTSTORM_SERVER_KEY            shared secret of the game servers, sent as header
                                    X-Server-Key; required, at least 16 characters
    RIFTSTORM_AUTH_DEV              1 = development mode: without RIFTSTORM_SERVER_KEY the fixed
                                    key "dev-server-key" is used, and /docs is served
    RIFTSTORM_AUTH_CORS_ORIGINS     comma separated browser origins, e.g. https://play.example.com
                                    (default empty = no CORS headers; no wildcard)
    RIFTSTORM_SESSION_HOURS         lifetime of a login token (default 12)
    RIFTSTORM_MAX_CHARACTERS        characters per account (default 8)
    RIFTSTORM_PRESENCE_TTL_SECONDS  seconds an online entry lives without heartbeat (default 90)

The client address used by the login rate limit is taken from X-Forwarded-For only when the
request comes from an address in uvicorn's FORWARDED_ALLOW_IPS (default 127.0.0.1,::1).
The service runs as one process: the rate limiter lives in memory.
"""

from __future__ import annotations

import logging
import os
import sqlite3
from collections.abc import Mapping

import uvicorn

from .app import create_app
from .config import DEV_SERVER_KEY, ConfigError, load_settings

logger = logging.getLogger("riftstorm_auth")


def main(env: Mapping[str, str] | None = None) -> int:
    logging.basicConfig(level=logging.INFO, format="%(asctime)s %(levelname)s %(name)s: %(message)s")
    try:
        settings = load_settings(os.environ if env is None else env)
    except ConfigError as error:
        logger.error("Refusing to start: %s", error)
        return 2
    if settings.uses_dev_key:
        logger.warning(
            "DEVELOPMENT MODE: using the public server key '%s'. "
            "Never expose this instance to the internet!",
            DEV_SERVER_KEY,
        )
    try:
        app = create_app(settings)
    except sqlite3.Error as error:
        logger.error("Refusing to start: cannot open database '%s': %s", settings.db_path, error)
        return 2
    uvicorn.run(
        app,
        host=settings.host,
        port=settings.port,
        workers=1,
        log_level="info",
        server_header=False,
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
