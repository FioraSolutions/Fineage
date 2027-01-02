"""Shared helpers for Interlude musicinfo ↔ FMOD Music.bank coverage."""
from __future__ import annotations

import csv
import re
import uuid
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
FMOD_META = ROOT / "l2-unity-fmod" / "Metadata"
FMOD_MUSIC_ASSETS = ROOT / "l2-unity-fmod" / "Assets" / "Music"
MUSIC_BANK = ROOT / "l2-unity" / "Assets" / "StreamingAssets" / "Music.bank"
MASTER_STRINGS_BANK = ROOT / "l2-unity" / "Assets" / "StreamingAssets" / "Master.strings.bank"
MUSICINFO_TSV = ROOT / "l2-unity" / "Assets" / "StreamingAssets" / "Data" / "Meta" / "Sounds" / "musicinfo-tracks.tsv"
BANK_EVENTS_TSV = (
    ROOT / "l2-unity" / "Assets" / "StreamingAssets" / "Data" / "Meta" / "Sounds" / "official-music-bank-events.tsv"
)
MUSIC_VOLUMES_GZ = (
    ROOT / "l2-unity" / "Assets" / "StreamingAssets" / "Data" / "Meta" / "Sounds" / "official-music-volumes.json.gz"
)

MUSIC_BANK_GUID = "ad9e8f2b-af5b-4194-af12-590617ccf463"


def bank_has_name(bank_bytes: bytes, name: str) -> bool:
    if not bank_bytes or not name or len(name) < 4:
        return False
    raw = name.encode("ascii", "ignore")
    if not raw:
        return False
    low = name.lower().encode("ascii", "ignore")
    if raw in bank_bytes or low in bank_bytes:
        return True
    u16 = b"\x00".join(bytes([c]) for c in raw) + b"\x00"
    u16l = b"\x00".join(bytes([c]) for c in low) + b"\x00"
    return u16 in bank_bytes or u16l in bank_bytes


def bank_has_guid(bank_bytes: bytes, guid: str) -> bool:
    """Return True if the FMOD GUID (little-endian 16 bytes) appears in the compiled bank."""
    if not bank_bytes or not guid:
        return False
    try:
        raw = uuid.UUID(guid.strip("{}")).bytes_le
    except ValueError:
        return False
    return raw in bank_bytes


def _parse_audio_files() -> dict[str, str]:
    """AudioFile guid -> assetPath (e.g. Music/Interior/s16_l.ogg)."""
    out: dict[str, str] = {}
    audio_dir = FMOD_META / "AudioFile"
    if not audio_dir.is_dir():
        return out
    for path in audio_dir.glob("*.xml"):
        tree = ET.parse(path)
        root = tree.getroot()
        for obj in root.findall(".//object[@class='AudioFile']"):
            oid = obj.attrib.get("id", "").strip("{}")
            ap_el = obj.find("./property[@name='assetPath']/value")
            if oid and ap_el is not None and ap_el.text:
                out[oid] = ap_el.text.strip()
    return out


def _parse_folders() -> dict[str, tuple[str, str | None]]:
    """guid -> (name, parent_guid or None)."""
    out: dict[str, tuple[str, str | None]] = {}
    folder_dir = FMOD_META / "EventFolder"
    if not folder_dir.is_dir():
        return out
    guid_re = re.compile(r"\{([0-9a-f-]{36})\}")
    for path in folder_dir.glob("*.xml"):
        tree = ET.parse(path)
        root = tree.getroot()
        for obj in root.findall(".//object[@class='EventFolder']"):
            oid = obj.attrib.get("id", "").strip("{}")
            name_el = obj.find("./property[@name='name']/value")
            name = name_el.text if name_el is not None and name_el.text else ""
            parent = None
            for rel in obj.findall("./relationship[@name='folder']/destination"):
                if rel.text:
                    m = guid_re.search(rel.text)
                    if m:
                        parent = m.group(1)
            if oid:
                out[oid] = (name, parent)
    return out


def _folder_path(guid: str, folders: dict[str, tuple[str, str | None]]) -> list[str]:
    parts: list[str] = []
    cur: str | None = guid
    seen: set[str] = set()
    while cur and cur not in seen:
        seen.add(cur)
        name, parent = folders.get(cur, ("", None))
        if name:
            parts.append(name)
        cur = parent
    parts.reverse()
    return parts


