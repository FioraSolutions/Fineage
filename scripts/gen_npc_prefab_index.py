#!/usr/bin/env python3
"""Generate StreamingAssets NPC prefab path index (string keys only)."""
from __future__ import annotations

import json
import os
import re
import sys

REPO = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
RES = os.path.join(REPO, "l2-unity/Assets/Resources/")
META = os.path.join(REPO, "l2-unity/Assets/StreamingAssets/Data/Meta/")
FOLDERS_TSV = os.path.join(META, "ImportedMeshFolders.tsv")
NPCGRP_RUNTIME = os.path.join(META, "Npcgrp.txt")
NPCGRP_TSV = os.path.join(REPO, "l2-unity/docs/interlude-ref/dats/npcgrp.tsv")
ANIM_TWEEN_PATH = os.path.join(META, "AnimTween.txt")
OUT_JSON = os.path.join(META, "NpcPrefabIndex.json")
MISSING_ALLOWLIST = os.path.join(META, "NpcPrefabIndex.missingMeshes.allowlist.json")
MONSTER_META = os.path.join(REPO, "l2-unity/Assets/Scripts/Game/Entity/MonsterEntity.cs.meta")
NPC_META = os.path.join(REPO, "l2-unity/Assets/Scripts/Game/Entity/NpcEntity.cs.meta")

ANIM_ROOT = "Data/Animations/"
STATIC_ROOT = "Data/StaticMeshes/"
MESHLESS = {"none"}
MODEL_EXTS = frozenset({".fbx", ".obj", ".dae", ".blend", ".glb", ".gltf"})
_COLLISIONS: list[str] = []

CLASSIC_MESH_RE = re.compile(
    r"mesh_name=\{\[\s*([^\]]+?)\s*\]\}|mesh_name=\[([^\]]+)\]"
)


class AmbiguousAssetFolderError(RuntimeError):
    def __init__(self, parent_disk: str, asset: str, matches: list[str]) -> None:
        self.parent_disk = parent_disk
        self.asset = asset
        self.matches = matches
        super().__init__(
            "ambiguous asset folder for %r under %s: %s"
            % (asset, parent_disk, ", ".join(matches))
        )


def read_guid(meta_path: str) -> str:
    with open(meta_path, encoding="utf-8") as f:
        for line in f:
            if line.startswith("guid: "):
                return line.split(":", 1)[1].strip()
    raise SystemExit("no guid in " + meta_path)


MONSTER_GUID = read_guid(MONSTER_META)
NPC_GUID = read_guid(NPC_META)


def load_folder_map():
    by_package: dict[str, list[tuple[str, str]]] = {}
    with open(FOLDERS_TSV, encoding="utf-8") as f:
        f.readline()
        for line in f:
            line = line.strip()
            if not line:
                continue
            cols = line.split("\t")
            if len(cols) < 2:
                continue
            ukx, folder = cols[0], cols[1]
            root = cols[2] if len(cols) >= 3 else "Animations"
            res_root = ANIM_ROOT if root.lower() == "animations" else STATIC_ROOT
            by_package.setdefault(ukx.lower(), []).append((folder, res_root))
    return by_package


def meshes_from_npcgrp_tsv() -> set[str]:
    meshes: set[str] = set()
    with open(NPCGRP_TSV, encoding="utf-8") as f:
        f.readline()
        for line in f:
            if not line.strip():
                continue
            cols = line.split("\t")
            if len(cols) < 3:
                continue
            mesh = cols[2].strip()
            if mesh and mesh.lower() not in MESHLESS:
                meshes.add(mesh)
    return meshes


def meshes_from_npcgrp_runtime() -> set[str]:
    meshes: set[str] = set()
    with open(NPCGRP_RUNTIME, encoding="utf-8") as f:
        for line in f:
            match = CLASSIC_MESH_RE.search(line)
            if not match:
                continue
            full = (match.group(1) or match.group(2)).strip()
            if full and full.lower() not in MESHLESS:
                meshes.add(full)
    return meshes


def npcgrp_meshes() -> set[str]:
    """Union of runtime Npcgrp.txt and Interlude npcgrp.tsv (pending-import meshes included)."""
    return meshes_from_npcgrp_runtime() | meshes_from_npcgrp_tsv()


def resources_rel_from_abs(abs_path: str) -> str:
    rel = os.path.relpath(abs_path, RES).replace("\\", "/")
    if rel.endswith(".prefab"):
        rel = rel[: -len(".prefab")]
    return rel


