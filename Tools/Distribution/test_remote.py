"""Tests for how commands are sent to the game host. No connection is made."""

from __future__ import annotations

import io
import tarfile
import tempfile
import unittest
from pathlib import Path
from unittest import mock

import remote


class PackServerFilesTests(unittest.TestCase):
    def test_archive_holds_the_files_of_the_folder_at_top_level(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            folder = Path(directory)
            (folder / "install.sh").write_bytes(b"#!/bin/bash\n")
            (folder / "unit.service").write_bytes(b"[Unit]\n")
            (folder / "__pycache__").mkdir()
            (folder / "__pycache__" / "x.pyc").write_bytes(b"cache")

            archive = tarfile.open(fileobj=io.BytesIO(remote.pack_server_files(folder)))

            self.assertEqual(["install.sh", "unit.service"], archive.getnames())
            self.assertEqual(b"#!/bin/bash\n", archive.extractfile("install.sh").read())

    def test_real_server_folder_contains_the_installer(self) -> None:
        archive = tarfile.open(fileobj=io.BytesIO(remote.pack_server_files()))

        self.assertIn(remote.INSTALL_SCRIPT, archive.getnames())


class SshInvocationTests(unittest.TestCase):
    def test_without_password_and_terminal_ssh_must_not_prompt(self) -> None:
        with mock.patch.dict(remote.os.environ, {}, clear=True), mock.patch.object(remote.sys.stdout, "isatty", return_value=False):
            command = remote._ssh_command("true")
            environment = remote._ssh_environment()

        self.assertIn("BatchMode=yes", command)
        self.assertNotIn("SSH_ASKPASS", environment)

    def test_password_is_handed_to_ssh_through_the_askpass_helper_only(self) -> None:
        with mock.patch.dict(remote.os.environ, {remote.PASSWORD_VARIABLE: "s3cret"}, clear=True):
            command = remote._ssh_command("true")
            environment = remote._ssh_environment()

        self.assertNotIn("BatchMode=yes", command)
        self.assertNotIn("s3cret", " ".join(command))
        self.assertEqual("force", environment["SSH_ASKPASS_REQUIRE"])
        self.assertTrue(Path(environment["SSH_ASKPASS"]).is_file())

    def test_deploy_rejects_a_malformed_version_before_connecting(self) -> None:
        with mock.patch.object(remote.subprocess, "run") as run, self.assertRaises(remote.RemoteError):
            remote.deploy("0.1.0; rm -rf /")

        run.assert_not_called()

    def test_deploy_passes_the_version_to_the_host_script(self) -> None:
        with mock.patch.object(remote.subprocess, "run", return_value=mock.Mock(returncode=0)) as run:
            remote.deploy("0.1.0")

        self.assertEqual("riftstorm-deploy --version 0.1.0", run.call_args.args[0][-1])


if __name__ == "__main__":
    unittest.main()
