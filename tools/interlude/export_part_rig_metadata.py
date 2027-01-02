#!/usr/bin/env python3
"""Generate import-time character part rig metadata from original Interlude .psk + .uc exports.

Outputs a compact JSON file loaded by Fineage's PartRigMetadata catalog (schemaVersion = 2):
  - Per-part rig class: SharedBodySkeleton vs IndependentAttachedSkeleton
  - Explicit attachmentTarget (None | Head | Pelvis | RightHand | LeftHand | ExplicitSocket) + attachParentBone
  - rootWeightedToHead: true for _f/_ah/_bh parts whose .psk RAWWEIGHTS are >95% on Bip01
  - attachPos / attachRot (inv(bodyAttachBoneBind) * chainRootBind) for independent chains
  - LineageAccessory headgear / hat meshes (`*_m###_a`, no Bip01* bones) → IndependentAttachedSkeleton on Bip01_head
  - Full .uc transform metadata: origin [x, y, z], rotOrigin [pitch, yaw, roll], meshScale [x, y, z]
  - rebases: per-bone bind-space deltas for posed-ref-skeleton parts whose vertices remain in
    canonical body space (e.g. MDarkElf_m000_u), computed against the race's canonical m001_u skeleton.
"""
from __future__ import annotations

import argparse
import json
import math
import os
import re
import struct
import subprocess
import tempfile
from pathlib import Path

SCHEMA_VERSION = 2
# Blender PSK addon bScaleDown=True divides UU by 52.631578947... (1/0.019)
UU_TO_METERS = 0.019


def norm_bone(name: str) -> str:
    return name.replace(" ", "_").lower()


def qnorm(q: tuple[float, float, float, float], ctx: str) -> tuple[float, float, float, float]:
    mag = math.sqrt(q[0] * q[0] + q[1] * q[1] + q[2] * q[2] + q[3] * q[3])
    if not math.isfinite(mag) or abs(mag - 1.0) > 1e-2:
        raise ValueError(f"Non-unit quaternion in {ctx}: {q} (mag={mag:.6f})")
    return (q[0] / mag, q[1] / mag, q[2] / mag, q[3] / mag)


def qmul(a: tuple[float, float, float, float], b: tuple[float, float, float, float]) -> tuple[float, float, float, float]:
    ax, ay, az, aw = a
    bx, by, bz, bw = b
    return (
        aw * bx + ax * bw + ay * bz - az * by,
        aw * by - ax * bz + ay * bw + az * bx,
        aw * bz + ax * by - ay * bx + az * bw,
        aw * bw - ax * bx - ay * by - az * bz,
    )


def qconj(q: tuple[float, float, float, float]) -> tuple[float, float, float, float]:
    return (-q[0], -q[1], -q[2], q[3])


def qrot(q: tuple[float, float, float, float], v: tuple[float, float, float]) -> tuple[float, float, float]:
    t = qmul(q, (v[0], v[1], v[2], 0.0))
    r = qmul(t, qconj(q))
    return (r[0], r[1], r[2])


def inv_pq(pq: tuple[tuple[float, float, float], tuple[float, float, float, float]]):
    p, q = pq
    iq = qconj(q)
    ip = qrot(iq, (-p[0], -p[1], -p[2]))
    return (ip, iq)


def mul_pq(a, b):
    ap, aq = a
    bp, bq = b
    rp = qrot(aq, bp)
    return ((ap[0] + rp[0], ap[1] + rp[1], ap[2] + rp[2]), qmul(aq, bq))


def read_psk(path: Path):
    d = path.read_bytes()
    off = 0
    chunks = {}
    while off < len(d):
        cid = d[off : off + 20].split(b"\x00")[0].decode("ascii", errors="replace")
        _, ds, dc = struct.unpack_from("<iii", d, off + 20)
        off += 32
        chunks[cid] = (ds, dc, d[off : off + ds * dc])
        off += ds * dc

    if "REFSKELT" not in chunks or "PNTS0000" not in chunks:
        raise ValueError(f"{path}: missing required REFSKELT or PNTS0000 chunk")

    ds, dc, b = chunks["REFSKELT"]
    bones = []
    for i in range(dc):
        o = i * ds
        name = b[o : o + 64].split(b"\x00")[0].decode("ascii", errors="replace")
        _, _, parent = struct.unpack_from("<iii", b, o + 64)
        q = qnorm(struct.unpack_from("<ffff", b, o + 76), f"{path.name}:{name}")
        pos = struct.unpack_from("<fff", b, o + 92)
        bones.append({"name": name, "parent": parent, "q": q, "pos": pos})

    ds, dc, pts = chunks["PNTS0000"]
    points = [struct.unpack_from("<fff", pts, i * ds) for i in range(dc)]

    ds, dc, w = chunks.get("RAWWEIGHTS", (0, 0, b""))
    weights = [struct.unpack_from("<fii", w, i * ds) for i in range(dc)]
    return bones, points, weights


