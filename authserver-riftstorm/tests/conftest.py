from __future__ import annotations

from collections.abc import Iterator
from pathlib import Path

import pytest
from fastapi import FastAPI

from riftstorm_auth.app import create_app
from riftstorm_auth.config import load_settings
from riftstorm_auth.passwords import PasswordHasher
from support import SERVER_KEY, Api, AppFactory, FakeClock


@pytest.fixture
def clock() -> FakeClock:
    return FakeClock()


@pytest.fixture
def make_app(tmp_path: Path, clock: FakeClock) -> Iterator[AppFactory]:
    """Builds apps on their own temporary database; keyword arguments override the environment."""
    apps: list[FastAPI] = []

    def factory(**env: str) -> FastAPI:
        values = {
            "RIFTSTORM_SERVER_KEY": SERVER_KEY,
            "RIFTSTORM_AUTH_DB": str(tmp_path / f"accounts{len(apps)}.sqlite3"),
        }
        values.update(env)
        # Cheap scrypt cost keeps the suite fast; the format is the production one.
        app = create_app(load_settings(values), clock=clock, hasher=PasswordHasher(n=2**8))
        apps.append(app)
        return app

    yield factory
    for app in apps:
        app.state.services.db.close()


@pytest.fixture
def app(make_app: AppFactory) -> FastAPI:
    return make_app()


@pytest.fixture
def api(app: FastAPI) -> Api:
    return Api(app)
