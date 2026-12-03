"""Test doubles and a thin HTTP driver so tests read as scenarios."""

from __future__ import annotations

from collections.abc import Callable
from typing import Any

from fastapi import FastAPI
from fastapi.testclient import TestClient
from httpx import Response

AppFactory = Callable[..., FastAPI]

SERVER_KEY = "test-server-key-0123456789"
PASSWORD = "correct horse battery"
START_TIME = 1_800_000_000.0


class FakeClock:
    def __init__(self, now: float = START_TIME) -> None:
        self.now = now

    def __call__(self) -> float:
        return self.now

    def advance(self, seconds: float) -> None:
        self.now += seconds


def bearer(token: str) -> dict[str, str]:
    return {"Authorization": f"Bearer {token}"}


class Api:
    def __init__(self, app: FastAPI, address: str = "10.0.0.1") -> None:
        self.app = app
        self.client = TestClient(app, client=(address, 50000))

    def from_address(self, address: str) -> Api:
        return Api(self.app, address)

    def register(self, username: str = "Alice", password: str = PASSWORD) -> Response:
        return self.client.post("/api/register", json={"username": username, "password": password})

    def login(self, username: str = "Alice", password: str = PASSWORD) -> Response:
        return self.client.post("/api/login", json={"username": username, "password": password})

    def token(self, username: str = "Alice") -> str:
        """Registers the account and returns a fresh login token."""
        assert self.register(username).status_code == 201
        response = self.login(username)
        assert response.status_code == 200
        return str(response.json()["token"])

    def create_character(
        self, token: str, name: str = "Hero", gender: Any = 1, head: Any = 2
    ) -> Response:
        return self.client.post(
            "/api/characters",
            json={"name": name, "gender": gender, "head": head},
            headers=bearer(token),
        )

    def character_id(self, token: str, name: str = "Hero") -> int:
        response = self.create_character(token, name)
        assert response.status_code == 201
        return int(response.json()["id"])

    def characters(self, token: str) -> list[dict[str, Any]]:
        response = self.client.get("/api/characters", headers=bearer(token))
        assert response.status_code == 200
        return list(response.json()["characters"])

    def delete_character(self, token: str, character_id: int) -> Response:
        return self.client.delete(f"/api/characters/{character_id}", headers=bearer(token))

    def server(
        self, method: str, path: str, body: dict[str, Any], key: str | None = SERVER_KEY
    ) -> Response:
        headers = {"X-Server-Key": key} if key is not None else {}
        return self.client.request(method, f"/api/server{path}", json=body, headers=headers)

    def join(self, token: str, character_id: int, server_name: str = "world-1") -> Response:
        return self.server(
            "POST",
            "/join",
            {"token": token, "character_id": character_id, "server_name": server_name},
        )

    def leave(self, character_id: int, server_name: str = "world-1") -> Response:
        return self.server(
            "POST", "/leave", {"character_id": character_id, "server_name": server_name}
        )

    def save_state(
        self, character_id: int, state: Any, level: int = 5, map_name: str = "greenfields"
    ) -> Response:
        return self.server(
            "PUT",
            f"/characters/{character_id}/state",
            {"state": state, "level": level, "map": map_name},
        )

    def heartbeat(self, server_name: str, players: list[dict[str, Any]]) -> Response:
        return self.server("POST", "/presence", {"server_name": server_name, "players": players})

    def status(self) -> dict[str, Any]:
        response = self.client.get("/api/status")
        assert response.status_code == 200
        return dict(response.json())


def player(character_id: int, name: str = "Hero", level: int = 3, map_name: str = "town") -> dict[str, Any]:
    return {"character_id": character_id, "name": name, "level": level, "map": map_name}