def prefab_has_model_collision(abs_prefab_path: str) -> bool:
    folder = os.path.dirname(abs_prefab_path)
    if not os.path.isdir(folder):
        return False
    stem = os.path.splitext(os.path.basename(abs_prefab_path))[0]
    hit = False
    for name in os.listdir(folder):
        path = os.path.join(folder, name)
        if not os.path.isfile(path):
            continue
        other_stem, ext = os.path.splitext(name)
        if other_stem.lower() != stem.lower():
            continue
        if ext.lower() in MODEL_EXTS:
            msg = "prefab/model collision: %s beside %s" % (path, abs_prefab_path)
            if msg not in _COLLISIONS:
                _COLLISIONS.append(msg)
            hit = True
    return hit


NPC_PREFAB_SUFFIX = "_npc"


def prefab_name_matches(text: str, asset_name: str, file_stem: str) -> bool:
    lower_stem = file_stem.lower()
    lower_asset = asset_name.lower()
    if lower_stem == lower_asset or lower_stem == lower_asset + NPC_PREFAB_SUFFIX:
        return True
    return (
        ("m_Name: " + asset_name) in text
        or ('m_Name: "' + asset_name + '"') in text
    )


def score_prefab_file(abs_prefab_path: str, asset_name: str) -> int:
    try:
        with open(abs_prefab_path, encoding="utf-8", errors="replace") as f:
            text = f.read()
    except OSError:
        return -1
    file_stem = os.path.splitext(os.path.basename(abs_prefab_path))[0]
    if not prefab_name_matches(text, asset_name, file_stem):
        return -1
    score = text.count("--- !u!114")
    if "--- !u!143" in text or "CharacterController:" in text:
        score += 20
    if "m_Name: click_area" in text:
        score += 10
    if MONSTER_GUID in text:
        score += 100
    if NPC_GUID in text:
        score += 100
    return score


def iter_prefabs_under(folder_rel: str) -> list[str]:
    disk = os.path.join(RES, folder_rel)
    if not os.path.isdir(disk):
        return []
    found: list[str] = []
    for root, dirs, files in os.walk(disk):
        dirs.sort()
        for name in sorted(files):
            if not name.endswith(".prefab"):
                continue
            found.append(os.path.join(root, name))
    return found


def find_asset_subdirectory_name(
    parent_disk: str, asset: str, listdir=os.listdir
) -> str | None:
    """Return on-disk folder basename for npcgrp asset stem, case-insensitively."""
    if not os.path.isdir(parent_disk):
        return None
    matches: list[str] = []
    for name in listdir(parent_disk):
        path = os.path.join(parent_disk, name)
        if not os.path.isdir(path):
            continue
        if name.lower() == asset.lower():
            matches.append(name)
    if not matches:
        return None
    if len(matches) > 1:
        raise AmbiguousAssetFolderError(parent_disk, asset, sorted(matches))
    return matches[0]


def index_of_mesh_lod_suffix(stem: str) -> int:
    for i in range(len(stem) - 2):
        if stem[i] != "_":
            continue
        if stem[i + 1] not in ("m", "M"):
            continue
        if stem[i + 2].isdigit():
            return i
    return -1


def derive_mesh_anim_key(mesh_stem: str) -> str:
    stem = mesh_stem
    lod = index_of_mesh_lod_suffix(stem)
    if lod > 0:
        stem = stem[:lod]
    return stem + "_anim"


def load_anim_tween_mesh_to_package() -> dict[str, str]:
    """Map MeshAnimation key (lowercase) to AnimTween ukx package folder (LineageNPCs4, …)."""
    mapping: dict[str, str] = {}
    if not os.path.isfile(ANIM_TWEEN_PATH):
        return mapping
    with open(ANIM_TWEEN_PATH, encoding="utf-8") as f:
        for line in f:
            line = line.strip()
            if not line:
                continue
            cols = line.split("\t")
            if len(cols) < 2:
                continue
            pkg, mesh_anim = cols[0].strip(), cols[1].strip()
            if not pkg or not mesh_anim:
                continue
            key = mesh_anim.lower()
            prev = mapping.get(key)
            if prev is None:
                mapping[key] = pkg
            elif prev != pkg:
                # Classic C6 re-exports: prefer numbered successor (LineageNPCs4 over LineageNPCs).
                prev_tail = prev.rstrip("0123456789")
                pkg_tail = pkg.rstrip("0123456789")
                if prev_tail.lower() == pkg_tail.lower() and pkg > prev:
                    mapping[key] = pkg
    return mapping


def prefab_path_matches_anim_package(resources_path: str, anim_package: str | None) -> bool:
    if not anim_package:
        return False
    needle = (ANIM_ROOT + anim_package + "/").lower()
    return needle in resources_path.replace("\\", "/").lower()


def score_prefab_resources_path(resources_path: str, asset: str) -> int:
    abs_path = os.path.join(RES, resources_path + ".prefab")
    if not os.path.isfile(abs_path):
        return -1
    return score_prefab_file(abs_path, asset)


