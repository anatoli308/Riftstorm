from __future__ import annotations

import pytest
from fastapi import FastAPI

from support import PASSWORD, Api, AppFactory, FakeClock, bearer


def test_register_creates_an_account(api: Api) -> None:
    response = api.register("Alice_01")

    assert response.status_code == 201
    assert response.json() == {"account_id": 1, "username": "Alice_01"}


@pytest.mark.parametrize(
    "username", ["ab", "a" * 17, "bad name", "semi;colon", "ümlaut", "newline\n", "", "x' OR 1=1"]
)
def test_register_rejects_invalid_usernames(api: Api, username: str) -> None:
    response = api.register(username)

    assert response.status_code == 400
    assert response.json()["error"] == "invalid_username"


@pytest.mark.parametrize("username", ["abc", "a" * 16, "A_b_3"])
def test_register_accepts_boundary_usernames(api: Api, username: str) -> None:
    assert api.register(username).status_code == 201


@pytest.mark.parametrize("password", ["", "1234567", "x" * 129])
def test_register_rejects_invalid_passwords(api: Api, password: str) -> None:
    response = api.register(password=password)

    assert response.status_code == 400
    assert response.json()["error"] == "invalid_password"


@pytest.mark.parametrize("password", ["12345678", "x" * 128, "pässwörd ✓ ok"])
def test_register_accepts_boundary_passwords(api: Api, password: str) -> None:
    assert api.register(password=password).status_code == 201
    assert api.login(password=password).status_code == 200


def test_register_rejects_duplicates_case_insensitively(api: Api) -> None:
    assert api.register("Alice").status_code == 201

    for duplicate in ("Alice", "alice", "ALICE"):
        response = api.register(duplicate)
        assert response.status_code == 409
        assert response.json()["error"] == "username_taken"


def test_register_never_echoes_the_password(api: Api) -> None:
    secret = "my-secret-password"

    responses = [
        api.register("Alice", secret),
        api.register("Alice", secret),
        api.register("x", secret),
        api.client.post("/api/register", json={"username": 5, "password": secret}),
        api.client.post("/api/login", json={"username": ["Alice"], "password": secret}),
    ]

    assert all(secret not in response.text for response in responses)


def test_login_returns_a_session_token(api: Api) -> None:
    api.register("Alice")

    response = api.login("alice")

    assert response.status_code == 200
    body = response.json()
    assert body["account_id"] == 1
    assert body["username"] == "Alice"
    assert body["expires_in_seconds"] == 12 * 3600
    assert len(body["token"]) >= 43
    assert api.client.get("/api/characters", headers=bearer(body["token"])).status_code == 200


def test_login_failure_does_not_reveal_whether_the_account_exists(api: Api) -> None:
    api.register("Alice")

    wrong_password = api.login("Alice", "wrong password")
    unknown_account = api.login("Nobody", "wrong password")
    oversized_password = api.login("Alice", "x" * 500)

    assert wrong_password.status_code == unknown_account.status_code == 401
    assert wrong_password.json() == unknown_account.json() == oversized_password.json()
    assert wrong_password.json() == {
        "error": "invalid_credentials",
        "message": "Wrong account name or password.",
    }


def test_only_hashes_of_passwords_and_tokens_are_stored(api: Api, app: FastAPI) -> None:
    token = api.token("Alice")

    with app.state.services.db.reading() as conn:
        password_hash = conn.execute("SELECT password_hash FROM accounts").fetchone()[0]
        token_hash = conn.execute("SELECT token_hash FROM sessions").fetchone()[0]
        dump = "\n".join(conn.iterdump())

    assert password_hash.startswith("scrypt$256$8$5$")
    assert PASSWORD not in dump
    assert token not in dump
    assert len(token_hash) == 64


