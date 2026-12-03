"""Login sessions: random bearer tokens, stored only as SHA-256 hashes."""

from __future__ import annotations

import hashlib
import secrets
from dataclasses import dataclass

from .database import Database

_TOKEN_BYTES = 32


@dataclass(frozen=True)
class SessionAccount:
    account_id: int
    username: str
    gm_level: int


def hash_token(token: str) -> str:
    return hashlib.sha256(token.encode("utf-8")).hexdigest()


class SessionStore:
    def __init__(self, db: Database) -> None:
        self._db = db

    def create(self, account_id: int, now: float, lifetime_seconds: int) -> str:
        token = secrets.token_urlsafe(_TOKEN_BYTES)
        with self._db.transaction() as conn:
            conn.execute("DELETE FROM sessions WHERE expires_at <= ?", (now,))
            conn.execute(
                "INSERT INTO sessions (token_hash, account_id, created_at, expires_at)"
                " VALUES (?, ?, ?, ?)",
                (hash_token(token), account_id, now, now + lifetime_seconds),
            )
        return token

    def resolve(self, token: str, now: float) -> SessionAccount | None:
        with self._db.reading() as conn:
            row = conn.execute(
                "SELECT a.id, a.username, a.gm_level FROM sessions s"
                " JOIN accounts a ON a.id = s.account_id"
                " WHERE s.token_hash = ? AND s.expires_at > ?",
                (hash_token(token), now),
            ).fetchone()
        if row is None:
            return None
        return SessionAccount(account_id=row["id"], username=row["username"], gm_level=row["gm_level"])

    def delete(self, token: str) -> None:
        with self._db.transaction() as conn:
            conn.execute("DELETE FROM sessions WHERE token_hash = ?", (hash_token(token),))