def best_in_folder(folder_rel: str, asset: str) -> tuple[str | None, bool]:
    best_path: str | None = None
    best_score = -1
    colliding_path: str | None = None
    colliding_score = -1
    npc_direct = os.path.join(RES, folder_rel, asset + NPC_PREFAB_SUFFIX + ".prefab")
    if os.path.isfile(npc_direct):
        sc = score_prefab_file(npc_direct, asset)
        if sc >= 0:
            path = folder_rel + "/" + asset + NPC_PREFAB_SUFFIX
            if prefab_has_model_collision(npc_direct):
                if sc > colliding_score:
                    colliding_score = sc
                    colliding_path = path
            else:
                return path, False
    for abs_path in iter_prefabs_under(folder_rel):
        sc = score_prefab_file(abs_path, asset)
        if sc < 0:
            continue
        resources_path = resources_rel_from_abs(abs_path)
        if prefab_has_model_collision(abs_path):
            if sc > colliding_score:
                colliding_score = sc
                colliding_path = resources_path
            continue
        if sc <= best_score:
            continue
        best_score = sc
        best_path = resources_path
    if best_path is not None:
        return best_path, False
    direct = os.path.join(RES, folder_rel, asset + ".prefab")
    if os.path.isfile(direct):
        sc = score_prefab_file(direct, asset)
        if sc >= 0:
            resources_path = folder_rel + "/" + asset
            if prefab_has_model_collision(direct):
                if sc > colliding_score:
                    colliding_score = sc
                    colliding_path = resources_path
            else:
                return resources_path, False
    if colliding_path is not None:
        return colliding_path, True
    return None, False


def resolve_mesh(
    mesh: str,
    by_package: dict[str, list[tuple[str, str]]],
    anim_mesh_to_package: dict[str, str] | None = None,
) -> tuple[str | None, bool]:
    dot = mesh.find(".")
    if dot <= 0:
        return None, False
    package, asset = mesh[:dot], mesh[dot + 1 :]
    entries = by_package.get(package.lower())
    if not entries:
        return None, False
    if anim_mesh_to_package is None:
        anim_mesh_to_package = load_anim_tween_mesh_to_package()
    anim_package = anim_mesh_to_package.get(derive_mesh_anim_key(asset).lower())
    candidates: list[tuple[str, int, bool]] = []
    for folder, res_root in entries:
        parent_disk = os.path.join(RES, res_root + folder)
        sub = find_asset_subdirectory_name(parent_disk, asset)
        subdirs: list[str] = []
        if sub is not None:
            subdirs.append(res_root + folder + "/" + sub)
        subdirs.append(res_root + folder)
        for folder_rel in subdirs:
            hit, collision = best_in_folder(folder_rel, asset)
            if hit is None:
                continue
            score = score_prefab_resources_path(hit, asset)
            if score < 0:
                continue
            if prefab_path_matches_anim_package(hit, anim_package):
                score += 100_000
            candidates.append((hit, score, collision))
    if not candidates:
        return None, False
    best_path, _, collision = max(candidates, key=lambda row: (row[1], row[0]))
    return best_path, collision


def build_index():
    by_package = load_folder_map()
    anim_mesh_to_package = load_anim_tween_mesh_to_package()
    meshes = npcgrp_meshes()
    entries: dict[str, str] = {}
    missing_unmapped: list[str] = []
    missing_no_prefab: list[str] = []
    prefab_model_collisions: list[str] = []
    for mesh in sorted(meshes, key=str.lower):
        dot = mesh.find(".")
        if dot <= 0:
            missing_unmapped.append(mesh)
            continue
        package = mesh[:dot]
        if package.lower() not in by_package:
            missing_unmapped.append(mesh)
            continue
        path, collision = resolve_mesh(mesh, by_package, anim_mesh_to_package)
        if path is None:
            missing_no_prefab.append(mesh)
            continue
        entries[mesh] = path
        if collision:
            prefab_model_collisions.append(mesh)
    fail_collisions = "--fail-on-collision" in sys.argv or "--check" in sys.argv
    if fail_collisions and prefab_model_collisions:
        print(
            "ERROR: %d indexed meshes have same-stem model files beside their prefab; "
            "rename colliding prefabs to <stem>_npc.prefab or move model files out of Resources. Meshes:"
            % len(prefab_model_collisions),
            file=sys.stderr,
        )
        for mesh in prefab_model_collisions[:20]:
            print("  " + mesh, file=sys.stderr)
        if len(prefab_model_collisions) > 20:
            print("  ... and %d more" % (len(prefab_model_collisions) - 20), file=sys.stderr)
        sys.exit(1)
    entry_rows = [{"mesh": mesh, "path": entries[mesh]} for mesh in sorted(entries, key=str.lower)]
    return {
        "version": 1,
        "generator": "scripts/gen_npc_prefab_index.py",
        "entries": entry_rows,
        "missingUnmappedPackage": missing_unmapped,
        "missingNoPrefab": missing_no_prefab,
        "prefabModelCollisions": prefab_model_collisions,
    }


