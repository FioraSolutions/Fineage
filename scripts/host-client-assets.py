#!/usr/bin/env python3
"""Write the release manifest the landing page reads when zips are self-hosted.

GitHub Release assets stop at 2 GiB. When the client zips are published to our
own storage instead, the landing page must learn their URLs from somewhere other
than the GitHub release. It reads the same shape as the GitHub releases API when
`FINEAGE_RELEASE_API_URL` points away from api.github.com:

    { "tag_name": "...", "published_at": "...", "prerelease": false,
      "html_url": "...", "body": "...", "assets": [
        { "name": "...", "browser_download_url": "...", "size": 123 } ] }

`worker/release-loader.ts` in the landing repo already accepts any https asset
host in that mode (`allowAnyHttps`), so this file is the whole server side: build
the manifest, upload it and the zips, and point one variable at it.

`version.json` stays the human-readable build descriptor; this is the machine
manifest. Keeping them apart means the download URLs can move (R2, a CDN, a
mirror) without touching the release notes a player reads.

Usage:
    host-client-assets.py --base-url https://dl.fineage.evpoint.by \\
        --tag playtest-0.1.16 --version 0.1.16 --commit <sha> \\
        --output manifest/release.json Fineage-Windows-x64.zip Fineage-macOS.zip
"""

from __future__ import annotations

import argparse
import hashlib
import json
import re
import sys
from datetime import datetime, timezone
from pathlib import Path

# Mirrors SKIP_ASSET / classifyAsset in fineage-play-landing/shared/release.ts.
# A name that lands on no platform is dropped, not published under a guess.
PLATFORMS = (
    ("windows", re.compile(r"(?:^|[^a-z])(?:windows|win64|win32|win)(?:[^a-z]|$)")),
    ("macos", re.compile(r"(?:^|[^a-z])(?:macos|osx|darwin|mac)(?:[^a-z]|$)")),
    ("linux", re.compile(r"(?:^|[^a-z])linux(?:[^a-z]|$)")),
)


def platform_of(name: str) -> str | None:
    """The one platform a file name belongs to, or None when it is ambiguous."""
    lowered = name.lower()
    hits = [platform for platform, pattern in PLATFORMS if pattern.search(lowered)]
    return hits[0] if len(hits) == 1 else None


def asset_url(base_url: str, tag: str, name: str) -> str:
    """Absolute URL of one asset under `base_url/<tag>/<name>`.

    The tag is part of the path so a new release never overwrites a zip a player
    is still downloading, and so an old manifest keeps resolving.
    """
    root = base_url.rstrip("/")
    if not root.startswith("https://"):
        raise ValueError(f"base URL must be https, got {base_url!r}")
    if not tag or "/" in tag:
        raise ValueError(f"tag must be a single path segment, got {tag!r}")
    return f"{root}/{tag}/{name}"


