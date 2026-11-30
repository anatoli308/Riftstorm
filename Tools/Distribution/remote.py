"""Runs the deployment on the game host over SSH.

Authentication is left to ssh: key, agent or its own prompt. If SSH_PASSWORD is set
(environment or .env), it answers ssh's passphrase and password prompts instead.
"""

from __future__ import annotations

import io
import os
import subprocess
import sys
import tarfile
from pathlib import Path

import builds

DEFAULT_SSH_TARGET = "root@oncamchat.com"
SERVER_FILES_DIR = Path(__file__).with_name("server")
INSTALL_SCRIPT = "install.sh"
PASSWORD_VARIABLE = "SSH_PASSWORD"
_ASKPASS_HELPER = Path(__file__).with_name("ssh_askpass.cmd" if os.name == "nt" else "ssh_askpass.sh")

# One ssh call, so a passphrase is asked for once: unpack stdin, run the installer, clean up.
_REMOTE_INSTALL_COMMAND = (
    'dir=$(mktemp -d) && tar -xf - -C "$dir" && bash "$dir/' + INSTALL_SCRIPT + '"; '
    'status=$?; rm -rf "$dir"; exit $status'
)


class RemoteError(Exception):
    """A command on the game host failed or the host was unreachable."""


def ssh_target() -> str:
    return os.getenv("RIFTSTORM_SSH_TARGET", DEFAULT_SSH_TARGET)


def _ssh_command(remote_command: str) -> list[str]:
    command = ["ssh", "-o", "ConnectTimeout=20"]
    if not os.getenv(PASSWORD_VARIABLE) and not sys.stdout.isatty():
        # Without a terminal nobody can answer a passphrase prompt: fail instead of hanging.
        command += ["-o", "BatchMode=yes"]
    return [*command, ssh_target(), remote_command]


def _ssh_environment() -> dict[str, str]:
    environment = dict(os.environ)
    if environment.get(PASSWORD_VARIABLE):
        # ssh never takes secrets as arguments; it asks this helper, which reads the variable.
        environment["SSH_ASKPASS"] = str(_ASKPASS_HELPER)
        environment["SSH_ASKPASS_REQUIRE"] = "force"
    return environment


def _run(remote_command: str, action: str, stdin_data: bytes | None = None) -> None:
    try:
        result = subprocess.run(_ssh_command(remote_command), input=stdin_data, env=_ssh_environment(), check=False)
    except FileNotFoundError as error:
        raise RemoteError("'ssh' is not installed or not on PATH.") from error
    if result.returncode != 0:
        raise RemoteError(
            f"{action} on {ssh_target()} failed (exit code {result.returncode}). "
            f"If ssh could not log in, run this from a terminal, load your key into ssh-agent or set {PASSWORD_VARIABLE}."
        )


def pack_server_files(source_dir: Path = SERVER_FILES_DIR) -> bytes:
    """Bundle the files the game host needs into a tar archive."""
    buffer = io.BytesIO()
    with tarfile.open(fileobj=buffer, mode="w") as archive:
        for path in sorted(source_dir.iterdir()):
            if path.is_file():
                archive.add(path, arcname=path.name)
    return buffer.getvalue()


def deploy(version: str | None = None) -> None:
    """Install a published release on the game host; the latest one when no version is given."""
    remote_command = "riftstorm-deploy"
    if version is not None:
        if not builds.is_valid_version(version):
            raise RemoteError(f"'{version}' is not a MAJOR.MINOR.PATCH version.")
        remote_command += f" --version {version}"
    _run(remote_command, "Deployment")


def install_host() -> None:
    """Send the server-side files to the game host and run the installer there."""
    _run(_REMOTE_INSTALL_COMMAND, "Host installation", stdin_data=pack_server_files())
