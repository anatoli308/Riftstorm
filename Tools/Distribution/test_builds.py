"""Tests for reading Unity builds and turning them into manifests."""

from __future__ import annotations

import hashlib
import json
import tempfile
import unittest
from pathlib import Path
from typing import Any

import builds


def write_build_info(build_dir: Path, **overrides: Any) -> None:
    """Write a build_info.json like the Unity build step does."""
    info = {
        "product": "Riftstorm",
        "version": "0.1.0",
        "package": "web",
        "platform": "WebGL",
        "development": False,
        "buildGuid": "guid",
        "builtAtUtc": "2026-11-30T18:00:00Z",
        "unityVersion": "6000.3.8f1",
    }
    info.update(overrides)
    build_dir.mkdir(parents=True, exist_ok=True)
    (build_dir / builds.BUILD_INFO_FILE).write_text(json.dumps(info), encoding="utf-8")


class ReadBuildInfoTests(unittest.TestCase):
    def setUp(self) -> None:
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.build_dir = Path(directory.name)

    def test_reads_the_fields_unity_wrote(self) -> None:
        write_build_info(self.build_dir, version="1.2.3", development=True)

        info = builds.read_build_info(self.build_dir)

        self.assertEqual(("1.2.3", "web", "WebGL", True), (info.version, info.package, info.platform, info.development))

    def test_folder_without_build_info_is_rejected(self) -> None:
        with self.assertRaisesRegex(builds.BuildError, "is missing"):
            builds.read_build_info(self.build_dir)

    def test_other_product_is_rejected(self) -> None:
        write_build_info(self.build_dir, product="RemakeSoF")

        with self.assertRaisesRegex(builds.BuildError, "RemakeSoF"):
            builds.read_build_info(self.build_dir)

    def test_version_that_is_not_three_numbers_is_rejected(self) -> None:
        for version in ("0.1", "0.1.0-beta", "../0.1.0", ""):
            with self.subTest(version=version):
                write_build_info(self.build_dir, version=version)
                with self.assertRaisesRegex(builds.BuildError, "MAJOR.MINOR.PATCH"):
                    builds.read_build_info(self.build_dir)

    def test_incomplete_build_info_is_rejected(self) -> None:
        (self.build_dir / builds.BUILD_INFO_FILE).write_text('{"product": "Riftstorm"}', encoding="utf-8")

        with self.assertRaisesRegex(builds.BuildError, "not a valid build info"):
            builds.read_build_info(self.build_dir)


class ReleasePairTests(unittest.TestCase):
    @staticmethod
    def info(package: str, platform: str, version: str = "0.1.0", development: bool = False) -> builds.BuildInfo:
        return builds.BuildInfo(version, package, platform, development, "guid", "2026-11-30T18:00:00Z")

    def test_matching_web_client_and_linux_server_pass(self) -> None:
        builds.check_release_pair(self.info("web", "WebGL"), self.info("server", "StandaloneLinux64"))

    def test_different_versions_are_rejected(self) -> None:
        with self.assertRaisesRegex(builds.BuildError, "0.1.0.*0.2.0"):
            builds.check_release_pair(self.info("web", "WebGL"), self.info("server", "StandaloneLinux64", version="0.2.0"))

    def test_windows_server_is_rejected(self) -> None:
        with self.assertRaisesRegex(builds.BuildError, "StandaloneLinux64"):
            builds.check_release_pair(self.info("web", "WebGL"), self.info("server", "StandaloneWindows64"))

    def test_swapped_folders_are_rejected(self) -> None:
        with self.assertRaisesRegex(builds.BuildError, "Expected a 'web' build"):
            builds.check_release_pair(self.info("server", "StandaloneLinux64"), self.info("web", "WebGL"))

    def test_development_packages_are_named(self) -> None:
        infos = [self.info("web", "WebGL", development=True), self.info("server", "StandaloneLinux64")]

        self.assertEqual(["web"], builds.development_packages(infos))


class BuildManifestTests(unittest.TestCase):
    def test_lists_shipped_files_with_hash_and_size(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            build_dir = Path(directory)
            write_build_info(build_dir)
            (build_dir / "Build").mkdir()
            (build_dir / "Build" / "game.wasm").write_bytes(b"wasm")
            (build_dir / "Riftstorm_BurstDebugInformation_DoNotShip").mkdir()
            (build_dir / "Riftstorm_BurstDebugInformation_DoNotShip" / "lib.txt").write_bytes(b"debug")
            (build_dir / "UnityPlayer.pdb").write_bytes(b"symbols")

            manifest = builds.build_manifest(build_dir, builds.read_build_info(build_dir))

        paths = [entry["path"] for entry in manifest["files"]]
        self.assertEqual(["Build/game.wasm", "build_info.json"], paths)
        wasm = manifest["files"][0]
        self.assertEqual(hashlib.sha256(b"wasm").hexdigest(), wasm["sha256"])
        self.assertEqual(4, wasm["size"])
        self.assertEqual(2, manifest["file_count"])
        self.assertEqual(sum(entry["size"] for entry in manifest["files"]), manifest["total_size"])
        self.assertEqual(("0.1.0", "web"), (manifest["version"], manifest["package"]))


if __name__ == "__main__":
    unittest.main()
