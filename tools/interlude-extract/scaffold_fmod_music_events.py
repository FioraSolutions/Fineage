#!/usr/bin/env python3
"""Create FMOD Studio metadata (Event + AudioFile) for imported Interlude music OGGs.

Clones the single-sound ``nt_oren`` event layout. Does not build Music.bank — run
``scripts/rebuild-interlude-music.sh`` on Mac after this and ``import_interlude_music_ogg.py``.
"""
from __future__ import annotations

import argparse
import re
import sys
import uuid
import xml.etree.ElementTree as ET
from pathlib import Path

from music_bank_util import (
    FMOD_META,
    FMOD_MUSIC_ASSETS,
    MUSIC_BANK_GUID,
    conventional_event_path,
    guess_ogg_category,
    iter_fmod_music_events,
    music_volume_track_names,
    musicinfo_unique_tracks,
)

MUSIC_ROOT_FOLDER = "f3d5c7de-bea1-4466-a885-09a15cf9c30a"
L2_LOBBY_FOLDER = "696ebd8b-74d6-4042-a1f5-d965653839e2"
MASTER_ASSET_FOLDER = "65641f76-d24d-4b0d-abbe-f1b29b598cec"
TEMPLATE_EVENT = FMOD_META / "Event" / "{48262513-6242-44e5-aa5a-04c9c45643f5}.xml"

# Stable folder GUIDs under Music/ (created on demand).
_CATEGORY_FOLDER_IDS = {
    "Interior": uuid.UUID("a1b2c3d4-e5f6-4789-a012-3456789abcde"),
    "City": uuid.UUID("b2c3d4e5-f6a7-4890-b123-456789abcdef"),
    "Login": uuid.UUID("c3d4e5f6-a7b8-4901-c234-56789abcdef0"),
    "Special": uuid.UUID("d4e5f6a7-b8c9-4012-d345-6789abcdef01"),
    "Char": uuid.UUID("e5f6a7b8-c9d0-4123-e456-789abcdef012"),
}

GUID_RE = re.compile(r"\{[0-9a-fA-F-]{36}\}")


def _new_guid() -> str:
    return str(uuid.uuid4())


def _write_folder(name: str, folder_id: uuid.UUID, parent: str) -> None:
    path = FMOD_META / "EventFolder" / f"{{{folder_id}}}.xml"
    if path.is_file():
        return
    xml = f"""<?xml version="1.0" encoding="UTF-8"?>
<objects serializationModel="Studio.02.02.00">
\t<object class="EventFolder" id="{{{folder_id}}}">
\t\t<property name="name">
\t\t\t<value>{name}</value>
\t\t</property>
\t\t<relationship name="folder">
\t\t\t<destination>{{{parent}}}</destination>
\t\t</relationship>
\t</object>
</objects>
"""
    path.write_text(xml, encoding="utf-8")


def _ensure_category_folders() -> None:
    for name, fid in _CATEGORY_FOLDER_IDS.items():
        _write_folder(name, fid, MUSIC_ROOT_FOLDER)


def _folder_guid_for_event_path(event_path: str) -> str:
    parts = event_path.replace("event:/Music/", "").split("/")
    if not parts:
        return MUSIC_ROOT_FOLDER
    head = parts[0]
    if head == "l2_lobby":
        return L2_LOBBY_FOLDER
    if head in _CATEGORY_FOLDER_IDS:
        return str(_CATEGORY_FOLDER_IDS[head])
    # Tile folders like 17_25 already exist in the project; look up by name.
    folder_dir = FMOD_META / "EventFolder"
    for path in folder_dir.glob("*.xml"):
        tree = ET.parse(path)
        obj = tree.getroot().find(".//object[@class='EventFolder']")
        if obj is None:
            continue
        name_el = obj.find("./property[@name='name']/value")
        if name_el is not None and name_el.text == head:
            return obj.attrib.get("id", "").strip("{}")
    return MUSIC_ROOT_FOLDER


def _existing_event_paths() -> set[str]:
    return {path for path, _ in iter_fmod_music_events()}


def _existing_audio_paths() -> dict[str, str]:
    out: dict[str, str] = {}
    audio_dir = FMOD_META / "AudioFile"
    if not audio_dir.is_dir():
        return out
    for path in audio_dir.glob("*.xml"):
        tree = ET.parse(path)
        obj = tree.getroot().find(".//object[@class='AudioFile']")
        if obj is None:
            continue
        ap = obj.find("./property[@name='assetPath']/value")
        oid = obj.attrib.get("id", "").strip("{}")
        if ap is not None and ap.text and oid:
            out[ap.text.strip()] = oid
    return out


def _find_ogg_for_track(track: str) -> Path | None:
    stem = track.strip().lower()
    if not stem:
        return None
    cat = guess_ogg_category(track)
    direct = FMOD_MUSIC_ASSETS / cat / f"{stem}.ogg"
    if direct.is_file():
        return direct
    matches = list(FMOD_MUSIC_ASSETS.rglob(f"{stem}.ogg"))
    if matches:
        return matches[0]
    return None


