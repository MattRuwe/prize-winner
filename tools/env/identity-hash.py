#!/usr/bin/env python3
"""
An ASP.NET Core Identity password hash (format v3, the default since .NET 7: PBKDF2 with
HMAC-SHA512, 100,000 iterations, a 16-byte salt and a 32-byte subkey), for setting a known password
on rows in a scrubbed production copy without running the app.

    printf '%s' "$PASSWORD" | python3 -I tools/env/identity-hash.py

Reads the password from stdin, never the command line. Prints the base64 hash.
"""
import base64
import hashlib
import os
import sys

ITERATIONS = 100_000
PRF_HMACSHA512 = 2


def identity_v3_hash(password: str, salt: bytes) -> str:
    subkey = hashlib.pbkdf2_hmac("sha512", password.encode("utf-8"), salt, ITERATIONS, 32)
    blob = (b"\x01" + PRF_HMACSHA512.to_bytes(4, "big") + ITERATIONS.to_bytes(4, "big")
            + len(salt).to_bytes(4, "big") + salt + subkey)
    return base64.b64encode(blob).decode("ascii")


if __name__ == "__main__":
    password = sys.stdin.read()
    if not password:
        sys.exit("no password on stdin")
    print(identity_v3_hash(password, os.urandom(16)))
