"""Set up or update the game host: service user, folders, deploy script and service.

Safe to run again; it only touches Riftstorm's own files on the host. nginx and the
certificate are maintained by hand.

    python Tools/Distribution/install_host.py
"""

from __future__ import annotations

import sys

import cdn
import remote


def main() -> int:
    cdn.load_env_file()
    try:
        remote.install_host()
    except remote.RemoteError as error:
        print(f"ERROR: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
