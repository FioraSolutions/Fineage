#!/usr/bin/env python3
"""Resolve the playtest endpoints for the release workflow's job outputs.

`secrets` cannot appear in a `with:` value of a reusable workflow call, so the
platform builds cannot read the host overrides themselves. Resolve them once in
the prepare job and pass the results down as inputs.

Empty stays empty-compatible: the Cloudflare defaults live in playtest_hosts.py
and are read here, not repeated in YAML.
"""

from __future__ import annotations

import os
import sys

from playtest_hosts import (
    GAME_HOST,
    GAME_PORT,
    LOGIN_HOST,
    LOGIN_PORT,
    NET_TLS_SPKI_PINS,
    PUBLIC_HOST,
)


def resolve(env: dict[str, str]) -> dict[str, str]:
    return {
        "public_host": env.get("FINEAGE_PUBLIC_HOST", "").strip() or PUBLIC_HOST,
        "login_host": env.get("FINEAGE_LOGIN_HOST", "").strip() or LOGIN_HOST,
        "game_host": env.get("FINEAGE_GAME_HOST", "").strip() or GAME_HOST,
        "login_port": env.get("FINEAGE_LOGIN_PORT", "").strip() or str(LOGIN_PORT),
        "game_port": env.get("FINEAGE_GAME_PORT", "").strip() or str(GAME_PORT),
        "net_tls_spki_pins": env.get("FINEAGE_NET_TLS_SPKI_PINS", "").strip() or NET_TLS_SPKI_PINS,
    }


def self_test() -> int:
    defaults = resolve({})
    assert defaults == {
        "public_host": PUBLIC_HOST,
        "login_host": LOGIN_HOST,
        "game_host": GAME_HOST,
        "login_port": str(LOGIN_PORT),
        "game_port": str(GAME_PORT),
        "net_tls_spki_pins": NET_TLS_SPKI_PINS,
    }, defaults
    # A blank override is not an override: the job output must stay a host.
    assert resolve({"FINEAGE_PUBLIC_HOST": "   "})["public_host"] == PUBLIC_HOST
    overridden = resolve(
        {
            "FINEAGE_PUBLIC_HOST": "play.example",
            "FINEAGE_LOGIN_HOST": "login.example",
            "FINEAGE_GAME_HOST": "game.example",
            "FINEAGE_LOGIN_PORT": "4106",
            "FINEAGE_GAME_PORT": "9777",
            "FINEAGE_NET_TLS_SPKI_PINS": "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=",
        }
    )
    assert overridden == {
        "public_host": "play.example",
        "login_host": "login.example",
        "game_host": "game.example",
        "login_port": "4106",
        "game_port": "9777",
        "net_tls_spki_pins": "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=",
    }, overridden
    print("resolve-playtest-endpoints self-test OK")
    return 0


def main(argv: list[str]) -> int:
    if "--self-test" in argv:
        return self_test()
    for key, value in resolve(dict(os.environ)).items():
        print(f"{key}={value}")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
