"""Operator commands for the account database (no HTTP route exists for these).

    python -m riftstorm_auth.admin list-accounts
    python -m riftstorm_auth.admin set-gm <username> <level 0..3>

The database is RIFTSTORM_AUTH_DB (or --db <path>); it may be used while the service runs.
"""

from __future__ import annotations

import argparse
import os
from collections.abc import Sequence
from datetime import datetime, timezone

from .accounts import GM_LEVEL_MAX, AccountStore
from .config import DEFAULT_DB_PATH
from .database import Database


def main(argv: Sequence[str] | None = None) -> int:
    args = _parser().parse_args(argv)
    if not os.path.isfile(args.db):
        print(f"Database '{args.db}' does not exist.")
        return 1
    db = Database(args.db)
    try:
        accounts = AccountStore(db)
        if args.command == "set-gm":
            return _set_gm(accounts, args.username, args.level)
        return _list_accounts(accounts)
    finally:
        db.close()


def _parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        prog="python -m riftstorm_auth.admin", description="Riftstorm account administration."
    )
    parser.add_argument(
        "--db",
        default=os.environ.get("RIFTSTORM_AUTH_DB", "").strip() or DEFAULT_DB_PATH,
        help="SQLite file (default: RIFTSTORM_AUTH_DB or %(default)s)",
    )
    commands = parser.add_subparsers(dest="command", required=True)
    set_gm = commands.add_parser("set-gm", help="set the game master level of an account")
    set_gm.add_argument("username")
    set_gm.add_argument("level", type=int, choices=range(GM_LEVEL_MAX + 1))
    commands.add_parser("list-accounts", help="list all accounts")
    return parser


def _set_gm(accounts: AccountStore, username: str, level: int) -> int:
    if not accounts.set_gm_level(username, level):
        print(f"Account '{username}' does not exist.")
        return 1
    print(f"Account '{username}' now has GM level {level}.")
    return 0


def _list_accounts(accounts: AccountStore) -> int:
    print(f"{'id':>6}  {'username':<16}  gm  chars  created (UTC)")
    for account, characters in accounts.list_all():
        created = datetime.fromtimestamp(account.created_at, tz=timezone.utc)
        print(
            f"{account.id:>6}  {account.username:<16}  {account.gm_level:>2}  {characters:>5}"
            f"  {created:%Y-%m-%d %H:%M}"
        )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
