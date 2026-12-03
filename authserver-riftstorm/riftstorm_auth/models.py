"""Request and response bodies of the HTTP API."""

from __future__ import annotations

from typing import Annotated, Any

from pydantic import BaseModel, Field

_SQLITE_MAX_INTEGER = 2**63 - 1

SmallNumber = Annotated[int, Field(strict=True, ge=0, le=255)]
CharacterId = Annotated[int, Field(strict=True, ge=1, le=_SQLITE_MAX_INTEGER)]
Level = Annotated[int, Field(strict=True, ge=1, le=65535)]
MapName = Annotated[str, Field(max_length=64)]
ServerName = Annotated[str, Field(min_length=1, max_length=64)]


class Credentials(BaseModel):
    username: str
    password: str


class AccountCreated(BaseModel):
    account_id: int
    username: str


class LoginResponse(BaseModel):
    token: str
    expires_in_seconds: int
    account_id: int
    username: str


class CharacterCreate(BaseModel):
    name: str
    gender: SmallNumber
    head: SmallNumber


class CharacterSummary(BaseModel):
    id: int
    name: str
    gender: int
    head: int
    level: int
    map: str
    updated_at: int


class CharacterList(BaseModel):
    characters: list[CharacterSummary]
    max_characters: int


class JoinRequest(BaseModel):
    token: Annotated[str, Field(max_length=256)]
    character_id: CharacterId
    server_name: ServerName


class JoinCharacter(BaseModel):
    id: int
    name: str
    gender: int
    head: int
    level: int
    state: dict[str, Any] | None


class JoinResponse(BaseModel):
    account_id: int
    username: str
    gm_level: int
    character: JoinCharacter


class StateUpdate(BaseModel):
    state: dict[str, Any]
    level: Level
    map: MapName


class LeaveRequest(BaseModel):
    character_id: CharacterId
    server_name: ServerName


class PresencePlayer(BaseModel):
    character_id: CharacterId
    name: Annotated[str, Field(min_length=1, max_length=32)]
    level: Level
    map: MapName


class PresenceHeartbeat(BaseModel):
    server_name: ServerName
    players: Annotated[list[PresencePlayer], Field(max_length=10000)]


class OnlinePlayerInfo(BaseModel):
    name: str
    level: int
    map: str
    server: str


class OnlineResponse(BaseModel):
    players: list[OnlinePlayerInfo]


class ServerStatus(BaseModel):
    name: str
    players: int


class StatusResponse(BaseModel):
    online: int
    servers: list[ServerStatus]
    version: str


class Health(BaseModel):
    ok: bool
