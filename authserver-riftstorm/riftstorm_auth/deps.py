"""Request dependencies: the service bundle, bearer sessions and the game-server key."""

from __future__ import annotations

import hmac
from dataclasses import dataclass, field
from typing import Annotated

from fastapi import Depends, Request

from .accounts import AccountStore
from .characters import CharacterStore
from .config import Settings
from .database import Database
from .errors import ApiError
from .passwords import PasswordHasher
from .presence import PresenceStore
from .ratelimit import Clock, LoginRateLimiter
from .sessions import SessionAccount, SessionStore

_BEARER_PREFIX = "bearer "


@dataclass(frozen=True)
class Services:
    settings: Settings
    clock: Clock
    db: Database
    hasher: PasswordHasher
    limiter: LoginRateLimiter
    accounts: AccountStore
    sessions: SessionStore
    characters: CharacterStore
    presence: PresenceStore
    # Verified for unknown account names so both login failures cost the same time.
    decoy_password_hash: str = field(repr=False)


def get_services(request: Request) -> Services:
    services: Services = request.app.state.services
    return services


ServicesDep = Annotated[Services, Depends(get_services)]


def invalid_session() -> ApiError:
    return ApiError(
        401,
        "invalid_token",
        "Your session is invalid or has expired. Please log in again.",
        {"WWW-Authenticate": "Bearer"},
    )


def bearer_token(request: Request) -> str:
    header = request.headers.get("Authorization", "")
    token = header[len(_BEARER_PREFIX):].strip()
    if not header.lower().startswith(_BEARER_PREFIX) or not token:
        raise invalid_session()
    return token


BearerToken = Annotated[str, Depends(bearer_token)]


def require_account(token: BearerToken, services: ServicesDep) -> SessionAccount:
    account = services.sessions.resolve(token, services.clock())
    if account is None:
        raise invalid_session()
    return account


CurrentAccount = Annotated[SessionAccount, Depends(require_account)]


def require_server_key(request: Request, services: ServicesDep) -> None:
    provided = request.headers.get("X-Server-Key", "")
    expected = services.settings.server_key
    # Header values arrive latin-1 decoded; compare the raw bytes in constant time.
    if not hmac.compare_digest(provided.encode("latin-1"), expected.encode("utf-8")):
        raise ApiError(401, "invalid_server_key", "This route is reserved for game servers.")
