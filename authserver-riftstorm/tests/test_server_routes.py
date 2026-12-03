from __future__ import annotations

from typing import Any

import pytest

from riftstorm_auth import admin
from riftstorm_auth.routes_server import MAX_STATE_BYTES
from support import START_TIME, Api, FakeClock, player

SERVER_REQUESTS: list[tuple[str, str, dict[str, Any]]] = [
    ("POST", "/join", {"token": "t", "character_id": 1, "server_name": "world-1"}),
    ("PUT", "/characters/1/state", {"state": {}, "level": 1, "map": "town"}),
    ("POST", "/leave", {"character_id": 1, "server_name": "world-1"}),
    ("POST", "/presence", {"server_name": "world-1", "players": []}),
]


@pytest.mark.parametrize("key", [None, "", "wrong-key", "test-server-key-012345678", "dev-server-key"])
@pytest.mark.parametrize(("method", "path", "body"), SERVER_REQUESTS)
def test_server_routes_require_the_server_key(
    api: Api, key: str | None, method: str, path: str, body: dict[str, Any]
) -> None:
    response = api.server(method, path, body, key=key)

    assert response.status_code == 401
    assert response.json()["error"] == "invalid_server_key"


def test_player_token_is_no_server_key(api: Api) -> None:
    token = api.token("Alice")

    response = api.server("POST", "/presence", {"server_name": "w", "players": []}, key=token)

    assert response.status_code == 401
    assert api.status()["servers"] == []


def test_join_returns_account_and_character(api: Api) -> None:
    token = api.token("Alice")
    character_id = api.character_id(token, "Hero")

    response = api.join(token, character_id)

    assert response.status_code == 200
    assert response.json() == {
        "account_id": 1,
        "username": "Alice",
        "gm_level": 0,
        "character": {"id": character_id, "name": "Hero", "gender": 1, "head": 2, "level": 1, "state": None},
    }
    assert api.status()["online"] == 1


def test_join_reports_the_gm_level(api: Api) -> None:
    token = api.token("Alice")
    character_id = api.character_id(token, "Hero")
    assert admin.main(["--db", api.app.state.services.settings.db_path, "set-gm", "alice", "3"]) == 0

    assert api.join(token, character_id).json()["gm_level"] == 3


def test_join_refuses_unknown_and_expired_tokens(api: Api, clock: FakeClock) -> None:
    token = api.token("Alice")
    character_id = api.character_id(token, "Hero")

    unknown = api.join("not-a-token", character_id)
    clock.advance(12 * 3600)
    expired = api.join(token, character_id)

    assert unknown.status_code == expired.status_code == 401
    assert unknown.json()["error"] == expired.json()["error"] == "invalid_token"
    assert api.status()["online"] == 0


def test_join_refuses_a_logged_out_token(api: Api) -> None:
    token = api.token("Alice")
    character_id = api.character_id(token, "Hero")
    api.client.post("/api/logout", headers={"Authorization": f"Bearer {token}"})

    assert api.join(token, character_id).status_code == 401


def test_join_refuses_foreign_and_unknown_characters(api: Api) -> None:
    alice = api.token("Alice")
    character_id = api.character_id(alice, "Hero")
    bob = api.token("Bob")

    foreign = api.join(bob, character_id)
    unknown = api.join(bob, 999)

    assert foreign.status_code == unknown.status_code == 403
    assert foreign.json()["error"] == "character_not_owned"
    assert api.status()["online"] == 0


def test_join_refuses_a_character_that_is_already_online(api: Api) -> None:
    token = api.token("Alice")
    character_id = api.character_id(token, "Hero")
    assert api.join(token, character_id, "world-1").status_code == 200

    same_server = api.join(token, character_id, "world-1")
    other_server = api.join(token, character_id, "world-2")

    assert same_server.status_code == other_server.status_code == 409
    assert same_server.json()["error"] == "already_online"
    assert api.status()["online"] == 1


def test_other_characters_of_the_account_may_join_meanwhile(api: Api) -> None:
    token = api.token("Alice")
    first = api.character_id(token, "Hero")
    second = api.character_id(token, "Mage")

    assert api.join(token, first).status_code == 200
    assert api.join(token, second).status_code == 200


def test_join_works_again_after_leave(api: Api) -> None:
    token = api.token("Alice")
    character_id = api.character_id(token, "Hero")
    api.join(token, character_id, "world-1")

    wrong_server = api.leave(character_id, "world-2")
    still_online = api.join(token, character_id, "world-2")
    left = api.leave(character_id, "world-1")

    assert wrong_server.status_code == left.status_code == 204
    assert still_online.status_code == 409
    assert api.join(token, character_id, "world-2").status_code == 200


