from __future__ import annotations

from typing import Any

import pytest

from support import START_TIME, Api, AppFactory, bearer


def test_create_character_starts_at_level_one_without_state(api: Api) -> None:
    token = api.token("Alice")

    response = api.create_character(token, "hERO", gender=1, head=7)

    assert response.status_code == 201
    assert response.json() == {
        "id": 1,
        "name": "Hero",
        "gender": 1,
        "head": 7,
        "level": 1,
        "map": "",
        "updated_at": int(START_TIME),
    }


def test_list_shows_own_characters_and_the_limit(api: Api) -> None:
    alice = api.token("Alice")
    bob = api.token("Bob")
    api.character_id(alice, "Hero")
    api.character_id(alice, "Mage")
    api.character_id(bob, "Rogue")

    response = api.client.get("/api/characters", headers=bearer(alice))

    assert response.status_code == 200
    assert [character["name"] for character in response.json()["characters"]] == ["Hero", "Mage"]
    assert response.json()["max_characters"] == 8
    assert [character["name"] for character in api.characters(bob)] == ["Rogue"]


@pytest.mark.parametrize("name", ["ab", "a" * 17, "Her0", "He ro", "Hérö", "Hero\n", "", "a_b"])
def test_create_character_rejects_invalid_names(api: Api, name: str) -> None:
    response = api.create_character(api.token("Alice"), name)

    assert response.status_code == 400
    assert response.json()["error"] == "invalid_character_name"


@pytest.mark.parametrize(("name", "stored"), [("abc", "Abc"), ("A" * 16, "A" + "a" * 15)])
def test_create_character_accepts_boundary_names(api: Api, name: str, stored: str) -> None:
    response = api.create_character(api.token("Alice"), name)

    assert response.status_code == 201
    assert response.json()["name"] == stored


@pytest.mark.parametrize("value", [-1, 256, "1", True, 1.5, None])
def test_create_character_rejects_invalid_gender_and_head(api: Api, value: Any) -> None:
    token = api.token("Alice")

    for response in (
        api.create_character(token, "Hero", gender=value),
        api.create_character(token, "Hero", head=value),
    ):
        assert response.status_code == 422
        assert response.json()["error"] == "invalid_request"
    assert api.characters(token) == []


def test_create_character_accepts_gender_and_head_bounds(api: Api) -> None:
    token = api.token("Alice")

    assert api.create_character(token, "Low", gender=0, head=0).status_code == 201
    assert api.create_character(token, "High", gender=255, head=255).status_code == 201


def test_character_names_are_unique_across_accounts_case_insensitively(api: Api) -> None:
    api.character_id(api.token("Alice"), "Hero")
    bob = api.token("Bob")

    for duplicate in ("Hero", "hero", "HERO"):
        response = api.create_character(bob, duplicate)
        assert response.status_code == 409
        assert response.json()["error"] == "character_name_taken"


def test_character_limit_per_account(make_app: AppFactory) -> None:
    api = Api(make_app(RIFTSTORM_MAX_CHARACTERS="2"))
    alice = api.token("Alice")
    api.character_id(alice, "One")
    api.character_id(alice, "Two")

    response = api.create_character(alice, "Three")

    assert response.status_code == 409
    assert response.json()["error"] == "character_limit_reached"
    assert api.client.get("/api/characters", headers=bearer(alice)).json()["max_characters"] == 2
    assert api.create_character(api.token("Bob"), "Three").status_code == 201


def test_delete_own_character_frees_slot_and_name(api: Api) -> None:
    token = api.token("Alice")
    character_id = api.character_id(token, "Hero")

    response = api.delete_character(token, character_id)

    assert response.status_code == 204
    assert api.characters(token) == []
    assert api.character_id(token, "Hero") != character_id


def test_delete_foreign_or_unknown_character_is_not_found(api: Api) -> None:
    alice = api.token("Alice")
    character_id = api.character_id(alice, "Hero")
    bob = api.token("Bob")

    foreign = api.delete_character(bob, character_id)
    unknown = api.delete_character(bob, 999)

    assert foreign.status_code == unknown.status_code == 404
    assert foreign.json() == unknown.json()
    assert foreign.json()["error"] == "character_not_found"
    assert [character["id"] for character in api.characters(alice)] == [character_id]


def test_delete_is_refused_while_the_character_is_online(api: Api) -> None:
    token = api.token("Alice")
    character_id = api.character_id(token, "Hero")
    assert api.join(token, character_id).status_code == 200

    refused = api.delete_character(token, character_id)

    assert refused.status_code == 409
    assert refused.json()["error"] == "character_online"
    assert api.leave(character_id).status_code == 204
    assert api.delete_character(token, character_id).status_code == 204


def test_deleted_character_is_gone_for_game_servers(api: Api) -> None:
    token = api.token("Alice")
    character_id = api.character_id(token, "Hero")
    api.join(token, character_id)
    api.leave(character_id)

    assert api.delete_character(token, character_id).status_code == 204

    assert api.join(token, character_id).status_code == 403
    assert api.save_state(character_id, {"hp": 1}).status_code == 404
