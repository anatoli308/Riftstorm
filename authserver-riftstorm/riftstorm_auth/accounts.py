"""Accounts: naming rules and storage."""

from __future__ import annotations

import re
import sqlite3
from dataclasses import dataclass, field

from .database import Database

_USERNAME_PATTERN = re.compile(r"[A-Za-z0-9_]{3,16}")
PASSWORD_MIN_LENGTH = 8
PASSWORD_MAX_LENGTH = 128
GM_LEVEL_MAX = 3

_COLUMNS = "id, username, password_hash, gm_level, created_at"


class UsernameTaken(Exception):
    pass


@dataclass(frozen=True)
class Account:
    id: int
    username: str
    password_hash: str = field(repr=False)
    gm_level: int
    created_at: float


def is_valid_username(username: str) -> bool:
    return _USERNAME_PATTERN.fullmatch(username) is not None


def is_valid_password(password: str) -> bool:
    return PASSWORD_MIN_LENGTH <= len(password) <= PASSWORD_MAX_LENGTH


class AccountStore:
    def __init__(self, db: Database) -> None:
        self._db = db

    def create(self, username: str, password_hash: str, now: float) -> Account:
        try:
            with self._db.transaction() as conn:
                cursor = conn.execute(
                    "INSERT INTO accounts (username, password_hash, created_at) VALUES (?, ?, ?)",
                    (username, password_hash, now),
                )
        except sqlite3.IntegrityError:
            raise UsernameTaken(username) from None
        account_id = cursor.lastrowid
        assert account_id is not None
        return Account(account_id, username, password_hash, 0, now)

    def find_by_username(self, username: str) -> Account | None:
        with self._db.reading() as conn:
            row = conn.execute(
                f"SELECT {_COLUMNS} FROM accounts WHERE username = ?", (username,)
            ).fetchone()
        return _account(row) if row else None

    def set_gm_level(self, username: str, gm_level: int) -> bool:
        with self._db.transaction() as conn:
            cursor = conn.execute(
                "UPDATE accounts SET gm_level = ? WHERE username = ?", (gm_level, username)
            )
        return cursor.rowcount > 0

    def list_all(self) -> list[tuple[Account, int]]:
        """Every account with its number of characters."""
        with self._db.reading() as conn:
            rows = conn.execute(
                f"SELECT {_COLUMNS}, (SELECT COUNT(*) FROM characters c"
                " WHERE c.account_id = accounts.id) AS characters"
                " FROM accounts ORDER BY id"
            ).fetchall()
        return [(_account(row), row["characters"]) for row in rows]


def _account(row: sqlite3.Row) -> Account:
    return Account(
        id=row["id"],
        username=row["username"],
        password_hash=row["password_hash"],
        gm_level=row["gm_level"],
        created_at=row["created_at"],
    )
