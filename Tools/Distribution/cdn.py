"""Release storage in the MinIO bucket behind the CDN.

Bucket layout (the deploy script on the server reads the same names):

    objects/<sha256>                     file contents, shared by all versions
    manifests/<package>/<version>.json   file list of one package
    releases/<version>.json              the packages that form a release
    latest.json                          pointer to the release clients should run
"""

from __future__ import annotations

import io
import json
import os
import time
from datetime import datetime, timezone
from pathlib import Path
from typing import Any
from urllib.parse import urlparse

DEFAULT_ENDPOINT = "https://cdn.tolikwebsolutions.de"
DEFAULT_BUCKET = "riftstorm"
LATEST_NAME = "latest.json"
ENV_FILE = Path(__file__).with_name(".env")

_UPLOAD_ATTEMPTS = 6
_RETRY_BACKOFF_SECONDS = 5.0


class StoreError(Exception):
    """The release store is unreachable or misconfigured."""


def object_name(sha256: str) -> str:
    return f"objects/{sha256}"


def manifest_name(package: str, version: str) -> str:
    return f"manifests/{package}/{version}.json"


def release_name(version: str) -> str:
    return f"releases/{version}.json"


def utc_now() -> str:
    return datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")


def load_env_file(path: Path = ENV_FILE) -> None:
    """Read KEY=VALUE lines into the environment; real environment variables win."""
    if not path.is_file():
        return
    for line in path.read_text(encoding="utf-8").splitlines():
        key, separator, value = line.strip().partition("=")
        if separator and key and not key.startswith("#"):
            os.environ.setdefault(key.strip(), value.strip())


class ReleaseStore:
    """The release bucket. Connect with ``ReleaseStore.from_environment()``."""

    def __init__(self, client: Any, bucket: str, endpoint: str) -> None:
        self._client = client
        self.bucket = bucket
        self.endpoint = endpoint

    @classmethod
    def from_environment(cls) -> ReleaseStore:
        """Connect using RIFTSTORM_MINIO_ENDPOINT/_BUCKET and MINIO_ACCESS_KEY/_SECRET_KEY."""
        try:
            from minio import Minio
        except ImportError as error:
            raise StoreError("The 'minio' package is missing. Run: pip install -r Tools/Distribution/requirements.txt") from error

        access_key = os.getenv("MINIO_ACCESS_KEY")
        secret_key = os.getenv("MINIO_SECRET_KEY")
        if not access_key or not secret_key:
            raise StoreError(f"MINIO_ACCESS_KEY and MINIO_SECRET_KEY are not set. Put them into {ENV_FILE} or the environment.")

        endpoint = os.getenv("RIFTSTORM_MINIO_ENDPOINT", DEFAULT_ENDPOINT)
        bucket = os.getenv("RIFTSTORM_MINIO_BUCKET", DEFAULT_BUCKET)
        parsed = urlparse(endpoint)
        client = Minio(parsed.netloc or parsed.path, access_key=access_key, secret_key=secret_key, secure=parsed.scheme != "http")
        return cls(client, bucket, endpoint)

    @property
    def public_url(self) -> str:
        return f"{self.endpoint.rstrip('/')}/{self.bucket}"

    def ensure_bucket(self) -> None:
        """Create the bucket with anonymous read access if it does not exist yet."""
        if self._client.bucket_exists(self.bucket):
            return
        self._client.make_bucket(self.bucket)
        read_only_policy = {
            "Version": "2012-10-17",
            "Statement": [{
                "Effect": "Allow",
                "Principal": {"AWS": ["*"]},
                "Action": ["s3:GetObject"],
                "Resource": [f"arn:aws:s3:::{self.bucket}/*"],
            }],
        }
        self._client.set_bucket_policy(self.bucket, json.dumps(read_only_policy))

    def existing_objects(self) -> set[str]:
        """Hashes of all file contents already stored."""
        prefix = object_name("")
        return {entry.object_name[len(prefix):] for entry in self._client.list_objects(self.bucket, prefix=prefix, recursive=True)}

    def upload_missing_objects(self, build_dir: Path, manifest: dict[str, Any], existing: set[str]) -> tuple[int, int]:
        """Upload the files of a build whose contents are not stored yet.

        Adds the uploaded hashes to ``existing`` and returns (uploaded files, uploaded bytes).
        """
        pending = {entry["sha256"]: entry for entry in manifest["files"] if entry["sha256"] not in existing}
        total_bytes = sum(entry["size"] for entry in pending.values())
        sent_bytes = 0
        for count, (sha256, entry) in enumerate(pending.items(), start=1):
            self._upload_file(object_name(sha256), build_dir / entry["path"])
            existing.add(sha256)
            sent_bytes += entry["size"]
            print(f"\r  {count}/{len(pending)} files, {sent_bytes / 1048576:.0f}/{total_bytes / 1048576:.0f} MB", end="", flush=True)
        if pending:
            print()
        return len(pending), total_bytes

    def _upload_file(self, name: str, path: Path) -> None:
        # The CDN proxy answers with occasional 502s under load; retry instead of failing the release.
        for attempt in range(1, _UPLOAD_ATTEMPTS + 1):
            try:
                self._client.fput_object(self.bucket, name, str(path), content_type="application/octet-stream")
                return
            except Exception as error:  # noqa: BLE001 - minio raises several unrelated error types
                if attempt == _UPLOAD_ATTEMPTS:
                    raise StoreError(f"Upload of {path} failed after {attempt} attempts: {error}") from error
                time.sleep(_RETRY_BACKOFF_SECONDS * attempt)

    def read_json(self, name: str) -> dict[str, Any] | None:
        """Return a JSON document from the bucket, or None if it does not exist."""
        from minio.error import S3Error

        try:
            response = self._client.get_object(self.bucket, name)
        except S3Error as error:
            if error.code == "NoSuchKey":
                return None
            raise
        try:
            return json.loads(response.read())
        finally:
            response.close()
            response.release_conn()

    def write_json(self, name: str, document: dict[str, Any]) -> None:
        payload = json.dumps(document, indent=2).encode("utf-8")
        self._client.put_object(self.bucket, name, io.BytesIO(payload), len(payload), content_type="application/json")

    def point_latest_to(self, version: str) -> None:
        """Make ``version`` the release that deployments and clients pick up."""
        self.write_json(LATEST_NAME, {"version": version, "release": release_name(version), "updated_at": utc_now()})
