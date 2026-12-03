"""Presence: which character is online on which game server, kept alive by heartbeats."""

from __future__ import annotations

import sqlite3
from collections.abc import Sequence
from dataclasses import dataclass

from .database import Database


@dataclass(frozen=True)
class OnlinePlayer:
    character_id: int
    name: str
    level: int
    map: str
    server: str


@dataclass(frozen=True)
class ServerPopulation:
    name: str
    players: int


class PresenceStore:
    def __init__(self, db: Database, ttl_seconds: float) -> None:
        self._db = db
        self._ttl_seconds = ttl_seconds

    def alive_after(self, now: float) -> float:
        """Entries refreshed after this moment still count as online."""
        return now - self._ttl_seconds

    def try_mark_online(self, player: OnlinePlayer, now: float) -> bool:
        """Marks the character online; False when it is already online somewhere."""
        with self._db.transaction() as conn:
            online = conn.execute(
                "SELECT 1 FROM presence WHERE character_id = ? AND last_seen > ?",
                (player.character_id, self.alive_after(now)),
            ).fetchone()
            if online is not None:
                return False
            _touch_server(conn, player.server, now)
            _upsert_player(conn, player, now)
        return True

    def mark_offline(self, character_id: int, server_name: str) -> None:
        with self._db.transaction() as conn:
            conn.execute(
                "DELETE FROM presence WHERE character_id = ? AND server_name = ?",
                (character_id, server_name),
            )

    def replace_server_players(
        self, server_name: str, players: Sequence[OnlinePlayer], now: float
    ) -> None:
        with self._db.transaction() as conn:
            conn.execute(
                "DELETE FROM presence WHERE server_name = ? OR last_seen <= ?",
                (server_name, self.alive_after(now)),
            )
            conn.execute("DELETE FROM servers WHERE last_seen <= ?", (self.alive_after(now),))
            _touch_server(conn, server_name, now)
            for player in players:
                _upsert_player(conn, player, now)

    def list_online(self, now: float) -> list[OnlinePlayer]:
        with self._db.reading() as conn:
            rows = conn.execute(
                "SELECT character_id, name, level, map, server_name FROM presence"
                " WHERE last_seen > ? ORDER BY name",
                (self.alive_after(now),),
            ).fetchall()
        return [
            OnlinePlayer(row["character_id"], row["name"], row["level"], row["map"], row["server_name"])
            for row in rows
        ]

    def server_populations(self, now: float) -> list[ServerPopulation]:
        alive_after = self.alive_after(now)
        with self._db.reading() as conn:
            rows = conn.execute(
                "SELECT s.name, COUNT(p.character_id) AS players FROM servers s"
                " LEFT JOIN presence p ON p.server_name = s.name AND p.last_seen > ?"
                " WHERE s.last_seen > ? GROUP BY s.name ORDER BY s.name",
                (alive_after, alive_after),
            ).fetchall()
        return [ServerPopulation(row["name"], row["players"]) for row in rows]


def _touch_server(conn: sqlite3.Connection, server_name: str, now: float) -> None:
    conn.execute(
        "INSERT INTO servers (name, last_seen) VALUES (?, ?)"
        " ON CONFLICT(name) DO UPDATE SET last_seen = excluded.last_seen",
        (server_name, now),
    )


def _upsert_player(conn: sqlite3.Connection, player: OnlinePlayer, now: float) -> None:
    # Unknown character ids are skipped instead of failing the whole heartbeat.
    conn.execute(
        "INSERT INTO presence (character_id, server_name, name, level, map, last_seen)"
        " SELECT ?, ?, ?, ?, ?, ? WHERE EXISTS (SELECT 1 FROM characters WHERE id = ?)"
        " ON CONFLICT(character_id) DO UPDATE SET server_name = excluded.server_name,"
        " name = excluded.name, level = excluded.level, map = excluded.map,"
        " last_seen = excluded.last_seen",
        (
            player.character_id,
            player.server,
            player.name,
            player.level,
            player.map,
            now,
            player.character_id,
        ),
    )