def sha256_of(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as handle:
        for chunk in iter(lambda: handle.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def build_manifest(
    zips: list[Path],
    base_url: str,
    tag: str,
    version: str,
    commit: str,
    changelog: str,
    prerelease: bool,
    published_at: str | None = None,
) -> dict[str, object]:
    assets = []
    seen: dict[str, str] = {}
    for zip_path in zips:
        name = zip_path.name
        platform = platform_of(name)
        if platform is None:
            raise ValueError(
                f"{name} names no single platform; refusing to publish it without one"
            )
        if platform in seen:
            raise ValueError(
                f"two files for {platform}: {seen[platform]} and {name}; "
                "the landing page picks one per platform"
            )
        seen[platform] = name
        if not zip_path.is_file():
            raise ValueError(f"{name} does not exist at {zip_path}")
        assets.append(
            {
                "name": name,
                "browser_download_url": asset_url(base_url, tag, name),
                "size": zip_path.stat().st_size,
                "platform": platform,
                "sha256": sha256_of(zip_path),
            }
        )

    return {
        "tag_name": tag,
        "name": f"Fineage {version}",
        "published_at": published_at
        or datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"),
        "prerelease": prerelease,
        "draft": False,
        "html_url": f"https://github.com/FioraSolutions/Fineage/releases/tag/{tag}",
        "body": changelog,
        "version": version,
        "commit": commit,
        "assets": assets,
    }


def self_test() -> int:
    assert platform_of("Fineage-Windows-x64.zip") == "windows"
    assert platform_of("Fineage-macOS.zip") == "macos"
    assert platform_of("Fineage-Linux-x64.zip") == "linux"
    # Both words present: not a single platform, so the caller must not guess.
    assert platform_of("Fineage-Windows-macOS.zip") is None
    assert platform_of("notes.txt") is None

    assert (
        asset_url("https://dl.example.com/", "playtest-0.1.16", "a.zip")
        == "https://dl.example.com/playtest-0.1.16/a.zip"
    )
    assert (
        asset_url("https://dl.example.com", "v1.0.0", "a.zip")
        == "https://dl.example.com/v1.0.0/a.zip"
    )
    for bad in ("http://dl.example.com", "dl.example.com"):
        try:
            asset_url(bad, "t", "a.zip")
        except ValueError:
            pass
        else:
            raise AssertionError(f"non-https base must be refused: {bad}")
    try:
        asset_url("https://dl.example.com", "a/b", "a.zip")
    except ValueError:
        pass
    else:
        raise AssertionError("a tag with a slash must be refused")

    import tempfile

    with tempfile.TemporaryDirectory() as tmp:
        root = Path(tmp)
        win = root / "Fineage-Windows-x64.zip"
        mac = root / "Fineage-macOS.zip"
        win.write_bytes(b"windows-bytes")
        mac.write_bytes(b"mac")

        manifest = build_manifest(
            [win, mac],
            base_url="https://dl.example.com",
            tag="playtest-0.1.16",
            version="0.1.16",
            commit="abc123",
            changelog="- did a thing",
            prerelease=False,
            published_at="2026-12-05T00:00:00Z",
        )
        assert manifest["tag_name"] == "playtest-0.1.16"
        assert manifest["prerelease"] is False
        assert manifest["body"] == "- did a thing"
        names = [a["name"] for a in manifest["assets"]]
        assert names == ["Fineage-Windows-x64.zip", "Fineage-macOS.zip"]
        assert manifest["assets"][0]["browser_download_url"] == (
            "https://dl.example.com/playtest-0.1.16/Fineage-Windows-x64.zip"
        )
        assert manifest["assets"][0]["size"] == len(b"windows-bytes")
        assert manifest["assets"][0]["sha256"] == hashlib.sha256(b"windows-bytes").hexdigest()

        # Two zips for the same platform would make the landing page pick one
        # silently, so it is an error instead.
        dup = root / "Fineage-Windows-arm64.zip"
        dup.write_bytes(b"x")
        try:
            build_manifest(
                [win, dup], "https://dl.example.com", "t", "1", "c", "", False
            )
        except ValueError as error:
            assert "two files for windows" in str(error)
        else:
            raise AssertionError("duplicate platform must be refused")

        try:
            build_manifest(
                [root / "notes.txt"], "https://dl.example.com", "t", "1", "c", "", False
            )
        except ValueError:
            pass
        else:
            raise AssertionError("a file with no platform must be refused")

    print("host-client-assets self-test OK")
    return 0


def main(argv: list[str]) -> int:
    if "--self-test" in argv:
        return self_test()

    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("zips", nargs="+", type=Path, help="client zips to publish")
    parser.add_argument("--base-url", required=True, help="https root the zips are served from")
    parser.add_argument("--tag", required=True, help="release tag; also the path segment")
    parser.add_argument("--version", required=True)
    parser.add_argument("--commit", required=True)
    parser.add_argument("--changelog", type=Path, help="markdown file for the release body")
    parser.add_argument("--prerelease", action="store_true")
    parser.add_argument("--output", required=True, type=Path, help="manifest path to write")
    args = parser.parse_args(argv)

    changelog = ""
    if args.changelog:
        changelog = args.changelog.read_text(encoding="utf-8")

    try:
        manifest = build_manifest(
            args.zips,
            base_url=args.base_url,
            tag=args.tag,
            version=args.version,
            commit=args.commit,
            changelog=changelog,
            prerelease=args.prerelease,
        )
    except ValueError as error:
        print(f"error: {error}", file=sys.stderr)
        return 1

    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
    print(f"manifest {args.output} with {len(manifest['assets'])} asset(s)")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
