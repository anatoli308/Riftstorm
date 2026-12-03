from __future__ import annotations

from collections.abc import Callable
from concurrent.futures import ThreadPoolExecutor

from fastapi import FastAPI

from support import Api, AppFactory

WORKERS = 12


def in_parallel(action: Callable[[int], int]) -> list[int]:
    with ThreadPoolExecutor(max_workers=WORKERS) as pool:
        return sorted(pool.map(action, range(WORKERS)))


def test_parallel_creation_never_exceeds_the_character_limit(make_app: AppFactory) -> None:
    app = make_app(RIFTSTORM_MAX_CHARACTERS="3")
    token = Api(app).token("Alice")

    def create(index: int) -> int:
        name = "Hero" + chr(ord("a") + index)
        return Api(app, f"10.0.1.{index}").create_character(token, name).status_code

    assert in_parallel(create) == [201] * 3 + [409] * (WORKERS - 3)
    assert len(Api(app).characters(token)) == 3


def test_parallel_joins_let_exactly_one_server_in(app: FastAPI) -> None:
    api = Api(app)
    token = api.token("Alice")
    character_id = api.character_id(token, "Hero")

    def join(index: int) -> int:
        return Api(app, f"10.0.1.{index}").join(token, character_id, f"world-{index}").status_code

    assert in_parallel(join) == [200] + [409] * (WORKERS - 1)
    assert api.status()["online"] == 1


def test_parallel_wrong_logins_cannot_slip_past_the_rate_limit(app: FastAPI) -> None:
    Api(app).register("Alice")

    def wrong_login(index: int) -> int:
        return Api(app, f"10.0.1.{index}").login("Alice", "wrong password").status_code

    assert in_parallel(wrong_login) == [401] * 5 + [429] * (WORKERS - 5)