def _event_stem_for_track(track: str, event_path: str) -> str:
    # Retail Talking Island town uses 17_25_talkingisland, not nt_speaking.
    if track.upper() == "NT_SPEAKING" and event_path.endswith("17_25_talkingisland"):
        return "17_25_talkingisland"
    return track.strip().lower()


def _write_audio_file(asset_rel: str, length: float, audio_guid: str) -> None:
    path = FMOD_META / "AudioFile" / f"{{{audio_guid}}}.xml"
    if path.is_file():
        return
    xml = f"""<?xml version="1.0" encoding="UTF-8"?>
<objects serializationModel="Studio.02.02.00">
\t<object class="AudioFile" id="{{{audio_guid}}}">
\t\t<property name="assetPath">
\t\t\t<value>{asset_rel}</value>
\t\t</property>
\t\t<property name="isStreaming">
\t\t\t<value>true</value>
\t\t</property>
\t\t<property name="frequencyInKHz">
\t\t\t<value>44.0999985</value>
\t\t</property>
\t\t<property name="channelCount">
\t\t\t<value>2</value>
\t\t</property>
\t\t<property name="length">
\t\t\t<value>{length}</value>
\t\t</property>
\t\t<relationship name="masterAssetFolder">
\t\t\t<destination>{{{MASTER_ASSET_FOLDER}}}</destination>
\t\t</relationship>
\t</object>
</objects>
"""
    path.write_text(xml, encoding="utf-8")


def _clone_event(template: str, *, event_guid: str, event_name: str, folder_guid: str, audio_guid: str, length: float) -> str:
    mapping: dict[str, str] = {}
    for match in GUID_RE.findall(template):
        if match not in mapping:
            mapping[match] = "{" + _new_guid() + "}"
    mapping["{48262513-6242-44e5-aa5a-04c9c45643f5}"] = "{" + event_guid + "}"
    mapping["{696ebd8b-74d6-4042-a1f5-d965653839e2}"] = "{" + folder_guid + "}"
    mapping["{fa0d244b-bed4-43fc-87f3-806f674cbeec}"] = "{" + audio_guid + "}"
    mapping["{ad9e8f2b-af5b-4194-af12-590617ccf463}"] = "{" + MUSIC_BANK_GUID + "}"

    out = template
    for old, new in mapping.items():
        out = out.replace(old, new)
    out = out.replace("<value>nt_oren</value>", f"<value>{event_name}</value>")
    out = re.sub(
        r"<property name=\"length\">\s*<value>[\d.]+</value>\s*</property>",
        f"<property name=\"length\">\n\t\t\t<value>{length}</value>\n\t\t</property>",
        out,
        count=1,
    )
    return out


def scaffold_track(track: str, template: str, audio_paths: dict[str, str], dry_run: bool) -> bool:
    event_path = conventional_event_path(track)
    if event_path.startswith("event:/Music/Interior/"):
        # Tile-specific interior events (17_25/*) are authored manually.
        return False
    ogg = _find_ogg_for_track(track)
    if ogg is None:
        return False
    asset_rel = str(Path("Music") / ogg.relative_to(FMOD_MUSIC_ASSETS))

    event_name = _event_stem_for_track(track, event_path)
    folder_guid = _folder_guid_for_event_path(event_path)
    event_guid = _new_guid()
    audio_guid = audio_paths.get(asset_rel) or _new_guid()
    length = 120.0

    event_file = FMOD_META / "Event" / f"{{{event_guid}}}.xml"
    if dry_run:
        print(f"would scaffold {track} -> {event_path} ({asset_rel})")
        return True

    _write_audio_file(asset_rel, length, audio_guid)
    xml = _clone_event(
        template,
        event_guid=event_guid,
        event_name=event_name,
        folder_guid=folder_guid,
        audio_guid=audio_guid,
        length=length,
    )
    event_file.write_text(xml, encoding="utf-8")
    return True


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument(
        "--tracks",
        nargs="*",
        help="Scaffold only these musicinfo names (default: all MusicVolume + musicinfo tracks with OGG)",
    )
    parser.add_argument("--dry-run", action="store_true")
    args = parser.parse_args()

    if not TEMPLATE_EVENT.is_file():
        print(f"Missing template event: {TEMPLATE_EVENT}", file=sys.stderr)
        return 1

    _ensure_category_folders()
    template = TEMPLATE_EVENT.read_text(encoding="utf-8")
    existing = _existing_event_paths()
    audio_paths = _existing_audio_paths()

    if args.tracks:
        wanted = sorted(set(args.tracks))
    else:
        wanted = sorted(music_volume_track_names() | musicinfo_unique_tracks())

    created = 0
    skipped = 0
    no_ogg = 0
    for track in wanted:
        event_path = conventional_event_path(track)
        if event_path in existing:
            skipped += 1
            continue
        if track.upper() == "NT_SPEAKING" and any("talkingisland" in p for p in existing):
            skipped += 1
            continue
        if scaffold_track(track, template, audio_paths, dry_run=args.dry_run):
            created += 1
        else:
            no_ogg += 1

    print(
        f"scaffold_fmod_music_events: created={created} skipped_existing={skipped} no_ogg={no_ogg}",
        file=sys.stderr,
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())