#!/usr/bin/env python3
"""Install a published Riftstorm release on this host and switch to it.

Reads the release from the CDN, downloads only files this host does not have yet,
verifies every file against its SHA-256, switches the ``current`` link and restarts
the game server. If the server does not come up, the previous release is restored.

    riftstorm-deploy                  install the latest release
    riftstorm-deploy --version 0.1.0  install a specific release (also for rollback)

Standard library only; runs with the Python 3 of the host.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import os
import re
import shutil
import socket
import subprocess
import sys
import time
import urllib.error
import urllib.request
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path, PurePosixPath
from typing import Any, Callable, Dict, List, Optional

DEFAULT_CDN_URL = "https://cdn.tolikwebsolutions.de/riftstorm"
DEFAULT_ROOT = "/opt/riftstorm"
SERVICE_NAME = "riftstorm-server"
GAME_PORT = 7777
PACKAGES = ("web", "server")

CURRENT_LINK = "current"
RELEASES_DIR = "releases"
RELEASE_FILE = "release.json"
SERVER_EXECUTABLE_SUFFIX = ".x86_64"

_DOWNLOAD_ATTEMPTS = 4
_DOWNLOAD_WORKERS = 8
_REQUEST_TIMEOUT_SECONDS = 60
_HASH_CHUNK_BYTES = 1024 * 1024
_STARTUP_TIMEOUT_SECONDS = 90

Download = Callable[[str, Path], None]


class DeployError(Exception):
    """The release could not be installed; the previous release stays active."""


def fetch_json(url: str) -> Dict[str, Any]:
    try:
        with urllib.request.urlopen(url, timeout=_REQUEST_TIMEOUT_SECONDS) as response:
            return json.loads(response.read())
    except (urllib.error.URLError, json.JSONDecodeError) as error:
        raise DeployError(f"Could not read {url}: {error}") from error


def safe_relative_path(path: str) -> Path:
    """Turn a manifest path into a relative path that cannot leave the release folder."""
    pure = PurePosixPath(path)
    if not path or "\\" in path or ":" in path or pure.is_absolute() or ".." in pure.parts:
        raise DeployError(f"Manifest contains an unsafe path: {path!r}")
    return Path(*pure.parts)


def sha256_file(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        while True:
            chunk = stream.read(_HASH_CHUNK_BYTES)
            if not chunk:
                break
            digest.update(chunk)
    return digest.hexdigest()


def download_object(cdn_url: str, sha256: str, destination: Path) -> None:
    """Download one object and keep it only if its content matches the hash."""
    url = f"{cdn_url}/objects/{sha256}"
    partial = destination.with_name(destination.name + ".part")
    for attempt in range(1, _DOWNLOAD_ATTEMPTS + 1):
        try:
            digest = hashlib.sha256()
            with urllib.request.urlopen(url, timeout=_REQUEST_TIMEOUT_SECONDS) as response, partial.open("wb") as target:
                while True:
                    chunk = response.read(_HASH_CHUNK_BYTES)
                    if not chunk:
                        break
                    digest.update(chunk)
                    target.write(chunk)
            if digest.hexdigest() != sha256:
                raise DeployError(f"{url} does not match its hash.")
            os.replace(partial, destination)
            return
        except (urllib.error.URLError, OSError, DeployError) as error:
            partial.unlink(missing_ok=True)
            if attempt == _DOWNLOAD_ATTEMPTS:
                raise DeployError(f"Download of {url} failed after {attempt} attempts: {error}") from error
            time.sleep(attempt)


def index_installed_files(releases_dir: Path) -> Dict[str, Path]:
    """Map content hash to a file of an installed release, so unchanged files are not downloaded again."""
    index: Dict[str, Path] = {}
    if not releases_dir.is_dir():
        return index
    for release_dir in releases_dir.iterdir():
        for package in PACKAGES:
            manifest_path = release_dir / f"manifest-{package}.json"
            if not manifest_path.is_file():
                continue
            manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
            for entry in manifest["files"]:
                candidate = release_dir / package / safe_relative_path(entry["path"])
                if candidate.is_file():
                    index.setdefault(entry["sha256"], candidate)
    return index


def reuse_file(source: Path, destination: Path) -> None:
    """Share an unchanged file with an older release; released files are never modified in place."""
    try:
        os.link(source, destination)
    except OSError:
        shutil.copy2(source, destination)


def install_package(manifest: Dict[str, Any], package_dir: Path, installed: Dict[str, Path], download: Download) -> int:
    """Materialise one package below ``package_dir``. Returns the number of downloaded files."""
    to_download: List[Dict[str, Any]] = []
    for entry in manifest["files"]:
        destination = package_dir / safe_relative_path(entry["path"])
        destination.parent.mkdir(parents=True, exist_ok=True)
        source = installed.get(entry["sha256"])
        if source is not None:
            reuse_file(source, destination)
        else:
            to_download.append(entry)

    def fetch(entry: Dict[str, Any]) -> None:
        download(entry["sha256"], package_dir / safe_relative_path(entry["path"]))

    with ThreadPoolExecutor(max_workers=_DOWNLOAD_WORKERS) as pool:
        # list() re-raises the first failed download.
        list(pool.map(fetch, to_download))

    for entry in manifest["files"]:
        path = package_dir / safe_relative_path(entry["path"])
        path.chmod(0o755 if path.name.endswith(SERVER_EXECUTABLE_SUFFIX) else 0o644)
    return len(to_download)


def release_folder_name(release: Dict[str, Any]) -> str:
    """One folder per publication, so republishing a version never rewrites files in use."""
    stamp = "".join(character for character in release["published_at"] if character.isalnum())
    return f"{release['version']}-{stamp}"


def install_release(cdn_url: str, release: Dict[str, Any], root: Path, download: Download) -> Path:
    """Download and assemble a release folder. Returns it; an existing complete folder is reused."""
    releases_dir = root / RELEASES_DIR
    release_dir = releases_dir / release_folder_name(release)
    if (release_dir / RELEASE_FILE).is_file():
        print(f"{release_dir.name} is already installed.")
        return release_dir

    staging_dir = releases_dir / (release_dir.name + ".partial")
    shutil.rmtree(staging_dir, ignore_errors=True)
    staging_dir.mkdir(parents=True)
    installed = index_installed_files(releases_dir)

    for package in PACKAGES:
        if package not in release["packages"]:
            raise DeployError(f"Release {release['version']} has no '{package}' package.")
        manifest = fetch_json(f"{cdn_url}/{release['packages'][package]['manifest']}")
        downloaded = install_package(manifest, staging_dir / package, installed, download)
        (staging_dir / f"manifest-{package}.json").write_text(json.dumps(manifest), encoding="utf-8")
        print(f"{package}: {manifest['file_count']} files, {downloaded} downloaded, {manifest['file_count'] - downloaded} reused")

    # Written last: its presence marks the folder as complete.
    (staging_dir / RELEASE_FILE).write_text(json.dumps(release, indent=2), encoding="utf-8")
    os.replace(staging_dir, release_dir)
    return release_dir


def read_current(root: Path) -> Optional[Path]:
    link = root / CURRENT_LINK
    return link.resolve() if link.is_symlink() else None


def switch_current(root: Path, release_dir: Path) -> None:
    """Atomically repoint ``current``; web server and game server follow the link."""
    temporary_link = root / (CURRENT_LINK + ".new")
    if temporary_link.is_symlink():
        temporary_link.unlink()
    os.symlink(os.path.join(RELEASES_DIR, release_dir.name), temporary_link)
    os.replace(temporary_link, root / CURRENT_LINK)


def restart_game_server() -> None:
    """Restart the service and wait until it accepts connections."""
    subprocess.run(["systemctl", "restart", SERVICE_NAME], check=True)
    deadline = time.monotonic() + _STARTUP_TIMEOUT_SECONDS
    while time.monotonic() < deadline:
        active = subprocess.run(["systemctl", "is-active", "--quiet", SERVICE_NAME], check=False).returncode == 0
        if active and port_is_open(GAME_PORT):
            return
        time.sleep(1)
    raise DeployError(f"{SERVICE_NAME} did not start listening on port {GAME_PORT} within {_STARTUP_TIMEOUT_SECONDS} s. See: journalctl -u {SERVICE_NAME}")


def port_is_open(port: int) -> bool:
    with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as probe:
        probe.settimeout(1)
        return probe.connect_ex(("127.0.0.1", port)) == 0


def prune_releases(root: Path, keep: int) -> List[str]:
    """Delete all but the newest ``keep`` release folders; the active one always stays."""
    releases_dir = root / RELEASES_DIR
    current = read_current(root)
    folders = sorted((path for path in releases_dir.iterdir() if path.is_dir()), key=lambda path: path.stat().st_mtime, reverse=True)
    removed: List[str] = []
    for folder in folders[keep:]:
        if current is not None and folder.resolve() == current:
            continue
        shutil.rmtree(folder)
        removed.append(folder.name)
    return removed


def resolve_release(cdn_url: str, version: Optional[str]) -> Dict[str, Any]:
    if version is None:
        version = str(fetch_json(f"{cdn_url}/latest.json")["version"])
    if not re.match(r"^\d+\.\d+\.\d+$", version):
        raise DeployError(f"{version!r} is not a MAJOR.MINOR.PATCH version.")
    release = fetch_json(f"{cdn_url}/releases/{version}.json")
    if release.get("version") != version:
        raise DeployError(f"releases/{version}.json describes version {release.get('version')!r}.")
    return release


def main() -> int:
    parser = argparse.ArgumentParser(description="Install a published Riftstorm release on this host.")
    parser.add_argument("--version", help="Version to install; default: the latest release.")
    parser.add_argument("--cdn-url", default=os.getenv("RIFTSTORM_CDN_URL", DEFAULT_CDN_URL), help="Base URL of the release bucket.")
    parser.add_argument("--root", type=Path, default=Path(os.getenv("RIFTSTORM_ROOT", DEFAULT_ROOT)), help="Installation folder.")
    parser.add_argument("--keep", type=int, default=3, help="Release folders to keep.")
    parser.add_argument("--no-restart", action="store_true", help="Install and switch without restarting the game server.")
    arguments = parser.parse_args()
    cdn_url = arguments.cdn_url.rstrip("/")

    try:
        release = resolve_release(cdn_url, arguments.version)
        release_dir = install_release(
            cdn_url, release, arguments.root,
            lambda sha256, destination: download_object(cdn_url, sha256, destination))

        previous = read_current(arguments.root)
        switch_current(arguments.root, release_dir)
        if not arguments.no_restart:
            try:
                restart_game_server()
            except (DeployError, subprocess.CalledProcessError) as error:
                if previous is not None and previous.is_dir():
                    switch_current(arguments.root, previous)
                    subprocess.run(["systemctl", "restart", SERVICE_NAME], check=False)
                    raise DeployError(f"{error} Restored {previous.name}.") from error
                raise DeployError(str(error)) from error

        for name in prune_releases(arguments.root, arguments.keep):
            print(f"Removed old release {name}.")
        print(f"Riftstorm {release['version']} is active ({release_dir.name}).")
    except DeployError as error:
        print(f"ERROR: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
