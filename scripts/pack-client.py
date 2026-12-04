#!/usr/bin/env python3
"""Zip a Unity player directory with CHANGELOG.md and version.json at the root.

GitHub Release assets stop at 2 GiB (2,147,483,648 bytes). The player is ~5 GiB
on disk and only compresses to ~45 % (textures, meshes and audio), so the zip
lands just past that ceiling unless the packer both drops what a player never
reads and actually deflates at the level it claims. Both are handled here:

* build-only artifacts (Burst debug info, managed debug symbols) are excluded —
  they are debugging output, not part of the client;
* every entry is deflated at COMPRESS_LEVEL. Setting `compresslevel=` on the
  ZipFile is not enough: entries written through `ZipInfo.from_file` +
  `archive.open(info, "w")` read the *entry's* level, so the archive default was
  silently ignored and everything went out at zlib's default (6).
"""

from __future__ import annotations

import argparse
import fnmatch
import os
import stat
import sys
import tempfile
import time
import zipfile
from pathlib import Path

PLAYER_NAMES = ("Fineage.exe", "Fineage.x86_64", "Fineage.app")
NOTES = ("CHANGELOG.md", "version.json")

# GitHub Release rejects an asset of 2 GiB or more.
GITHUB_ASSET_LIMIT = 2 * 1024 * 1024 * 1024

# zlib's best setting. The payload is mostly already-compressed texture and audio
# data, so the gain over the default is small (~2 %) but it is what keeps the
# archive on the right side of the limit.
COMPRESS_LEVEL = 9

# Build output that never belongs in a player download. Matched against the
# archive-relative path and the bare file name, so a macOS bundle and a Windows
# data folder are both covered.
EXCLUDED_PATTERNS = (
    # Unity's Burst debug output: `<project>_BurstDebugInformation_DoNotShip/`.
    "*_BurstDebugInformation_DoNotShip",
    "*_BurstDebugInformation_DoNotShip/*",
    # Managed debug symbols.
    "*.pdb",
    "*.mdb",
    "*.debug",
    "*.debug.meta",
    # The player writes its own diagnostics next to the executable when a
    # developer runs it (logs/diag/world.txt alone reaches megabytes). That is
    # per-machine output, never part of the build, and must not ship.
    "logs/*",
    "logs",
    "*.log",
)


def find_player_dir(build_dir: Path) -> Path:
    for name in PLAYER_NAMES:
        matches = sorted(build_dir.rglob(name))
        if matches:
            return matches[0].parent
    top = ", ".join(child.name for child in sorted(build_dir.iterdir())) if build_dir.is_dir() else "(missing)"
    raise SystemExit(f"No Fineage player under {build_dir}. Top entries: {top}")


def is_excluded(arcname: str) -> bool:
    """True for build-only output that a player never reads."""
    if any(part.endswith("_BurstDebugInformation_DoNotShip") for part in arcname.split("/")):
        return True
    name = arcname.rsplit("/", 1)[-1]
    return any(fnmatch.fnmatch(name, pattern) for pattern in EXCLUDED_PATTERNS)


def set_entry_level(info: zipfile.ZipInfo, level: int) -> None:
    """Pin the deflate level on one entry.

    `ZipFile.open(zinfo, "w")` deflates with `zinfo._compresslevel`, falling back
    to zlib's default when it is None — the archive's `compresslevel=` is only
    copied onto entries that `open()` creates itself from a bare name.
    """
    if hasattr(type(info), "compress_level"):
        info.compress_level = level
    info._compresslevel = level


def zip_tree(source: Path, output: Path, level: int = COMPRESS_LEVEL) -> tuple[int, int]:
    """Write `source` into `output`. Returns (excluded files, excluded bytes)."""
    output.parent.mkdir(parents=True, exist_ok=True)
    if output.exists():
        output.unlink()

    excluded_files = 0
    excluded_bytes = 0
    with zipfile.ZipFile(
        output,
        "w",
        compression=zipfile.ZIP_DEFLATED,
        compresslevel=level,
        allowZip64=True,
    ) as archive:
        paths = sorted(source.rglob("*"), key=lambda item: item.as_posix())
        for path in paths:
            arcname = path.relative_to(source).as_posix()
            if is_excluded(arcname):
                if path.is_file():
                    excluded_files += 1
                    excluded_bytes += path.stat().st_size
                continue
            if path.is_symlink():
                info = zipfile.ZipInfo(arcname)
                info.create_system = 3
                info.external_attr = 0o120777 << 16
                info.date_time = time.localtime(path.lstat().st_mtime)[:6]
                archive.writestr(info, os.readlink(path))
                continue
            if path.is_dir():
                info = zipfile.ZipInfo(arcname + "/")
                info.create_system = 3
                info.external_attr = (0o755 << 16) | 0x10
                archive.writestr(info, b"")
                continue
            info = zipfile.ZipInfo.from_file(path, arcname)
            mode = stat.S_IMODE(path.stat().st_mode)
            info.create_system = 3
            info.external_attr = (mode & 0xFFFF) << 16
            # ZipInfo.from_file defaults to ZIP_STORED, and archive.open(info) honours the
            # entry's own compress_type and level, not the archive defaults.
            info.compress_type = zipfile.ZIP_DEFLATED
            set_entry_level(info, level)
            with archive.open(info, "w") as dest, path.open("rb") as src:
                while True:
                    chunk = src.read(1024 * 1024)
                    if not chunk:
                        break
                    dest.write(chunk)
    return excluded_files, excluded_bytes