def iter_fmod_music_event_specs() -> list[tuple[str, str, str, list[str]]]:
    """Return (event_path, event_name, event_guid, audio_stems) for every Music-bank FMOD event."""
    folders = _parse_folders()
    audio_files = _parse_audio_files()
    events: list[tuple[str, str, str, list[str]]] = []
    event_dir = FMOD_META / "Event"
    if not event_dir.is_dir():
        return events
    guid_re = re.compile(r"\{([0-9a-f-]{36})\}")
    for path in event_dir.glob("*.xml"):
        tree = ET.parse(path)
        root = tree.getroot()
        event_obj = root.find(".//object[@class='Event']")
        if event_obj is None:
            continue
        in_music_bank = False
        for rel in event_obj.findall("./relationship[@name='banks']/destination"):
            if rel.text and MUSIC_BANK_GUID in rel.text:
                in_music_bank = True
                break
        if not in_music_bank:
            continue
        eguid = event_obj.attrib.get("id", "").strip("{}")
        name_el = event_obj.find("./property[@name='name']/value")
        ename = name_el.text if name_el is not None and name_el.text else ""
        folder_guid = None
        for rel in event_obj.findall("./relationship[@name='folder']/destination"):
            if rel.text:
                m = guid_re.search(rel.text)
                if m:
                    folder_guid = m.group(1)
        if not folder_guid or not ename or not eguid:
            continue
        fparts = _folder_path(folder_guid, folders)
        if not fparts or fparts[0] != "Music":
            continue
        tail = fparts[1:] + [ename]
        event_path = "event:/Music/" + "/".join(tail)
        stems: list[str] = []
        for rel in root.findall(".//relationship[@name='audioFile']/destination"):
            if not rel.text:
                continue
            m = guid_re.search(rel.text)
            if m and m.group(1) in audio_files:
                stem = Path(audio_files[m.group(1)]).stem
                if stem and stem not in stems:
                    stems.append(stem)
        events.append((event_path, ename, eguid, stems))
    events.sort(key=lambda item: item[0])
    return events


def iter_fmod_music_events() -> list[tuple[str, str]]:
    """Return (event_path, event_name) for every FMOD event assigned to the Music bank."""
    return [(path, ename) for path, ename, _, _ in iter_fmod_music_event_specs()]


def fmod_ogg_stem_categories() -> dict[str, str]:
    """Uppercase musicinfo stem -> FMOD Assets subfolder (Interior, City, …)."""
    cats: dict[str, str] = {}
    if not FMOD_MUSIC_ASSETS.is_dir():
        return cats
    for ogg in sorted(FMOD_MUSIC_ASSETS.rglob("*.ogg"), key=lambda p: p.as_posix()):
        cats[ogg.stem.upper()] = ogg.parent.name
    return cats


def guess_ogg_category(track: str) -> str:
    track = (track or "").strip()
    if not track:
        return "Interior"
    upper = track.upper()
    # Same stem can exist under multiple FMOD Asset folders (e.g. Interior/s04_f.ogg and
    # Special/s04_f.ogg). Musicinfo uses the Special cut for these — resolve before the
    # scanned map so rglob order cannot flip CI vs local.
    if upper in {"S04_F", "S13_F"}:
        return "Special"
    if upper == "INTRO":
        return "Login"
    if upper.startswith("NT_"):
        return "City"
    if upper.startswith("CT_"):
        return "Login"
    cats = fmod_ogg_stem_categories()
    if upper in cats:
        return cats[upper]
    return "Interior"


def conventional_event_path(track: str) -> str:
    """Event path for a musicinfo track name before FMOD folders exist for Interior/City."""
    stem = (track or "").strip()
    lower = stem.lower()
    upper = stem.upper()
    if upper.startswith("NT_") or upper.startswith("CT_") or upper == "INTRO":
        return "event:/Music/l2_lobby/" + lower
    cat = guess_ogg_category(track)
    return f"event:/Music/{cat}/{lower}"


def musicinfo_unique_tracks() -> set[str]:
    tracks: set[str] = set()
    with MUSICINFO_TSV.open(encoding="utf-8") as f:
        for row in csv.DictReader(f, delimiter="\t"):
            t = (row.get("track") or "").strip()
            if t:
                tracks.add(t)
    return tracks


def music_volume_music_ids() -> set[int]:
    import gzip
    import json

    with gzip.open(MUSIC_VOLUMES_GZ, "rt", encoding="utf-8") as f:
        data = json.load(f)
    ids: set[int] = set()
    for v in data.get("volumes") or []:
        ids.add(int(v["musicId"]))
        night = int(v.get("nightMusicId") or 0)
        if night:
            ids.add(night)
    return ids


def musicinfo_ids() -> set[int]:
    ids: set[int] = set()
    with MUSICINFO_TSV.open(encoding="utf-8") as f:
        for row in csv.DictReader(f, delimiter="\t"):
            try:
                ids.add(int(row["id"]))
            except (KeyError, ValueError):
                continue
    return ids


def music_volume_track_names() -> set[str]:
    ids = music_volume_music_ids()
    tracks: set[str] = set()
    with MUSICINFO_TSV.open(encoding="utf-8") as f:
        for row in csv.DictReader(f, delimiter="\t"):
            try:
                mid = int(row["id"])
            except (KeyError, ValueError):
                continue
            if mid in ids:
                t = (row.get("track") or "").strip()
                if t:
                    tracks.add(t)
    return tracks
