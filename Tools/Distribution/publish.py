"""Publish a Riftstorm release: browser client and Linux server of the same version.

Uploads both builds to the release store (only contents that are not stored yet),
writes their manifests and the release document, and points ``latest.json`` at the
new version. With ``--deploy`` the game host then installs and starts the release.

    python Tools/Distribution/publish.py --dry-run
    python Tools/Distribution/publish.py
    python Tools/Distribution/publish.py --deploy
"""

from __future__ import annotations

import argparse
import sys
from pathlib import Path
from typing import Any

import builds
import cdn
import remote

PROJECT_ROOT = Path(__file__).resolve().parents[2]
DEFAULT_BUILD_DIRS = {
    builds.WEB_PACKAGE: PROJECT_ROOT / "Builds" / "Client" / "Web",
    builds.SERVER_PACKAGE: PROJECT_ROOT / "Builds" / "Server" / "Linux",
}


def parse_arguments() -> argparse.Namespace:
    parser = argparse.ArgumentParser(description="Publish the browser client and the Linux server as one release.")
    parser.add_argument("--web-dir", type=Path, default=DEFAULT_BUILD_DIRS[builds.WEB_PACKAGE], help="Browser client build folder.")
    parser.add_argument("--server-dir", type=Path, default=DEFAULT_BUILD_DIRS[builds.SERVER_PACKAGE], help="Linux server build folder.")
    parser.add_argument("--dry-run", action="store_true", help="Validate the builds and show what would be published.")
    parser.add_argument("--overwrite", action="store_true", help="Replace a version that is already published.")
    parser.add_argument("--allow-development", action="store_true", help="Publish builds made with the Development Build flag.")
    parser.add_argument("--keep-latest", action="store_true", help="Upload the release without making it the latest one.")
    parser.add_argument("--deploy", action="store_true", help="Install the release on the game host afterwards (ssh).")
    return parser.parse_args()


def describe(manifest: dict[str, Any]) -> str:
    return f"{manifest['package']}: {manifest['file_count']} files, {manifest['total_size'] / 1048576:.1f} MB"


def load_release(build_dirs: dict[str, Path], allow_development: bool) -> tuple[str, dict[str, dict[str, Any]]]:
    """Validate both builds and return (version, manifest per package)."""
    infos = {package: builds.read_build_info(build_dir) for package, build_dir in build_dirs.items()}
    builds.check_release_pair(infos[builds.WEB_PACKAGE], infos[builds.SERVER_PACKAGE])

    development = builds.development_packages(list(infos.values()))
    if development and not allow_development:
        raise builds.BuildError(
            f"Development builds are not published: {', '.join(development)}. "
            "Use Riftstorm > Builds > Build Release in Unity, or pass --allow-development."
        )

    manifests = {package: builds.build_manifest(build_dirs[package], info) for package, info in infos.items()}
    return infos[builds.WEB_PACKAGE].version, manifests


def upload_release(store: cdn.ReleaseStore, version: str, build_dirs: dict[str, Path], manifests: dict[str, dict[str, Any]]) -> None:
    """Store contents, manifests and the release document. Contents go first so a manifest never names a missing object."""
    existing = store.existing_objects()
    for package, manifest in manifests.items():
        print(f"Uploading {package} ...")
        uploaded_files, uploaded_bytes = store.upload_missing_objects(build_dirs[package], manifest, existing)
        print(f"  {uploaded_files} new files ({uploaded_bytes / 1048576:.1f} MB), {manifest['file_count'] - uploaded_files} already stored")

    packages: dict[str, Any] = {}
    for package, manifest in manifests.items():
        name = cdn.manifest_name(package, version)
        store.write_json(name, manifest)
        packages[package] = {
            "manifest": name,
            "build_guid": manifest["build_guid"],
            "file_count": manifest["file_count"],
            "total_size": manifest["total_size"],
        }
    store.write_json(cdn.release_name(version), {"version": version, "published_at": cdn.utc_now(), "packages": packages})


def main() -> int:
    arguments = parse_arguments()
    cdn.load_env_file()
    build_dirs = {builds.WEB_PACKAGE: arguments.web_dir, builds.SERVER_PACKAGE: arguments.server_dir}

    try:
        version, manifests = load_release(build_dirs, arguments.allow_development)
        print(f"Release {version}")
        for manifest in manifests.values():
            print(f"  {describe(manifest)}")
        if arguments.dry_run:
            print("Dry run: nothing was uploaded.")
            return 0

        store = cdn.ReleaseStore.from_environment()
        store.ensure_bucket()
        if store.read_json(cdn.release_name(version)) is not None and not arguments.overwrite:
            raise builds.BuildError(
                f"Version {version} is already published. Raise the version in Unity "
                "(Project Settings > Player > Version) and rebuild, or pass --overwrite."
            )

        upload_release(store, version, build_dirs, manifests)
        if arguments.keep_latest:
            print(f"Published {version} to {store.public_url}; latest.json is unchanged.")
        else:
            store.point_latest_to(version)
            print(f"Published {version} to {store.public_url} and made it the latest release.")

        if arguments.deploy:
            remote.deploy(version)
    except (builds.BuildError, cdn.StoreError, remote.RemoteError) as error:
        print(f"ERROR: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
