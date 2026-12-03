"""Player routes: register, login, logout and the account's characters."""

from __future__ import annotations

import logging
import math
from typing import Annotated

from fastapi import APIRouter, Path, Request

from .accounts import (
    PASSWORD_MAX_LENGTH,
    PASSWORD_MIN_LENGTH,
    UsernameTaken,
    is_valid_password,
    is_valid_username,
)
from .characters import (
    Character,
    CharacterLimitReached,
    CharacterNameTaken,
    DeleteOutcome,
    normalize_character_name,
)
from .deps import BearerToken, CurrentAccount, ServicesDep
from .errors import ApiError
from .models import (
    AccountCreated,
    CharacterCreate,
    CharacterList,
    CharacterSummary,
    Credentials,
    LoginResponse,
)

logger = logging.getLogger("riftstorm_auth")
router = APIRouter(prefix="/api")

_RATE_KEY_LENGTH = 64


@router.post("/register", status_code=201)
def register(body: Credentials, services: ServicesDep) -> AccountCreated:
    if not is_valid_username(body.username):
        raise ApiError(
            400,
            "invalid_username",
            "The account name must have 3 to 16 characters: letters, digits or underscore.",
        )
    if not is_valid_password(body.password):
        raise ApiError(
            400,
            "invalid_password",
            f"The password must have {PASSWORD_MIN_LENGTH} to {PASSWORD_MAX_LENGTH} characters.",
        )
    if services.accounts.find_by_username(body.username) is not None:
        raise _username_taken()
    try:
        account = services.accounts.create(
            body.username, services.hasher.hash(body.password), services.clock()
        )
    except UsernameTaken:
        raise _username_taken() from None
    logger.info("Account %d registered", account.id)
    return AccountCreated(account_id=account.id, username=account.username)


@router.post("/login")
def login(body: Credentials, request: Request, services: ServicesDep) -> LoginResponse:
    address = request.client.host if request.client else "unknown"
    user_key = "user:" + body.username.lower()[:_RATE_KEY_LENGTH]
    address_key = "addr:" + address
    wait_seconds = services.limiter.begin_attempt(user_key, address_key)
    if wait_seconds > 0:
        logger.warning("Login attempts from %s are rate limited", address)
        raise ApiError(
            429,
            "too_many_attempts",
            "Too many failed login attempts. Please wait a few minutes and try again.",
            {"Retry-After": str(math.ceil(wait_seconds))},
        )

    account = services.accounts.find_by_username(body.username)
    password_fits = len(body.password) <= PASSWORD_MAX_LENGTH
    stored_hash = account.password_hash if account else services.decoy_password_hash
    verified = services.hasher.verify(body.password if password_fits else "", stored_hash)
    if account is None or not password_fits or not verified:
        logger.info("Failed login from %s", address)
        raise ApiError(401, "invalid_credentials", "Wrong account name or password.")

    services.limiter.reset(user_key)
    services.limiter.forgive(address_key)
    lifetime = services.settings.session_seconds
    token = services.sessions.create(account.id, services.clock(), lifetime)
    logger.info("Account %d logged in", account.id)
    return LoginResponse(
        token=token, expires_in_seconds=lifetime, account_id=account.id, username=account.username
    )


@router.post("/logout", status_code=204)
def logout(token: BearerToken, account: CurrentAccount, services: ServicesDep) -> None:
    services.sessions.delete(token)


@router.get("/characters")
def list_characters(account: CurrentAccount, services: ServicesDep) -> CharacterList:
    characters = services.characters.list_for_account(account.account_id)
    return CharacterList(
        characters=[_summary(character) for character in characters],
        max_characters=services.settings.max_characters,
    )


@router.post("/characters", status_code=201)
def create_character(
    body: CharacterCreate, account: CurrentAccount, services: ServicesDep
) -> CharacterSummary:
    name = normalize_character_name(body.name)
    if name is None:
        raise ApiError(
            400, "invalid_character_name", "The character name must have 3 to 16 letters (A-Z)."
        )
    try:
        character = services.characters.create(
            account.account_id,
            name,
            body.gender,
            body.head,
            services.clock(),
            services.settings.max_characters,
        )
    except CharacterNameTaken:
        raise ApiError(
            409, "character_name_taken", "This character name is already taken."
        ) from None
    except CharacterLimitReached:
        raise ApiError(
            409,
            "character_limit_reached",
            f"An account can have at most {services.settings.max_characters} characters.",
        ) from None
    return _summary(character)


@router.delete("/characters/{character_id}", status_code=204)
def delete_character(
    character_id: Annotated[int, Path(ge=1, le=2**63 - 1)],
    account: CurrentAccount,
    services: ServicesDep,
) -> None:
    outcome = services.characters.delete_if_offline(
        character_id, account.account_id, services.presence.alive_after(services.clock())
    )
    if outcome is DeleteOutcome.NOT_FOUND:
        raise ApiError(404, "character_not_found", "This character does not exist.")
    if outcome is DeleteOutcome.ONLINE:
        raise ApiError(
            409, "character_online", "This character is in the game. Log it out first."
        )


def _username_taken() -> ApiError:
    return ApiError(409, "username_taken", "This account name is already taken.")


def _summary(character: Character) -> CharacterSummary:
    return CharacterSummary(
        id=character.id,
        name=character.name,
        gender=character.gender,
        head=character.head,
        level=character.level,
        map=character.map,
        updated_at=int(character.updated_at),
    )