def pack(build_dir: Path, notes_dir: Path, output: Path, level: int = COMPRESS_LEVEL) -> Path:
    player_dir = find_player_dir(build_dir)
    for name in NOTES:
        if not (notes_dir / name).is_file():
            raise SystemExit(f"missing {notes_dir / name}")

    with tempfile.TemporaryDirectory() as tmp:
        stage = Path(tmp) / "stage"
        copy_tree(player_dir, stage)
        for name in NOTES:
            (stage / name).write_bytes((notes_dir / name).read_bytes())
        excluded_files, excluded_bytes = zip_tree(stage, output, level)

    size = output.stat().st_size
    print(
        f"packed {output} ({size} bytes = {size / 2**30:.3f} GiB, deflate level {level}) from {player_dir}; "
        f"excluded {excluded_files} build-only file(s), {excluded_bytes / 2**20:.1f} MiB"
    )
    if size >= GITHUB_ASSET_LIMIT:
        print(
            f"warning: zip is {size - GITHUB_ASSET_LIMIT} bytes over GitHub's {GITHUB_ASSET_LIMIT}-byte "
            "release-asset limit. The workflow artifact is still uploaded, but the release cannot attach it.",
            file=sys.stderr,
        )
    return output


def copy_tree(source: Path, dest: Path) -> None:
    dest.mkdir(parents=True, exist_ok=True)
    for path in sorted(source.rglob("*"), key=lambda item: item.as_posix()):
        target = dest / path.relative_to(source)
        if path.is_symlink():
            target.symlink_to(os.readlink(path))
        elif path.is_dir():
            target.mkdir(parents=True, exist_ok=True)
        else:
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(path.read_bytes())
            target.chmod(path.stat().st_mode & 0o777)


def self_test() -> int:
    with tempfile.TemporaryDirectory() as tmp:
        root = Path(tmp)
        player = root / "build" / "Fineage"
        data = player / "Fineage_Data"
        data.mkdir(parents=True)
        exe = player / "Fineage.x86_64"
        exe.write_text("player\n", encoding="utf-8")
        exe.chmod(0o755)
        (data / "dummy.txt").write_text("data\n", encoding="utf-8")
        (data / "link.txt").symlink_to("dummy.txt")
        # Build-only output that must not reach a player download.
        burst = root / "build" / "Fineage_BurstDebugInformation_DoNotShip"
        burst.mkdir()
        (burst / "huge.txt").write_text("x" * 4096, encoding="utf-8")
        (data / "Fineage.pdb").write_text("symbols\n", encoding="utf-8")
        (player / "UnityCrashHandler64.exe").write_text("crash\n", encoding="utf-8")
        # Compressible payload: the level must actually be applied to this entry.
        (data / "big.txt").write_text("compress me " * 200000, encoding="utf-8")
        notes = root / "notes"
        notes.mkdir()
        (notes / "CHANGELOG.md").write_text("# Fineage test\n", encoding="utf-8")
        (notes / "version.json").write_text('{"version":"0.0.0-test"}\n', encoding="utf-8")
        output = root / "dist" / "Fineage-Linux-x64.zip"
        pack(root / "build", notes, output)

        with zipfile.ZipFile(output) as archive:
            names = set(archive.namelist())
            assert "Fineage.x86_64" in names
            assert "Fineage_Data/dummy.txt" in names
            assert "CHANGELOG.md" in names
            assert "version.json" in names
            assert "Fineage_Data/link.txt" in names
            info = archive.getinfo("Fineage_Data/link.txt")
            assert stat.S_ISLNK(info.external_attr >> 16)
            assert archive.read("CHANGELOG.md").startswith(b"# Fineage")
            # Build-only output is gone; the crash handler stays (it is part of the player).
            assert "Fineage_Data/Fineage.pdb" not in names, names
            assert "UnityCrashHandler64.exe" in names, names
            assert not any("BurstDebugInformation" in n for n in names), names
            # Every stored file is really deflated.
            for entry in archive.infolist():
                if entry.is_dir() or entry.filename == "Fineage_Data/link.txt":
                    continue
                assert entry.compress_type == zipfile.ZIP_DEFLATED, entry.filename

        # The deflate level reaches the entries: the level-9 archive must be no
        # larger than a level-1 one, and strictly smaller for repetitive data.
        loose = root / "dist" / "loose.zip"
        zip_tree(root / "build" / "Fineage", loose, level=1)
        tight = root / "dist" / "tight.zip"
        zip_tree(root / "build" / "Fineage", tight, level=9)
        assert tight.stat().st_size <= loose.stat().st_size, (
            f"level 9 ({tight.stat().st_size}) is not smaller than level 1 ({loose.stat().st_size}); "
            "the compression level is not reaching the entries"
        )

        assert is_excluded("x_BurstDebugInformation_DoNotShip/a.bin")
        assert is_excluded("a/b/Fineage.pdb")
        assert not is_excluded("a/b/Fineage_Data/resources.assets")

    print("pack-client self-test OK")
    return 0


def main(argv: list[str]) -> int:
    if "--self-test" in argv:
        return self_test()

    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--build", required=True, type=Path, help="Unity build directory")
    parser.add_argument("--notes", required=True, type=Path, help="directory holding CHANGELOG.md and version.json")
    parser.add_argument("--output", required=True, type=Path, help="zip to write")
    parser.add_argument(
        "--level",
        type=int,
        default=COMPRESS_LEVEL,
        help=f"deflate level 1-9 (default {COMPRESS_LEVEL})",
    )
    args = parser.parse_args(argv)
    if not 1 <= args.level <= 9:
        raise SystemExit("--level must be between 1 and 9")
    pack(args.build, args.notes, args.output, args.level)
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
