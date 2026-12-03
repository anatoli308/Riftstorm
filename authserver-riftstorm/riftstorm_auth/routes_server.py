"""Game-server routes: join, state saving, leave and the presence heartbeat."""

from __future__ import annotations

import json
import logging
from typing import Annotated, Any

from fastapi import APIRouter, Depends, Path

from .deps import ServicesDep, require_server_key
from .errors import ApiError
from .models import (
    JoinCharacter,
    JoinRequest,
    JoinResponse,
    LeaveRequest,
    PresenceHeartbeat,
    StateUpdate,
)
from .presence import OnlinePlayer

logger = logging.getLogger("riftstorm_auth")
router = APIRouter(prefix="/api/server", dependencies=[Depends(require_server_key)])

MAX_STATE_BYTES = 256 * 1024


@router.post("/join")
def join(body: JoinRequest, services: ServicesDep) -> JoinResponse:
    now = services.clock()
    account = services.sessions.resolve(body.token, now)
    if account is None:
        raise ApiError(401, "invalid_token", "The login session is invalid or has expired.")
    character = services.characters.get(body.character_id)
    if character is None or character.account_id != account.account_id:
        raise ApiError(403, "character_not_owned", "This character does not belong to the account.")
    player = OnlinePlayer(
        character.id, character.name, character.level, character.map, body.server_name
    )
    if not services.presence.try_mark_online(player, now):
        raise ApiError(409, "already_online", "This character is already in the game.")
    logger.info("Character %d joined server %r", character.id, body.server_name)
    return JoinResponse(
        account_id=account.account_id,
        username=account.username,
        gm_level=account.gm_level,
        character=JoinCharacter(
            id=character.id,
            name=character.name,
            gender=character.gender,
            head=character.head,
            level=character.level,
            state=json.loads(character.state) if character.state is not None else None,
        ),
    )


@router.put("/characters/{character_id}/state", status_code=204)
def save_state(
    character_id: Annotated[int, Path(ge=1, le=2**63 - 1)],
    body: StateUpdate,
    services: ServicesDep,
) -> None:
    state = _encode_state(body.state)
    if not services.characters.save_state(
        character_id, state, body.level, body.map, services.clock()
    ):
        raise ApiError(404, "character_not_found", "This character does not exist.")


@router.post("/leave", status_code=204)
def leave(body: LeaveRequest, services: ServicesDep) -> None:
    services.presence.mark_offline(body.character_id, body.server_name)


@router.post("/presence", status_code=204)
def presence_heartbeat(body: PresenceHeartbeat, services: ServicesDep) -> None:
    players = [
        OnlinePlayer(player.character_id, player.name, player.level, player.map, body.server_name)
        for player in body.players
    ]
    services.presence.replace_server_players(body.server_name, players, services.clock())


def _encode_state(state: dict[str, Any]) -> str:
    try:
        text = json.dumps(state, separators=(",", ":"), ensure_ascii=False, allow_nan=False)
        size = len(text.encode("utf-8"))
    except (ValueError, RecursionError):
        raise ApiError(400, "invalid_state", "The character state is not valid JSON.") from None
    if size > MAX_STATE_BYTES:
        raise ApiError(413, "state_too_large", "The character state is larger than 256 KiB.")
    return text