def validate_hierarchy(bones, ctx: str, require_unique_root_zero: bool = False) -> None:
    n = len(bones)
    if n == 0:
        raise ValueError(f"{ctx}: empty REFSKELT")

    roots = []
    for i, b in enumerate(bones):
        par = b["parent"]
        if i == 0:
            if par not in (-1, 0):
                raise ValueError(f"{ctx}: bone[0] ({b['name']}) has invalid parent index {par}")
            roots.append(0)
            continue

        if par < -1 or par >= n:
            raise ValueError(f"{ctx}: bone[{i}] ({b['name']}) parent index {par} out of bounds [0..{n - 1}]")
        if par == -1 or par == i:
            roots.append(i)

        # Acyclicity check
        seen = {i}
        cur = par
        while cur >= 0 and cur != 0 and cur != bones[cur]["parent"]:
            if cur in seen:
                raise ValueError(f"{ctx}: cycle detected in bone hierarchy at bone[{i}] ({b['name']})")
            seen.add(cur)
            cur = bones[cur]["parent"]

    if require_unique_root_zero and roots != [0]:
        raise ValueError(f"{ctx}: independent skeleton must have unique root at index 0, got roots={roots}")


def psk_world(bones, ctx: str = "psk"):
    """Compute world-space (pos, quat) for each PSK bone.

    UE2 PSK convention (verified to 0.000000m / <= 0.0001 deg against UModel glTF on
    MDarkElf_m000_u, FElf_m000_m00_bh Hair01..13, and MOrc_m000_f):
    bone[0] stores direct orientation; child bones (i > 0) store conjugated local orientation.
    """
    validate_hierarchy(bones, ctx)
    cache = {}

    def resolve(i: int):
        if i in cache:
            return cache[i]
        b = bones[i]
        q = b["q"]
        if i > 0:
            q = qconj(q)
        p = b["pos"]
        par = b["parent"]
        if i == 0 or par < 0 or par == i:
            res = (p, q)
        else:
            pp, pq = resolve(par)
            rp = qrot(pq, p)
            res = ((pp[0] + rp[0], pp[1] + rp[1], pp[2] + rp[2]), qmul(pq, q))
        cache[i] = res
        return res

    return [resolve(i) for i in range(len(bones))]


def parse_uc(path: Path):
    if not path.exists():
        return {
            "origin": [0.0, 0.0, 0.0],
            "rotOrigin": [0, 0, 0],
            "meshScale": [1.0, 1.0, 1.0],
        }
    txt = path.read_text(encoding="utf-8", errors="replace")

    def extract_kv(line_regex: str) -> dict[str, float]:
        m = re.search(line_regex, txt, re.I)
        if not m:
            return {}
        return {k.upper(): float(v) for k, v in re.findall(r"([A-Z]+)=([-+]?\d*\.?\d+(?:[eE][-+]?\d+)?)", m.group(0), re.I)}

    o = extract_kv(r"MESH\s+ORIGIN\b[^\r\n]*")
    s = extract_kv(r"MESH\s+SCALE\b[^\r\n]*")
    return {
        "origin": [o.get("X", 0.0), o.get("Y", 0.0), o.get("Z", 0.0)],
        "rotOrigin": [int(round(o.get("PITCH", 0.0))), int(round(o.get("YAW", 0.0))), int(round(o.get("ROLL", 0.0)))],
        "meshScale": [s.get("X", 1.0), s.get("Y", 1.0), s.get("Z", 1.0)],
    }


def psk_delta_to_unity(rel_p, rel_q):
    # Right-handed (X, Y, Z) -> Unity left-handed via mirroring X:
    # p' = (-px, py, pz) * UU_TO_METERS, q' = (qx, -qy, -qz, qw)
    px = round(-rel_p[0] * UU_TO_METERS, 6)
    py = round(rel_p[1] * UU_TO_METERS, 6)
    pz = round(rel_p[2] * UU_TO_METERS, 6)
    qx, qy, qz, qw = qnorm(rel_q, "psk_delta_to_unity")
    if qw < 0:
        qx, qy, qz, qw = -qx, -qy, -qz, -qw
    return [px, py, pz], [round(qx, 6), round(-qy, 6), round(-qz, 6), round(qw, 6)]


