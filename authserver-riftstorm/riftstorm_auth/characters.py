"""Characters: naming rules and storage, including the opaque saved state."""

from __future__ import annotations

import re
import sqlite3
from dataclasses import dataclass, field
from enum import Enum

from .database import Database

_NAME_PATTERN = re.compile(r"[A-Za-z]{3,16}")
_COLUMNS = "id, account_id, name, gender, head, level, map, state, updated_at"


class CharacterNameTaken(Exception):
    pass


class CharacterLimitReached(Exception):
    pass


class DeleteOutcome(Enum):
    DELETED = "deleted"
    NOT_FOUND = "not_found"
    ONLINE = "online"


@dataclass(frozen=True)
class Character:
    id: int
    account_id: int
    name: str
    gender: int
    head: int
    level: int
    map: str
    state: str | None = field(repr=False)
    updated_at: float


def normalize_character_name(name: str) -> str | None:
    """Returns the stored spelling, or None when the name breaks the rules."""
    if _NAME_PATTERN.fullmatch(name) is None:
        return None
    return name[0].upper() + name[1:].lower()


class CharacterStore:
    def __init__(self, db: Database) -> None:
        self._db = db

    def list_for_account(self, account_id: int) -> list[Character]:
        with self._db.reading() as conn:
            rows = conn.execute(
                f"SELECT {_COLUMNS} FROM characters WHERE account_id = ? ORDER BY id",
                (account_id,),
            ).fetchall()
        return [_character(row) for row in rows]

    def get(self, character_id: int) -> Character | None:
        with self._db.reading() as conn:
            row = conn.execute(
                f"SELECT {_COLUMNS} FROM characters WHERE id = ?", (character_id,)
            ).fetchone()
        return _character(row) if row else None

    def create(
        self, account_id: int, name: str, gender: int, head: int, now: float, limit: int
    ) -> Character:
        try:
            with self._db.transaction() as conn:
                owned = conn.execute(
                    "SELECT COUNT(*) FROM characters WHERE account_id = ?", (account_id,)
                ).fetchone()[0]
                if owned >= limit:
                    raise CharacterLimitReached()
                cursor = conn.execute(
                    "INSERT INTO characters (account_id, name, gender, head, created_at, updated_at)"
                    " VALUES (?, ?, ?, ?, ?, ?)",
                    (account_id, name, gender, head, now, now),
                )
        except sqlite3.IntegrityError:
            raise CharacterNameTaken(name) from None
        character_id = cursor.lastrowid
        assert character_id is not None
        return Character(character_id, account_id, name, gender, head, 1, "", None, now)

    def save_state(self, character_id: int, state: str, level: int, map_name: str, now: float) -> bool:
        with self._db.transaction() as conn:
            cursor = conn.execute(
                "UPDATE characters SET state = ?, level = ?, map = ?, updated_at = ? WHERE id = ?",
                (state, level, map_name, now, character_id),
            )
        return cursor.rowcount > 0

    def delete_if_offline(
        self, character_id: int, account_id: int, online_after: float
    ) -> DeleteOutcome:
        """Deletes an own character unless its presence was refreshed after `online_after`."""
        with self._db.transaction() as conn:
            owned = conn.execute(
                "SELECT 1 FROM characters WHERE id = ? AND account_id = ?",
                (character_id, account_id),
            ).fetchone()
            if owned is None:
                return DeleteOutcome.NOT_FOUND
            online = conn.execute(
                "SELECT 1 FROM presence WHERE character_id = ? AND last_seen > ?",
                (character_id, online_after),
            ).fetchone()
            if online is not None:
                return DeleteOutcome.ONLINE
            conn.execute("DELETE FROM characters WHERE id = ?", (character_id,))
        return DeleteOutcome.DELETED


def _character(row: sqlite3.Row) -> Character:
    return Character(
        id=row["id"],
        account_id=row["account_id"],
        name=row["name"],
        gender=row["gender"],
        head=row["head"],
        level=row["level"],
        map=row["map"],
        state=row["state"],
        updated_at=row["updated_at"],
    )
