"""Resolve effect prefab resource paths when multiple copies share an asset key.

Duplicate prefab stems under Resources/Data/Effects are common (late-chronicle reimports,
viz_* aliases, shared emitters). The Interlude-backed copy is identified from the sibling
``.uc`` dump (``// Reference:`` lines citing ``lineageeffect.``), then narrowed with
``interlude_vfx_manifest.json`` and skill-effect-placement folder stems. When candidates
remain ambiguous, ``choose_prefab_resource_path`` raises ``EffectPrefabResolveError``.
"""
from __future__ import annotations

import json
import os
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
EFFECTS = ROOT / "l2-unity" / "Assets" / "Resources" / "Data" / "Effects"
RESOURCES = ROOT / "l2-unity" / "Assets" / "Resources"
MANIFEST_PATH = ROOT / "l2-unity" / "Assets" / "Editor" / "L2EffectGenerator" / "Data" / "interlude_vfx_manifest.json"
PLACEMENT_PATH = ROOT / "l2-unity" / "docs" / "interlude-ref" / "skills" / "skill-effect-placement.tsv"
CANONICAL_PATH = ROOT / "l2-unity" / "docs" / "interlude-ref" / "skills" / "effect-prefab-canonical.tsv"

_REFERENCE_RE = re.compile(r"Reference:\s*\w+'lineageeffect\.([^']+)'", re.I)


class EffectPrefabResolveError(RuntimeError):
    def __init__(self, asset_key: str, candidates: list[str], reason: str) -> None:
        self.asset_key = asset_key
        self.candidates = candidates
        self.reason = reason
        super().__init__(f"effect prefab {asset_key!r}: {reason}; candidates={candidates}")


def effect_stem(effect_class: str) -> str:
    lowered = effect_class.lower()
    for suffix in ("_ca", "_ta", "_fl", "_cs", "_ra", "_pr", "_fo"):
        if lowered.endswith(suffix):
            return lowered[: -len(suffix)]
    return lowered


def _load_manifest_folders() -> dict[str, set[str]]:
    data = json.loads(MANIFEST_PATH.read_text(encoding="utf-8"))
    out: dict[str, set[str]] = {}
    for entry in data.get("entries", []):
        folder = str(entry.get("folderName", "")).strip().lower()
        if not folder:
            continue
        for cls in entry.get("effectClasses", []):
            out.setdefault(str(cls).lower(), set()).add(folder)
    return out


def _load_placement_folders() -> dict[str, set[str]]:
    out: dict[str, set[str]] = {}
    lines = PLACEMENT_PATH.read_text(encoding="utf-8").splitlines()
    if not lines:
        return out
    header = lines[0].split("\t")
    visual_idx = header.index("visual_key")
    effect_idx = header.index("effect_class")
    for line in lines[1:]:
        if not line.strip():
            continue
        fields = line.split("\t")
        visual_key = fields[visual_idx].strip().lower()
        effect_class = fields[effect_idx].strip().lower()
        if not visual_key or not effect_class:
            continue
        visual_id = visual_key.split(".")[-1]
        for folder in (f"{effect_stem(effect_class)}_v{visual_id}", f"viz_{visual_id}"):
            if (EFFECTS / folder).is_dir():
                out.setdefault(effect_class, set()).add(folder.lower())
    return out


def _load_canonical_overrides() -> dict[str, str]:
    if not CANONICAL_PATH.is_file():
        return {}
    rows: dict[str, str] = {}
    lines = CANONICAL_PATH.read_text(encoding="utf-8").splitlines()
    if not lines:
        return rows
    header = lines[0].split("\t")
    try:
        key_idx = header.index("asset_key")
        path_idx = header.index("resources_path")
    except ValueError as exc:
        raise EffectPrefabResolveError("", [], f"{CANONICAL_PATH.name} header must include asset_key and resources_path") from exc
    for line in lines[1:]:
        stripped = line.strip()
        if not stripped or stripped.startswith("#"):
            continue
        fields = line.split("\t")
        if len(fields) <= max(key_idx, path_idx):
            continue
        key = fields[key_idx].strip().lower()
        path = fields[path_idx].strip()
        if key and path:
            rows[key] = path
    return rows


_MANIFEST_FOLDERS: dict[str, set[str]] | None = None
_PLACEMENT_FOLDERS: dict[str, set[str]] | None = None
_CANONICAL: dict[str, str] | None = None


def _manifest_folders() -> dict[str, set[str]]:
    global _MANIFEST_FOLDERS
    if _MANIFEST_FOLDERS is None:
        _MANIFEST_FOLDERS = _load_manifest_folders()
    return _MANIFEST_FOLDERS


def _placement_folders() -> dict[str, set[str]]:
    global _PLACEMENT_FOLDERS
    if _PLACEMENT_FOLDERS is None:
        _PLACEMENT_FOLDERS = _load_placement_folders()
    return _PLACEMENT_FOLDERS


