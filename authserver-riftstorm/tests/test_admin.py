from __future__ import annotations

from pathlib import Path

import pytest
from fastapi import FastAPI

from riftstorm_auth import admin
from support import PASSWORD, Api


def db_path(app: FastAPI) -> str:
    return str(app.state.services.settings.db_path)


def gm_level(app: FastAPI, username: str) -> int:
    with app.state.services.db.reading() as conn:
        row = conn.execute("SELECT gm_level FROM accounts WHERE username = ?", (username,)).fetchone()
    return int(row[0])


def test_set_gm_changes_the_level(api: Api, app: FastAPI, capsys: pytest.CaptureFixture[str]) -> None:
    api.register("Alice")
    assert gm_level(app, "Alice") == 0

    exit_code = admin.main(["--db", db_path(app), "set-gm", "ALICE", "2"])

    assert exit_code == 0
    assert gm_level(app, "Alice") == 2
    assert "GM level 2" in capsys.readouterr().out


def test_set_gm_reports_unknown_accounts(api: Api, app: FastAPI) -> None:
    assert admin.main(["--db", db_path(app), "set-gm", "Nobody", "1"]) == 1


@pytest.mark.parametrize("level", ["-1", "4", "high"])
def test_set_gm_rejects_levels_outside_0_to_3(api: Api, app: FastAPI, level: str) -> None:
    api.register("Alice")

    with pytest.raises(SystemExit):
        admin.main(["--db", db_path(app), "set-gm", "Alice", level])

    assert gm_level(app, "Alice") == 0


def test_list_accounts_shows_no_secrets(
    api: Api, app: FastAPI, capsys: pytest.CaptureFixture[str]
) -> None:
    token = api.token("Alice")
    api.character_id(token, "Hero")
    api.register("Bob")

    exit_code = admin.main(["--db", db_path(app), "list-accounts"])

    output = capsys.readouterr().out
    assert exit_code == 0
    assert "Alice" in output and "Bob" in output
    assert "scrypt" not in output and PASSWORD not in output and token not in output


def test_missing_database_is_reported_not_created(tmp_path: Path) -> None:
    missing = tmp_path / "missing.sqlite3"

    assert admin.main(["--db", str(missing), "list-accounts"]) == 1
    assert not missing.exists()


def test_database_defaults_to_the_environment(
    api: Api, app: FastAPI, monkeypatch: pytest.MonkeyPatch
) -> None:
    api.register("Alice")
    monkeypatch.setenv("RIFTSTORM_AUTH_DB", db_path(app))

    assert admin.main(["set-gm", "Alice", "1"]) == 0
    assert gm_level(app, "Alice") == 1