def load_missing_allowlist() -> list[str]:
    with open(MISSING_ALLOWLIST, encoding="utf-8") as f:
        data = json.load(f)
    meshes = data.get("meshes")
    if not isinstance(meshes, list):
        raise SystemExit("invalid missing allowlist: missing meshes array")
    return meshes


def write_missing_allowlist(meshes: list[str]) -> None:
    payload = {
        "version": 1,
        "generator": "scripts/gen_npc_prefab_index.py",
        "meshes": sorted(meshes, key=str.lower),
    }
    with open(MISSING_ALLOWLIST, "w", encoding="utf-8") as f:
        json.dump(payload, f, indent=2, sort_keys=True)
        f.write("\n")


def check_missing_allowlist(built: dict) -> None:
    if not os.path.isfile(MISSING_ALLOWLIST):
        print("NpcPrefabIndex.missingMeshes.allowlist.json is missing; run scripts/gen_npc_prefab_index.py")
        sys.exit(1)
    allowed = load_missing_allowlist()
    built_missing = built["missingNoPrefab"]
    if allowed != built_missing:
        print(
            "NpcPrefabIndex missingNoPrefab (%d) does not match allowlist (%d)"
            % (len(built_missing), len(allowed))
        )
        only_built = sorted(set(built_missing) - set(allowed), key=str.lower)
        only_allowed = sorted(set(allowed) - set(built_missing), key=str.lower)
        if only_built:
            print("  in index missingNoPrefab but not allowlisted:", only_built[:10])
        if only_allowed:
            print("  allowlisted but not in index missingNoPrefab:", only_allowed[:10])
        sys.exit(1)
    by_package = load_folder_map()
    anim_mesh_to_package = load_anim_tween_mesh_to_package()
    for mesh in allowed:
        path, _ = resolve_mesh(mesh, by_package, anim_mesh_to_package)
        if path is not None:
            print(
                "allowlisted missing mesh now resolves to a prefab; shrink allowlist and regenerate: "
                + mesh
            )
            sys.exit(1)


def check_resolvable_gaps(built: dict) -> None:
    by_package = load_folder_map()
    anim_mesh_to_package = load_anim_tween_mesh_to_package()
    entries = {row["mesh"]: row["path"] for row in built["entries"]}
    gaps: list[str] = []
    for mesh in sorted(npcgrp_meshes(), key=str.lower):
        if mesh in entries:
            continue
        path, _ = resolve_mesh(mesh, by_package, anim_mesh_to_package)
        if path is not None:
            gaps.append(mesh)
    if gaps:
        print(
            "ERROR: %d npcgrp meshes resolve to a prefab on disk but are absent from entries:"
            % len(gaps),
            file=sys.stderr,
        )
        for mesh in gaps[:20]:
            print("  " + mesh, file=sys.stderr)
        if len(gaps) > 20:
            print("  ... and %d more" % (len(gaps) - 20), file=sys.stderr)
        sys.exit(1)


def main():
    global _COLLISIONS
    _COLLISIONS = []
    check = "--check" in sys.argv
    built = build_index()
    serialized = json.dumps(built, indent=2, sort_keys=True) + "\n"
    if check:
        try:
            with open(OUT_JSON, encoding="utf-8") as f:
                current = f.read()
        except OSError:
            print("NpcPrefabIndex.json is missing; run scripts/gen_npc_prefab_index.py")
            sys.exit(1)
        if current != serialized:
            print("NpcPrefabIndex.json is stale; run scripts/gen_npc_prefab_index.py")
            sys.exit(1)
        check_missing_allowlist(built)
        if "--fail-on-resolvable-gap" in sys.argv:
            check_resolvable_gaps(built)
        return
    os.makedirs(os.path.dirname(OUT_JSON), exist_ok=True)
    with open(OUT_JSON, "w", encoding="utf-8") as f:
        f.write(serialized)
    write_missing_allowlist(built["missingNoPrefab"])
    print(
        "Wrote %s (%d entries, %d unmapped, %d no prefab, %d indexed collision stems, %d collision files)"
        % (
            OUT_JSON,
            len(built["entries"]),
            len(built["missingUnmappedPackage"]),
            len(built["missingNoPrefab"]),
            len(built["prefabModelCollisions"]),
            len(_COLLISIONS),
        )
    )


if __name__ == "__main__":
    main()