def test_sixth_failed_login_for_a_username_is_rate_limited(api: Api, clock: FakeClock) -> None:
    api.register("Alice")
    for _ in range(5):
        assert api.login("Alice", "wrong password").status_code == 401

    blocked = api.login("alice", "wrong password")
    blocked_elsewhere = api.from_address("10.0.0.2").login("Alice")

    assert blocked.status_code == 429
    assert blocked.json()["error"] == "too_many_attempts"
    assert blocked.headers["Retry-After"] == "300"
    assert blocked_elsewhere.status_code == 429


def test_rate_limit_ends_with_its_window(api: Api, clock: FakeClock) -> None:
    api.register("Alice")
    for _ in range(5):
        api.login("Alice", "wrong password")
    clock.advance(299)
    assert api.login("Alice").status_code == 429

    clock.advance(1)

    assert api.login("Alice").status_code == 200


def test_failed_logins_from_one_address_are_rate_limited(api: Api) -> None:
    api.register("Alice")
    for attempt in range(5):
        assert api.login(f"guess{attempt}", "wrong password").status_code == 401

    assert api.login("Alice").status_code == 429
    assert api.from_address("10.0.0.2").login("Alice").status_code == 200


def test_rate_limited_account_gives_the_same_answer_as_an_unknown_one(api: Api) -> None:
    api.register("Alice")
    other = api.from_address("10.0.0.2")
    for _ in range(5):
        api.login("Alice", "wrong password")
        other.login("Nobody", "wrong password")

    assert api.login("Alice", "wrong password").json() == other.login("Nobody", "x").json()


def test_successful_login_clears_the_failures_of_that_username(api: Api) -> None:
    api.register("Alice")
    for _ in range(4):
        assert api.from_address("10.0.0.2").login("Alice", "wrong password").status_code == 401
    assert api.from_address("10.0.0.3").login("Alice").status_code == 200

    for _ in range(4):
        assert api.from_address("10.0.0.4").login("Alice", "wrong password").status_code == 401

    assert api.from_address("10.0.0.5").login("Alice").status_code == 200


def test_successful_logins_do_not_count_as_failures(api: Api) -> None:
    api.register("Alice")

    assert all(api.login("Alice").status_code == 200 for _ in range(8))


def test_session_expires(api: Api, clock: FakeClock) -> None:
    token = api.token("Alice")
    clock.advance(12 * 3600 - 1)
    assert api.client.get("/api/characters", headers=bearer(token)).status_code == 200

    clock.advance(1)

    response = api.client.get("/api/characters", headers=bearer(token))
    assert response.status_code == 401
    assert response.json()["error"] == "invalid_token"


def test_session_lifetime_is_configurable(make_app: AppFactory) -> None:
    api = Api(make_app(RIFTSTORM_SESSION_HOURS="1"))
    api.register("Alice")

    assert api.login("Alice").json()["expires_in_seconds"] == 3600


def test_logout_deletes_only_that_session(api: Api) -> None:
    first = api.token("Alice")
    second = api.login("Alice").json()["token"]

    response = api.client.post("/api/logout", headers=bearer(first))

    assert response.status_code == 204
    assert response.content == b""
    assert api.client.get("/api/characters", headers=bearer(first)).status_code == 401
    assert api.client.get("/api/characters", headers=bearer(second)).status_code == 200


@pytest.mark.parametrize(
    "headers",
    [{}, {"Authorization": "Bearer"}, {"Authorization": "Bearer unknown"}, {"Authorization": "Basic abc"}],
)
def test_player_routes_require_a_valid_bearer_token(api: Api, headers: dict[str, str]) -> None:
    api.token("Alice")

    for method, path in [
        ("GET", "/api/characters"),
        ("POST", "/api/logout"),
        ("GET", "/api/online"),
        ("DELETE", "/api/characters/1"),
    ]:
        response = api.client.request(method, path, headers=headers)
        assert response.status_code == 401
        assert response.json()["error"] == "invalid_token"
        assert response.headers["WWW-Authenticate"] == "Bearer"
