from __future__ import annotations

from support import Api, AppFactory, FakeClock, bearer, player


def test_status_is_public_and_empty_at_first(api: Api) -> None:
    assert api.status() == {"online": 0, "servers": [], "version": "0.1.0"}


def test_heartbeat_replaces_the_online_set_of_its_server(api: Api) -> None:
    token = api.token("Alice")
    hero = api.character_id(token, "Hero")
    mage = api.character_id(token, "Mage")
    rogue = api.character_id(token, "Rogue")
    api.heartbeat("world-1", [player(hero, "Hero"), player(mage, "Mage")])
    api.heartbeat("world-2", [player(rogue, "Rogue")])

    response = api.heartbeat("world-1", [player(mage, "Mage")])

    assert response.status_code == 204
    assert api.status() == {
        "online": 2,
        "servers": [{"name": "world-1", "players": 1}, {"name": "world-2", "players": 1}],
        "version": "0.1.0",
    }
    assert api.join(token, hero).status_code == 200
    assert api.join(token, rogue).status_code == 409


def test_online_list_needs_a_login_and_shows_heartbeat_data(api: Api) -> None:
    token = api.token("Alice")
    hero = api.character_id(token, "Hero")
    mage = api.character_id(token, "Mage")
    api.heartbeat("world-1", [player(mage, "Mage", 9, "crypt"), player(hero, "Hero", 4, "town")])

    anonymous = api.client.get("/api/online")
    response = api.client.get("/api/online", headers=bearer(token))

    assert anonymous.status_code == 401
    assert response.status_code == 200
    assert response.json() == {
        "players": [
            {"name": "Hero", "level": 4, "map": "town", "server": "world-1"},
            {"name": "Mage", "level": 9, "map": "crypt", "server": "world-1"},
        ]
    }


def test_presence_expires_without_heartbeat(api: Api, clock: FakeClock) -> None:
    token = api.token("Alice")
    hero = api.character_id(token, "Hero")
    api.heartbeat("world-1", [player(hero)])
    clock.advance(89)
    assert api.status()["online"] == 1
    assert api.delete_character(token, hero).status_code == 409

    clock.advance(1)

    assert api.status() == {"online": 0, "servers": [], "version": "0.1.0"}
    assert api.client.get("/api/online", headers=bearer(token)).json() == {"players": []}
    assert api.delete_character(token, hero).status_code == 204


def test_heartbeats_keep_a_joined_character_online(api: Api, clock: FakeClock) -> None:
    token = api.token("Alice")
    hero = api.character_id(token, "Hero")
    api.join(token, hero, "world-1")

    for _ in range(3):
        clock.advance(60)
        api.heartbeat("world-1", [player(hero)])

    assert api.status()["online"] == 1
    assert api.join(token, hero, "world-2").status_code == 409


def test_presence_ttl_is_configurable(make_app: AppFactory, clock: FakeClock) -> None:
    api = Api(make_app(RIFTSTORM_PRESENCE_TTL_SECONDS="10"))
    hero = api.character_id(api.token("Alice"), "Hero")
    api.heartbeat("world-1", [player(hero)])

    clock.advance(10)

    assert api.status()["online"] == 0


def test_empty_server_is_listed_while_it_sends_heartbeats(api: Api) -> None:
    api.heartbeat("world-1", [])

    assert api.status() == {
        "online": 0,
        "servers": [{"name": "world-1", "players": 0}],
        "version": "0.1.0",
    }


def test_restarted_server_clears_its_players_with_the_first_heartbeat(api: Api) -> None:
    token = api.token("Alice")
    hero = api.character_id(token, "Hero")
    api.join(token, hero, "world-1")

    api.heartbeat("world-1", [])

    assert api.status()["online"] == 0
    assert api.join(token, hero, "world-1").status_code == 200


def test_heartbeat_skips_unknown_characters_and_duplicates(api: Api) -> None:
    hero = api.character_id(api.token("Alice"), "Hero")

    response = api.heartbeat("world-1", [player(hero), player(hero), player(999, "Ghost")])

    assert response.status_code == 204
    assert api.status()["online"] == 1


def test_latest_heartbeat_decides_where_a_character_is(api: Api) -> None:
    token = api.token("Alice")
    hero = api.character_id(token, "Hero")
    api.heartbeat("world-1", [player(hero)])

    api.heartbeat("world-2", [player(hero)])

    assert api.status()["servers"] == [
        {"name": "world-1", "players": 0},
        {"name": "world-2", "players": 1},
    ]