def is_identity_pq(pos, rot, pos_eps=1e-4, ang_eps=1e-3):
    return (
        abs(pos[0]) < pos_eps
        and abs(pos[1]) < pos_eps
        and abs(pos[2]) < pos_eps
        and (1.0 - abs(rot[3])) < ang_eps
    )


def is_lineage_accessory_source(path: Path) -> bool:
    parts = {p.lower() for p in path.parts}
    return "lineageaccessory" in parts


def resolve_independent_attachment(
    mesh_name: str,
    canon_bones: dict,
    *,
    lineage_accessory: bool = False,
):
    lower = mesh_name.lower()
    if lower.endswith("_bh") or (lineage_accessory and re.search(r"_m\d{3}_a$", lower)):
        target = "Head"
        parent_bone = "Bip01_head"
        key = "bip01_head"
    elif "_l_ad" in lower:
        target = "Pelvis"
        parent_bone = "Bip01_Pelvis"
        key = "bip01_pelvis"
    else:
        raise ValueError(
            f"{mesh_name}: unmapped IndependentAttachedSkeleton mesh — add an explicit attachmentTarget rule"
        )

    if key not in canon_bones:
        raise ValueError(f"{mesh_name}: canonical race skeleton is missing required attach bone '{parent_bone}'")
    return target, parent_bone, canon_bones[key]


def strip_lineage_accessory_parts(parts: list[dict], seen_meshes: set[str]) -> int:
    """Remove existing LineageAccessory *_m###_a rows so FBX regeneration can replace them."""
    accessory_re = re.compile(r"_m\d{3}_a$", re.I)
    kept: list[dict] = []
    removed = 0
    for entry in parts:
        mesh = entry.get("mesh", "")
        if accessory_re.search(mesh):
            seen_meshes.discard(mesh.lower())
            removed += 1
            continue
        kept.append(entry)
    parts[:] = kept
    return removed


def append_accessory_fbx_entries(
    repo: Path,
    accessory_models_dir: Path,
    parts: list[dict],
    seen_meshes: set[str],
    counts: dict[str, int],
) -> None:
    """Append LineageAccessory independent rigs from committed Unity FBX when PSK exports are absent."""
    try:
        accessory_models_dir.resolve().relative_to(
            (repo / "l2-unity/Assets/Resources/Data/Animations/LineageAccessory").resolve()
        )
    except ValueError as exc:
        raise ValueError(
            f"--accessory-fbx-dir must live under LineageAccessory/, got {accessory_models_dir}"
        ) from exc
    if not accessory_models_dir.is_dir():
        raise FileNotFoundError(f"accessory FBX directory not found: {accessory_models_dir}")

    removed = strip_lineage_accessory_parts(parts, seen_meshes)
    if removed:
        print(f"Replaced {removed} existing LineageAccessory *_a metadata rows before FBX append")

    script = Path(__file__).with_name("blender_fbx_independent_attach.py")
    blender_bin = os.environ.get("BLENDER_BIN", "blender")

    with tempfile.TemporaryDirectory(prefix="part-rig-fbx-") as tmp:
        out_path = Path(tmp) / "accessory_parts.json"
        cmd = [
            blender_bin,
            "-b",
            "-P",
            str(script),
            "--",
            str(repo),
            str(accessory_models_dir),
            str(out_path),
        ]
        proc = subprocess.run(cmd, capture_output=True, text=True)
        if proc.returncode != 0 or not out_path.is_file():
            raise SystemExit(
                "blender_fbx_independent_attach failed:\n" + proc.stdout + proc.stderr
            )
        batch = json.loads(out_path.read_text(encoding="utf-8"))
        added = 0
        for entry in batch:
            key = entry["mesh"].lower()
            if key in seen_meshes:
                continue
            seen_meshes.add(key)
            parts.append(entry)
            counts["IndependentAttachedSkeleton"] += 1
            added += 1
        print(f"Appended {added} accessory FBX entries from {accessory_models_dir}")


