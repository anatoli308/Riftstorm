"""Tests for the deploy script that runs on the game host."""

from __future__ import annotations

import hashlib
import json
import os
import sys
import tempfile
import unittest
from pathlib import Path
from typing import Any
from unittest import mock

sys.path.insert(0, str(Path(__file__).with_name("server")))

import riftstorm_deploy as deploy  # noqa: E402 - needs the path entry above


def sha256(content: bytes) -> str:
    return hashlib.sha256(content).hexdigest()


class FakeCdn:
    """Serves manifests and objects from memory and records what was downloaded."""

    def __init__(self) -> None:
        self.objects: dict[str, bytes] = {}
        self.documents: dict[str, dict[str, Any]] = {}
        self.downloaded: list[str] = []

    def publish(self, version: str, published_at: str, packages: dict[str, dict[str, bytes]]) -> dict[str, Any]:
        release: dict[str, Any] = {"version": version, "published_at": published_at, "packages": {}}
        for package, files in packages.items():
            entries = []
            for path, content in files.items():
                self.objects[sha256(content)] = content
                entries.append({"path": path, "sha256": sha256(content), "size": len(content)})
            manifest_name = f"manifests/{package}/{version}.json"
            self.documents[manifest_name] = {"version": version, "package": package, "file_count": len(entries), "files": entries}
            release["packages"][package] = {"manifest": manifest_name}
        return release

    def fetch_json(self, url: str) -> dict[str, Any]:
        return self.documents[url.split("cdn/", 1)[1]]

    def download(self, digest: str, destination: Path) -> None:
        self.downloaded.append(digest)
        destination.write_bytes(self.objects[digest])


class SafePathTests(unittest.TestCase):
    def test_nested_relative_path_is_kept(self) -> None:
        self.assertEqual(Path("Build", "game.wasm"), deploy.safe_relative_path("Build/game.wasm"))

    def test_paths_that_leave_the_release_folder_are_rejected(self) -> None:
        for path in ("../etc/passwd", "a/../../b", "/etc/passwd", "C:/Windows/x", "a\\b", ""):
            with self.subTest(path=path), self.assertRaises(deploy.DeployError):
                deploy.safe_relative_path(path)


class InstallReleaseTests(unittest.TestCase):
    def setUp(self) -> None:
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.root = Path(directory.name)
        self.cdn = FakeCdn()
        patcher = mock.patch.object(deploy, "fetch_json", self.cdn.fetch_json)
        patcher.start()
        self.addCleanup(patcher.stop)

    def install(self, release: dict[str, Any]) -> Path:
        return deploy.install_release("https://cdn", release, self.root, self.cdn.download)

    def test_installs_both_packages_and_marks_the_folder_complete(self) -> None:
        release = self.cdn.publish("0.1.0", "2026-11-30T18:00:00Z", {
            "web": {"index.html": b"<html>", "Build/game.wasm": b"wasm"},
            "server": {"Riftstorm.x86_64": b"elf"},
        })

        release_dir = self.install(release)

        self.assertEqual("0.1.0-20261130T180000Z", release_dir.name)
        self.assertEqual(b"wasm", (release_dir / "web" / "Build" / "game.wasm").read_bytes())
        self.assertEqual(b"elf", (release_dir / "server" / "Riftstorm.x86_64").read_bytes())
        self.assertEqual("0.1.0", json.loads((release_dir / deploy.RELEASE_FILE).read_text(encoding="utf-8"))["version"])
        self.assertFalse(list(release_dir.parent.glob("*.partial")))

    def test_unchanged_files_of_an_older_release_are_not_downloaded_again(self) -> None:
        self.install(self.cdn.publish("0.1.0", "2026-11-30T18:00:00Z", {
            "web": {"index.html": b"old page", "StreamingAssets/art.png": b"art"},
            "server": {"Riftstorm.x86_64": b"elf"},
        }))
        self.cdn.downloaded.clear()

        release_dir = self.install(self.cdn.publish("0.1.1", "2026-12-01T09:00:00Z", {
            "web": {"index.html": b"new page", "StreamingAssets/art.png": b"art"},
            "server": {"Riftstorm.x86_64": b"elf"},
        }))

        self.assertEqual([sha256(b"new page")], self.cdn.downloaded)
        self.assertEqual(b"art", (release_dir / "web" / "StreamingAssets" / "art.png").read_bytes())

    def test_installed_release_is_not_installed_twice(self) -> None:
        release = self.cdn.publish("0.1.0", "2026-11-30T18:00:00Z", {"web": {"index.html": b"page"}, "server": {"Riftstorm.x86_64": b"elf"}})
        self.install(release)
        self.cdn.downloaded.clear()

        self.install(release)

        self.assertEqual([], self.cdn.downloaded)

    def test_release_without_a_server_package_is_rejected(self) -> None:
        release = self.cdn.publish("0.1.0", "2026-11-30T18:00:00Z", {"web": {"index.html": b"page"}})

        with self.assertRaisesRegex(deploy.DeployError, "no 'server' package"):
            self.install(release)

    @unittest.skipUnless(os.name == "posix", "file modes and symbolic links need a POSIX host")
    def test_server_executable_is_runnable_and_current_follows_the_switch(self) -> None:
        release_dir = self.install(self.cdn.publish("0.1.0", "2026-11-30T18:00:00Z", {
            "web": {"index.html": b"page"},
            "server": {"Riftstorm.x86_64": b"elf", "Riftstorm_Data/level0": b"data"},
        }))

        deploy.switch_current(self.root, release_dir)

        self.assertTrue(os.access(release_dir / "server" / "Riftstorm.x86_64", os.X_OK))
        self.assertFalse(os.access(release_dir / "server" / "Riftstorm_Data" / "level0", os.X_OK))
        self.assertEqual(release_dir.resolve(), deploy.read_current(self.root))
        self.assertEqual(b"page", (self.root / "current" / "web" / "index.html").read_bytes())


class DownloadTests(unittest.TestCase):
    def setUp(self) -> None:
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.folder = Path(directory.name)
        (self.folder / "objects").mkdir()

    def test_object_with_matching_hash_is_stored(self) -> None:
        digest = sha256(b"content")
        (self.folder / "objects" / digest).write_bytes(b"content")

        deploy.download_object(self.folder.as_uri(), digest, self.folder / "target.bin")

        self.assertEqual(b"content", (self.folder / "target.bin").read_bytes())

    def test_object_with_wrong_content_is_discarded(self) -> None:
        digest = sha256(b"expected")
        (self.folder / "objects" / digest).write_bytes(b"tampered")

        with mock.patch.object(deploy.time, "sleep"), self.assertRaisesRegex(deploy.DeployError, "does not match its hash"):
            deploy.download_object(self.folder.as_uri(), digest, self.folder / "target.bin")

        self.assertFalse((self.folder / "target.bin").exists())
        self.assertFalse((self.folder / "target.bin.part").exists())


class PruneTests(unittest.TestCase):
    def test_only_the_newest_folders_remain(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            for age, name in enumerate(("0.1.2-c", "0.1.1-b", "0.1.0-a")):
                folder = root / deploy.RELEASES_DIR / name
                folder.mkdir(parents=True)
                os.utime(folder, (1_800_000_000 - age * 60, 1_800_000_000 - age * 60))

            removed = deploy.prune_releases(root, keep=2)

            self.assertEqual(["0.1.0-a"], removed)
            self.assertEqual({"0.1.2-c", "0.1.1-b"}, {path.name for path in (root / deploy.RELEASES_DIR).iterdir()})


if __name__ == "__main__":
    unittest.main()
