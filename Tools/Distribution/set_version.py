"""Point ``latest.json`` at a release that is already published (rollback or roll forward).

Nothing is uploaded; the release must exist in the store.

    python Tools/Distribution/set_version.py --version 0.1.0
    python Tools/Distribution/set_version.py --version 0.1.0 --deploy
"""

from __future__ import annotations

import argparse
import sys

import builds
import cdn
import remote


def main() -> int:
    parser = argparse.ArgumentParser(description="Make an already published version the latest release.")
    parser.add_argument("--version", required=True, help="Published version, e.g. 0.1.0.")
    parser.add_argument("--deploy", action="store_true", help="Install that release on the game host afterwards (ssh).")
    arguments = parser.parse_args()
    cdn.load_env_file()

    try:
        if not builds.is_valid_version(arguments.version):
            raise builds.BuildError(f"'{arguments.version}' is not a MAJOR.MINOR.PATCH version.")
        store = cdn.ReleaseStore.from_environment()
        if store.read_json(cdn.release_name(arguments.version)) is None:
            raise builds.BuildError(f"Version {arguments.version} is not published in {store.public_url}.")
        store.point_latest_to(arguments.version)
        print(f"latest.json now points to {arguments.version}.")
        if arguments.deploy:
            remote.deploy(arguments.version)
    except (builds.BuildError, cdn.StoreError, remote.RemoteError) as error:
        print(f"ERROR: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