def _canonical() -> dict[str, str]:
    global _CANONICAL
    if _CANONICAL is None:
        _CANONICAL = _load_canonical_overrides()
    return _CANONICAL


def folder_name_from_resources_path(resources_path: str) -> str:
    parts = Path(resources_path).parts
    if len(parts) < 3:
        return ""
    return parts[2].lower()


def find_uc_for_resources_path(resources_path: str) -> Path | None:
    base = RESOURCES / resources_path
    candidates = [
        base.parent.parent / f"{base.name}.uc",
        base.parent / f"{base.name}.uc",
        base.with_suffix(".uc"),
    ]
    for path in candidates:
        if path.is_file():
            return path
    return None


def is_interlude_uc_text(text: str) -> bool:
    return "// Reference:" in text and "lineageeffect" in text.lower()


def lineageeffect_refs(text: str) -> set[str]:
    return {match.group(1).lower() for match in _REFERENCE_RE.finditer(text)}


def is_primary_interlude_class(asset_key: str, refs: set[str]) -> bool:
    lowered = asset_key.lower()
    for ref in refs:
        if ".dec." in ref:
            continue
        if ref.split(".")[0] == lowered:
            return True
    return False


def read_interlude_uc_bytes(resources_path: str) -> bytes | None:
    uc = find_uc_for_resources_path(resources_path)
    if uc is None:
        return None
    data = uc.read_bytes()
    text = data.decode("utf-8", errors="replace")
    if not is_interlude_uc_text(text):
        return None
    return data


def choose_prefab_resource_path(asset_key: str, resource_paths: list[str]) -> str:
    """Pick the Interlude-backed Resources path for a prefab stem (no .prefab suffix)."""
    key = (asset_key or "").strip().lower()
    paths = sorted({path.strip() for path in resource_paths if path and path.strip()})
    if not paths:
        raise EffectPrefabResolveError(key, paths, "no candidate paths")
    if len(paths) == 1:
        return paths[0]

    override = _canonical().get(key)
    if override is not None:
        if override not in paths:
            raise EffectPrefabResolveError(key, paths, f"canonical override {override!r} not in scanned prefabs")
        return override

    interlude: list[tuple[str, set[str]]] = []
    for path in paths:
        uc = find_uc_for_resources_path(path)
        if uc is None:
            continue
        text = uc.read_text(encoding="utf-8", errors="replace")
        if not is_interlude_uc_text(text):
            continue
        interlude.append((path, lineageeffect_refs(text)))

    if not interlude:
        raise EffectPrefabResolveError(key, paths, "no Interlude .uc (missing // Reference: lineageeffect) among duplicates")

    primary = [path for path, refs in interlude if is_primary_interlude_class(key, refs)]
    pool = primary or [path for path, _ in interlude]

    preferred = set(_manifest_folders().get(key, set())) | set(_placement_folders().get(key, set()))
    if preferred:
        narrowed = [path for path in pool if folder_name_from_resources_path(path) in preferred]
        if narrowed:
            pool = narrowed

    by_uc_bytes: dict[bytes, list[str]] = {}
    for path in pool:
        payload = read_interlude_uc_bytes(path)
        if payload is None:
            raise EffectPrefabResolveError(key, paths, f"missing Interlude .uc for pooled path {path!r}")
        by_uc_bytes.setdefault(payload, []).append(path)

    if len(by_uc_bytes) == 1:
        return min(next(iter(by_uc_bytes.values())), key=lambda p: (len(p), p))

    summaries = []
    for payload, group in sorted(by_uc_bytes.items(), key=lambda item: item[1][0]):
        summaries.append(f"{folder_name_from_resources_path(group[0])}({len(payload)} bytes, {len(group)} path(s))")
    raise EffectPrefabResolveError(
        key,
        paths,
        f"{len(by_uc_bytes)} distinct Interlude .uc payloads after filters ({'; '.join(summaries)}); "
        "pin resources_path in effect-prefab-canonical.tsv",
    )


def scan_prefab_paths() -> dict[str, list[str]]:
    by_key: dict[str, list[str]] = {}
    for dirpath, _, files in os.walk(EFFECTS):
        for name in files:
            if not name.endswith(".prefab"):
                continue
            key = name[: -len(".prefab")].lower()
            rel = (Path(dirpath) / name).relative_to(RESOURCES).as_posix()[: -len(".prefab")]
            by_key.setdefault(key, []).append(rel)
    return by_key


def build_effect_prefab_index() -> dict[str, str]:
    scanned = scan_prefab_paths()
    index: dict[str, str] = {}
    for key in sorted(scanned):
        index[key] = choose_prefab_resource_path(key, scanned[key])
    return index


def legacy_shortest_path(resource_paths: list[str]) -> str:
    best: str | None = None
    for path in resource_paths:
        if best is None or len(path) < len(best) or (len(path) == len(best) and path < best):
            best = path
    if best is None:
        raise EffectPrefabResolveError("", resource_paths, "no paths")
    return best