#!/usr/bin/env python3
"""Upload the client zips and the release manifest to an S3-compatible bucket.

GitHub Release assets stop at 2 GiB, so the zips are published to R2 instead and
the landing page reads a manifest from there (see `host-client-assets.py`). This
script is the upload half: it puts every zip under `<tag>/` and the manifest at
`latest.json`, which is the URL `FINEAGE_RELEASE_API_URL` points at.

Two rules the code enforces, because both failures are silent otherwise:

* A zip is uploaded before the manifest that names it. A manifest published
  first would send players to a 404 for however long the upload takes.
* The manifest is uploaded last and with `Cache-Control: no-store`. Cloudflare
  caches `latest.json` at the edge, and a stale one would keep pointing at the
  previous release long after a new one is live.

Object layout:

    <tag>/Fineage-Windows-x64.zip   immutable, long cache
    <tag>/Fineage-macOS.zip         immutable, long cache
    latest.json                     no-store, always the newest manifest
    <tag>/release.json              immutable, the manifest as published

Usage:
    publish-r2.py --endpoint https://<account>.r2.cloudflarestorage.com \\
        --bucket fineage-client --tag playtest-0.1.16 \\
        --manifest manifest/release.json Fineage-Windows-x64.zip Fineage-macOS.zip
"""

from __future__ import annotations

import argparse
import os
import sys
from pathlib import Path

# A player downloads the same zip at most once; every later request must not hit
# the bucket. The tag is in the path, so a URL never points at different bytes.
ZIP_CACHE = "public, max-age=31536000, immutable"
MANIFEST_CACHE = "no-store"

# The manifest the landing page polls. Read-only tests write elsewhere.
LATEST_KEY = "latest.json"

# R2's S3 endpoint is region-less, but the S3 SDK insists on one.
REGION = "auto"


def client(endpoint: str, key_id: str, secret: str):
    try:
        import boto3
        from botocore.config import Config
    except ImportError:
        print(
            "error: boto3 is not installed. Run `pip install boto3` "
            "(the release workflow installs it).",
            file=sys.stderr,
        )
        raise SystemExit(1)

    return boto3.client(
        "s3",
        endpoint_url=endpoint,
        aws_access_key_id=key_id,
        aws_secret_access_key=secret,
        region_name=REGION,
        config=Config(signature_version="s3v4", retries={"max_attempts": 5, "mode": "standard"}),
    )


def upload(s3, bucket: str, key: str, path: Path, content_type: str, cache_control: str) -> None:
    size = path.stat().st_size
    print(f"uploading {path.name} ({size} bytes) -> {bucket}/{key}")
    s3.upload_file(
        str(path),
        bucket,
        key,
        ExtraArgs={"ContentType": content_type, "CacheControl": cache_control},
    )


def publish(
    s3,
    bucket: str,
    tag: str,
    manifest: Path,
    zips: list[Path],
    latest_key: str = LATEST_KEY,
) -> None:
    # Zips first: the manifest must never name an object that is not there yet.
    for zip_path in zips:
        upload(
            s3,
            bucket,
            f"{tag}/{zip_path.name}",
            zip_path,
            content_type="application/zip",
            cache_control=ZIP_CACHE,
        )

    upload(
        s3,
        bucket,
        f"{tag}/release.json",
        manifest,
        content_type="application/json; charset=utf-8",
        cache_control=ZIP_CACHE,
    )
    # `latest_key` exists so a credential probe can write a manifest nobody
    # follows. Overwriting the real latest.json from a test run would point the
    # landing page at a tag whose zips do not exist.
    upload(
        s3,
        bucket,
        latest_key,
        manifest,
        content_type="application/json; charset=utf-8",
        cache_control=MANIFEST_CACHE,
    )


def self_test() -> int:
    """The layout is the contract the landing page relies on, so pin it."""
    calls: list[tuple[str, str]] = []

    class FakeS3:
        def upload_file(self, filename, bucket, key, ExtraArgs=None):
            calls.append((key, (ExtraArgs or {}).get("CacheControl", "")))

    import tempfile

    with tempfile.TemporaryDirectory() as tmp:
        root = Path(tmp)
        win = root / "Fineage-Windows-x64.zip"
        mac = root / "Fineage-macOS.zip"
        manifest = root / "release.json"
        win.write_bytes(b"w")
        mac.write_bytes(b"m")
        manifest.write_bytes(b"{}")

        publish(FakeS3(), "bucket", "playtest-1.2.3", manifest, [win, mac])

        keys = [key for key, _ in calls]
        assert keys == [
            "playtest-1.2.3/Fineage-Windows-x64.zip",
            "playtest-1.2.3/Fineage-macOS.zip",
            "playtest-1.2.3/release.json",
            "latest.json",
        ], keys
        # The manifest is last, and only it is uncached.
        assert calls[-1][1] == MANIFEST_CACHE
        assert all(cache == ZIP_CACHE for _, cache in calls[:-1])

        # A credential probe must leave latest.json alone.
        calls.clear()
        publish(
            FakeS3(),
            "bucket",
            "test-probe",
            manifest,
            [win],
            latest_key="test-probe/latest.json",
        )
        assert calls[-1][0] == "test-probe/latest.json", calls[-1][0]
        assert all(key != "latest.json" for key, _ in calls)

    print("publish-r2 self-test OK")
    return 0


def main(argv: list[str]) -> int:
    if "--self-test" in argv:
        return self_test()

    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("zips", nargs="+", type=Path)
    parser.add_argument("--endpoint", required=True)
    parser.add_argument("--bucket", required=True)
    parser.add_argument("--tag", required=True)
    parser.add_argument("--manifest", required=True, type=Path)
    parser.add_argument(
        "--latest-key",
        default=LATEST_KEY,
        help=(
            "object the manifest is also written to; the landing page reads "
            "latest.json, so a credential probe must pass a different key"
        ),
    )
    args = parser.parse_args(argv)

    key_id = os.environ.get("R2_ACCESS_KEY_ID", "")
    secret = os.environ.get("R2_SECRET_ACCESS_KEY", "")
    if not key_id or not secret:
        print(
            "error: R2_ACCESS_KEY_ID and R2_SECRET_ACCESS_KEY must be set; "
            "create an R2 API token in the Cloudflare dashboard.",
            file=sys.stderr,
        )
        return 1
    for path in [*args.zips, args.manifest]:
        if not path.is_file():
            print(f"error: {path} does not exist", file=sys.stderr)
            return 1

    publish(
        client(args.endpoint, key_id, secret),
        args.bucket,
        args.tag,
        args.manifest,
        args.zips,
        latest_key=args.latest_key,
    )
    print(f"published {args.tag} to {args.bucket}")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
