"""Reads finished Unity builds and describes them as content-addressed manifests.

Pure standard library: used by the publish scripts and their tests.
"""

from __future__ import annotations

import hashlib
import json
import re
from dataclasses import dataclass
from pathlib import Path
from typing import Any

BUILD_INFO_FILE = "build_info.json"
PRODUCT = "Riftstorm"
WEB_PACKAGE = "web"
SERVER_PACKAGE = "server"

# A release ships the browser client and the Linux dedicated server.
REQUIRED_PLATFORM = {WEB_PACKAGE: "WebGL", SERVER_PACKAGE: "StandaloneLinux64"}

_VERSION_PATTERN = re.compile(r"^\d+\.\d+\.\d+$")
_HASH_CHUNK_BYTES = 1024 * 1024

# Unity writes these next to a build; they are debugging aids, not part of it.
_NOT_SHIPPED = (
    re.compile(r"_BurstDebugInformation_DoNotShip", re.IGNORECASE),
    re.compile(r"_BackUpThisFolder_ButDontShipItWithYourGame", re.IGNORECASE),
    re.compile(r"\.pdb$", re.IGNORECASE),
)


class BuildError(Exception):
    """A build folder cannot be published as it is."""


@dataclass(frozen=True)
class BuildInfo:
    """Facts Unity recorded about a build in ``build_info.json``."""

    version: str
    package: str
    platform: str
    development: bool
    build_guid: str
    built_at_utc: str


def is_valid_version(version: str) -> bool:
    """Versions are MAJOR.MINOR.PATCH; they become object names and folder names."""
    return bool(_VERSION_PATTERN.match(version))


def read_build_info(build_dir: Path) -> BuildInfo:
    """Load ``build_info.json`` from a build folder.

    Raises BuildError when the folder was not produced by the Riftstorm build menu.
    """
    info_path = build_dir / BUILD_INFO_FILE
    if not info_path.is_file():
        raise BuildError(f"{info_path} is missing. Build through Riftstorm > Builds in Unity first.")

    try:
        raw = json.loads(info_path.read_text(encoding="utf-8"))
        info = BuildInfo(
            version=str(raw["version"]),
            package=str(raw["package"]),
            platform=str(raw["platform"]),
            development=bool(raw["development"]),
            build_guid=str(raw["buildGuid"]),
            built_at_utc=str(raw["builtAtUtc"]),
        )
        product = str(raw["product"])
    except (json.JSONDecodeError, KeyError) as error:
        raise BuildError(f"{info_path} is not a valid build info file: {error}") from error

    if product != PRODUCT:
        raise BuildError(f"{info_path} belongs to product '{product}', expected '{PRODUCT}'.")
    if not is_valid_version(info.version):
        raise BuildError(f"{info_path} has version '{info.version}'; expected MAJOR.MINOR.PATCH.")
    return info


def check_package(info: BuildInfo, package: str) -> None:
    """Ensure a build is the package it is published as, for the platform a release needs."""
    if info.package != package:
        raise BuildError(f"Expected a '{package}' build but found a '{info.package}' build.")
    required_platform = REQUIRED_PLATFORM[package]
    if info.platform != required_platform:
        raise BuildError(f"The {package} package must be built for {required_platform}, not {info.platform}.")


def check_release_pair(web: BuildInfo, server: BuildInfo) -> None:
    """Ensure browser client and server can be released together."""
    check_package(web, WEB_PACKAGE)
    check_package(server, SERVER_PACKAGE)
    if web.version != server.version:
        raise BuildError(
            f"Client is version {web.version} but server is version {server.version}. "
            "The server rejects clients of another version; rebuild both."
        )


def development_packages(infos: list[BuildInfo]) -> list[str]:
    """Names of the packages that were built with the development flag."""
    return [info.package for info in infos if info.development]


def is_shipped(relative_path: str) -> bool:
    """False for Unity's debugging by-products."""
    return not any(pattern.search(relative_path) for pattern in _NOT_SHIPPED)


def sha256_file(path: Path) -> str:
    """Hash a file without loading it into memory at once."""
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        while chunk := stream.read(_HASH_CHUNK_BYTES):
            digest.update(chunk)
    return digest.hexdigest()


def build_manifest(build_dir: Path, info: BuildInfo) -> dict[str, Any]:
    """List every shipped file of a build with its hash and size, sorted by path."""
    files: list[dict[str, Any]] = []
    for path in sorted(build_dir.rglob("*")):
        if not path.is_file():
            continue
        relative_path = path.relative_to(build_dir).as_posix()
        if not is_shipped(relative_path):
            continue
        files.append({"path": relative_path, "sha256": sha256_file(path), "size": path.stat().st_size})

    return {
        "version": info.version,
        "package": info.package,
        "platform": info.platform,
        "build_guid": info.build_guid,
        "built_at_utc": info.built_at_utc,
        "file_count": len(files),
        "total_size": sum(entry["size"] for entry in files),
        "files": files,
    }