def main() -> None:
    repo = Path(__file__).resolve().parents[2]
    ap = argparse.ArgumentParser()
    ap.add_argument(
        "--uc-dir",
        type=Path,
        action="append",
        help="UModel export root containing */SkeletalMesh/*.psk (repeat for race + LineageAccessory exports)",
    )
    ap.add_argument(
        "--accessory-fbx-dir",
        type=Path,
        default=None,
        help="Imported LineageAccessory/Models FBX folder when PSK exports are unavailable (uses Blender bind poses)",
    )
    ap.add_argument(
        "--out",
        type=Path,
        default=repo / "l2-unity/Assets/Resources/Data/Animations/part_rig_metadata.json",
    )
    args = ap.parse_args()

    uc_dirs = args.uc_dir or [Path("/tmp/fin145_diag/uc")]
    psk_files: list[Path] = []
    for uc in uc_dirs:
        if not uc.is_dir():
            print(f"WARN: skip missing --uc-dir {uc}")
            continue
        psk_files.extend(sorted(uc.glob("*/SkeletalMesh/*.psk")))
    psk_files = sorted(set(psk_files))

    default_accessory = (
        repo / "l2-unity/Assets/Resources/Data/Animations/LineageAccessory/Models"
    )
    accessory_fbx_dir = args.accessory_fbx_dir
    if accessory_fbx_dir is None and not psk_files and default_accessory.is_dir():
        accessory_fbx_dir = default_accessory

    if not psk_files and accessory_fbx_dir is None:
        raise SystemExit("No .psk under --uc-dir and no --accessory-fbx-dir; nothing to scan")

    # Pass 1: canonical body skeleton per race (m001_u avoids MDarkElf_m000_u posed ref-skeleton)
    canonical_by_race = {}
    canonical_bbox_by_race = {}
    for p in psk_files:
        name = p.stem
        m = re.match(r"^([MF][A-Za-z]+)_m001_u$", name, re.I)
        if not m:
            continue
        race = m.group(1).lower()
        if race in canonical_by_race:
            raise ValueError(
                f"Ambiguous canonical skeleton for race '{race}': {canonical_by_race[race]['source']} vs {name}"
            )
        bones, pts, _ = read_psk(p)
        W = psk_world(bones, name)
        canonical_by_race[race] = {
            "source": name,
            "bones": {norm_bone(b["name"]): W[i] for i, b in enumerate(bones)},
        }
        canonical_bbox_by_race[race] = (min(v[2] for v in pts), max(v[2] for v in pts))

    parts: list[dict] = []
    seen_meshes: set[str] = set()
    counts = {"SharedBodySkeleton": 0, "IndependentAttachedSkeleton": 0, "rootWeightedToHead": 0, "bindRebase": 0}
    preserved_canonical_sources: dict[str, str] | None = None

    if not psk_files and args.out.is_file():
        prior = json.loads(args.out.read_text(encoding="utf-8"))
        if prior.get("schemaVersion") != SCHEMA_VERSION:
            raise SystemExit(f"refusing to merge: existing schemaVersion={prior.get('schemaVersion')}")
        parts = list(prior.get("parts") or [])
        seen_meshes = {e["mesh"].lower() for e in parts if e.get("mesh")}
        preserved_canonical_sources = prior.get("canonicalSources") or None
        for e in parts:
            rc = e.get("rigClass")
            if rc == "IndependentAttachedSkeleton":
                counts["IndependentAttachedSkeleton"] += 1
            elif rc == "SharedBodySkeleton":
                counts["SharedBodySkeleton"] += 1
            if e.get("rootWeightedToHead"):
                counts["rootWeightedToHead"] += 1
            if e.get("rebases"):
                counts["bindRebase"] += 1
        print(f"Preserved {len(parts)} entries from existing {args.out}")

    for p in psk_files:
        name = p.stem
        m = re.match(r"^([MF][A-Za-z]+)_", name, re.I)
        if not m:
            continue
        race = m.group(1).lower()
        canon = canonical_by_race.get(race)
        if not canon:
            continue

        key_lower = name.lower()
        if key_lower in seen_meshes:
            raise ValueError(f"Duplicate mesh key '{name}' encountered at {p}")
        seen_meshes.add(key_lower)

        bones, pts, weights = read_psk(p)
        has_bip = any(norm_bone(b["name"]).startswith("bip01") for b in bones)
        if not has_bip:
            validate_hierarchy(bones, name, require_unique_root_zero=True)
        W = psk_world(bones, name)
        uc = parse_uc(p.with_suffix(".uc"))

        rig_class = "SharedBodySkeleton" if has_bip else "IndependentAttachedSkeleton"
        counts[rig_class] += 1

        entry = {
            "mesh": name,
            "race": race,
            "rigClass": rig_class,
            "attachmentTarget": "None",
            "rootWeightedToHead": False,
            "attachParentBone": "",
            "attachPos": [0.0, 0.0, 0.0],
            "attachRot": [0.0, 0.0, 0.0, 1.0],
            "origin": uc["origin"],
            "rotOrigin": uc["rotOrigin"],
            "meshScale": uc["meshScale"],
            "rebases": [],
        }

        lineage_acc = is_lineage_accessory_source(p)
        if not has_bip:
            target, parent_bone, body_attach = resolve_independent_attachment(
                name, canon["bones"], lineage_accessory=lineage_acc
            )
            rel_p, rel_q = mul_pq(inv_pq(body_attach), W[0])
            up, uq = psk_delta_to_unity(rel_p, rel_q)
            entry["attachmentTarget"] = target
            entry["attachParentBone"] = parent_bone
            entry["attachPos"] = up
            entry["attachRot"] = uq
        else:
            w_by_bone = {}
            for wt, _, bi in weights:
                if 0 <= bi < len(bones):
                    bn = norm_bone(bones[bi]["name"])
                    w_by_bone[bn] = w_by_bone.get(bn, 0.0) + wt
            tot = sum(w_by_bone.values()) or 1.0
            has_head = any(norm_bone(b["name"]) == "bip01_head" for b in bones)
            if re.search(r"(_f|_ah|_bh)$", name, re.I) and has_head and (w_by_bone.get("bip01", 0.0) / tot) > 0.95:
                entry["rootWeightedToHead"] = True
                counts["rootWeightedToHead"] += 1

            # Posed ref-skeleton anomaly where vertices stay in canonical body space (e.g. MDarkElf_m000_u).
            if re.search(r"_m000_u$", name, re.I) and race in canonical_bbox_by_race:
                cmin, cmax = canonical_bbox_by_race[race]
                pmin, pmax = min(v[2] for v in pts), max(v[2] for v in pts)
                if abs(pmin - cmin) < 1.0 and abs(pmax - cmax) < 1.0:
                    for i, b in enumerate(bones):
                        bn = norm_bone(b["name"])
                        if bn not in w_by_bone or bn not in canon["bones"]:
                            continue
                        rel_p, rel_q = mul_pq(inv_pq(canon["bones"][bn]), W[i])
                        dist = math.sqrt(rel_p[0] ** 2 + rel_p[1] ** 2 + rel_p[2] ** 2)
                        ang = 2.0 * math.degrees(math.acos(min(1.0, abs(rel_q[3]))))
                        if dist > 1.0 or ang > 5.0:
                            up, uq = psk_delta_to_unity(rel_p, rel_q)
                            if not is_identity_pq(up, uq):
                                entry["rebases"].append({
                                    "bone": b["name"],
                                    "pos": up,
                                    "rot": uq,
                                })
                    if entry["rebases"]:
                        counts["bindRebase"] += 1

        include_lineage_a = lineage_acc and re.search(r"_m\d{3}_a$", name, re.I)
        if (
            entry["rigClass"] != "SharedBodySkeleton"
            or entry["rootWeightedToHead"]
            or entry["rebases"]
            or re.search(r"(_f|_ah|_bh)$", name, re.I)
            or include_lineage_a
        ):
            parts.append(entry)

    if accessory_fbx_dir is not None:
        append_accessory_fbx_entries(repo, accessory_fbx_dir, parts, seen_meshes, counts)

    canonical_sources = (
        preserved_canonical_sources
        if preserved_canonical_sources and not canonical_by_race
        else {r: c["source"] for r, c in sorted(canonical_by_race.items())}
    )
    if not canonical_sources:
        raise SystemExit("no canonicalSources (need PSK scan or existing output to merge)")

    payload = {
        "schemaVersion": SCHEMA_VERSION,
        "canonicalSources": canonical_sources,
        "parts": parts,
    }
    args.out.parent.mkdir(parents=True, exist_ok=True)
    args.out.write_text(json.dumps(payload, indent=2) + "\n", encoding="utf-8")
    print(f"Wrote {args.out}: {len(parts)} entries (schemaVersion={SCHEMA_VERSION}, scanned {sum(counts[k] for k in ('SharedBodySkeleton', 'IndependentAttachedSkeleton'))} psks)")
    print("Counts:", counts)


if __name__ == "__main__":
    main()
