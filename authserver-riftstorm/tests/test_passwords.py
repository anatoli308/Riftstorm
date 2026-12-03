from __future__ import annotations

from riftstorm_auth.passwords import PasswordHasher

FAST = PasswordHasher(n=2**8)


def test_hash_verifies_only_the_right_password() -> None:
    encoded = FAST.hash("correct horse")

    assert FAST.verify("correct horse", encoded)
    assert not FAST.verify("correct horsf", encoded)
    assert not FAST.verify("", encoded)


def test_hash_carries_its_parameters_and_a_random_salt() -> None:
    first = FAST.hash("correct horse")
    second = FAST.hash("correct horse")

    algorithm, n, r, p, salt, key = first.split("$")
    assert (algorithm, n, r, p) == ("scrypt", "256", "8", "5")
    assert first != second
    assert salt != second.split("$")[4]
    assert "correct horse" not in first


def test_default_cost_follows_the_owasp_recommendation() -> None:
    hasher = PasswordHasher()

    assert (hasher.n, hasher.r, hasher.p) == (2**14, 8, 5)
    assert hasher.verify("correct horse", hasher.hash("correct horse"))


def test_verify_uses_the_parameters_stored_with_the_hash() -> None:
    encoded = PasswordHasher(n=2**6, r=4, p=1).hash("correct horse")

    assert PasswordHasher().verify("correct horse", encoded)


def test_verify_rejects_malformed_hashes() -> None:
    valid = FAST.hash("correct horse")
    salt, key = valid.split("$")[4:]

    for broken in (
        "",
        "plain-text",
        valid.replace("scrypt", "md5"),
        f"scrypt$256$8$5${salt}",
        f"scrypt$abc$8$5${salt}${key}",
        f"scrypt$255$8$5${salt}${key}",
        f"scrypt$256$8$5${salt}$",
        f"scrypt$256$8$5$!!!${key}",
        f"scrypt${2**40}$8$5${salt}${key}",
    ):
        assert not FAST.verify("correct horse", broken)