def test_join_works_again_after_presence_expired(api: Api, clock: FakeClock) -> None:
    token = api.token("Alice")
    character_id = api.character_id(token, "Hero")
    api.join(token, character_id)
    clock.advance(89)
    assert api.join(token, character_id).status_code == 409

    clock.advance(1)

    assert api.join(token, character_id).status_code == 200


def test_state_round_trip(api: Api, clock: FakeClock) -> None:
    token = api.token("Alice")
    character_id = api.character_id(token, "Hero")
    state = {
        "hp": 120,
        "position": {"x": 1.5, "y": -2.25},
        "inventory": [{"item": "sword", "count": 1}, None],
        "title": "Drachentöter ✓",
        "flags": {"tutorial": True},
    }
    api.join(token, character_id)
    clock.advance(30)

    saved = api.save_state(character_id, state, level=7, map_name="greenfields")
    api.leave(character_id)
    joined = api.join(token, character_id)

    assert saved.status_code == 204
    assert joined.json()["character"]["state"] == state
    assert joined.json()["character"]["level"] == 7
    assert api.characters(token) == [
        {
            "id": character_id,
            "name": "Hero",
            "gender": 1,
            "head": 2,
            "level": 7,
            "map": "greenfields",
            "updated_at": int(START_TIME) + 30,
        }
    ]


def test_state_is_stored_verbatim_even_when_it_looks_like_sql(api: Api) -> None:
    token = api.token("Alice")
    character_id = api.character_id(token, "Hero")
    state = {"note": "'); DROP TABLE characters; --"}

    assert api.save_state(character_id, state, map_name="x'; DELETE FROM accounts; --").status_code == 204

    assert api.join(token, character_id).json()["character"]["state"] == state


def test_state_size_limit(api: Api) -> None:
    token = api.token("Alice")
    character_id = api.character_id(token, "Hero")
    overhead = len('{"blob":""}')
    largest = {"blob": "x" * (MAX_STATE_BYTES - overhead)}
    too_large = {"blob": "x" * (MAX_STATE_BYTES - overhead + 1)}

    accepted = api.save_state(character_id, largest)
    refused = api.save_state(character_id, too_large)
    multibyte = api.save_state(character_id, {"blob": "ä" * (MAX_STATE_BYTES // 2)})

    assert accepted.status_code == 204
    assert refused.status_code == multibyte.status_code == 413
    assert refused.json()["error"] == "state_too_large"
    assert api.join(token, character_id).json()["character"]["state"] == largest


def test_oversized_server_request_is_refused_before_parsing(api: Api) -> None:
    response = api.save_state(1, {"blob": "x" * (1024 * 1024)})

    assert response.status_code == 413
    assert response.json()["error"] == "body_too_large"


@pytest.mark.parametrize(
    "body",
    [
        {"state": [1, 2], "level": 1, "map": "town"},
        {"state": "text", "level": 1, "map": "town"},
        {"state": None, "level": 1, "map": "town"},
        {"level": 1, "map": "town"},
        {"state": {}, "level": 0, "map": "town"},
        {"state": {}, "level": "7", "map": "town"},
        {"state": {}, "level": 1, "map": "m" * 65},
        {"state": {}, "level": 1},
    ],
)
def test_state_rejects_malformed_bodies(api: Api, body: dict[str, Any]) -> None:
    character_id = api.character_id(api.token("Alice"), "Hero")

    response = api.server("PUT", f"/characters/{character_id}/state", body)

    assert response.status_code == 422
    assert response.json()["error"] == "invalid_request"


def test_state_rejects_non_finite_numbers(api: Api) -> None:
    character_id = api.character_id(api.token("Alice"), "Hero")

    response = api.client.put(
        f"/api/server/characters/{character_id}/state",
        content=b'{"state": {"hp": NaN}, "level": 1, "map": "town"}',
        headers={"X-Server-Key": "test-server-key-0123456789", "Content-Type": "application/json"},
    )

    assert response.status_code == 400
    assert response.json()["error"] == "invalid_state"


def test_state_of_unknown_character_is_not_found(api: Api) -> None:
    response = api.save_state(999, {"hp": 1})

    assert response.status_code == 404
    assert response.json()["error"] == "character_not_found"


def test_heartbeat_with_malformed_players_is_rejected(api: Api) -> None:
    broken = player(1) | {"level": "high"}

    response = api.heartbeat("world-1", [broken])

    assert response.status_code == 422
