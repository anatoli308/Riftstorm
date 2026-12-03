"""Password hashing with scrypt; the cost parameters travel with every hash."""

from __future__ import annotations

import base64
import binascii
import hashlib
import hmac
import secrets
from dataclasses import dataclass

_ALGORITHM = "scrypt"
_SALT_BYTES = 16
_KEY_BYTES = 32
_MAX_N = 2**20


@dataclass(frozen=True)
class PasswordHasher:
    # OWASP password storage cheat sheet: N=2^14, r=8, p=5 (16 MiB per hash).
    n: int = 2**14
    r: int = 8
    p: int = 5

    def hash(self, password: str) -> str:
        salt = secrets.token_bytes(_SALT_BYTES)
        key = _derive(password, salt, self.n, self.r, self.p, _KEY_BYTES)
        return "$".join(
            (_ALGORITHM, str(self.n), str(self.r), str(self.p), _encode(salt), _encode(key))
        )

    def verify(self, password: str, encoded: str) -> bool:
        try:
            algorithm, n, r, p, salt_text, key_text = encoded.split("$")
            cost = (int(n), int(r), int(p))
            salt = base64.b64decode(salt_text, validate=True)
            expected = base64.b64decode(key_text, validate=True)
        except (ValueError, binascii.Error):
            return False
        if algorithm != _ALGORITHM or not expected or not 1 < cost[0] <= _MAX_N:
            return False
        try:
            actual = _derive(password, salt, *cost, len(expected))
        except ValueError:
            return False
        return hmac.compare_digest(actual, expected)


def _derive(password: str, salt: bytes, n: int, r: int, p: int, length: int) -> bytes:
    return hashlib.scrypt(
        password.encode("utf-8"),
        salt=salt,
        n=n,
        r=r,
        p=p,
        dklen=length,
        maxmem=128 * r * (n + p + 2) + 1024 * 1024,
    )


def _encode(raw: bytes) -> str:
    return base64.b64encode(raw).decode("ascii")
