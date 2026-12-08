#!/usr/bin/env python3
"""Derive the per-actor sway index from the map sources.

Sources (all already in the repo, no original binaries):
  * Data/Meta/World/ue2-staticmesh-sway.tsv  -- per-mesh bSwayObject / Frequency /
    MaxSwayAngle, baked from the client .usx by tools/interlude-extract/ExportStaticMeshSway.java.
  * Data/Maps/<tile>/Meta/<tile>.t3d          -- StaticMeshActor Location + SwayRotationOrig
    (Rotation when no SwayRotationOrig), same precedence as L2T3DInfoParser.
  * Data/Maps/<tile>/Meta/StaticMeshActor.json -- tiles that only ship the JSON (16_24, 16_25),
    positions relative to the tile origin, as L2JSONStaticMeshActorImporter feeds the builder.

Output: Data/Meta/World/staticmesh-sway-actors.tsv, one row per actor whose mesh has
bSwayObject, plus one `missing-mesh` row per actor whose mesh has no row in the mesh table
(the runtime logs those with the mesh id and package instead of guessing).

  scripts/staticmesh_sway_actors.py          # check: exit 1 if the committed file is stale
  scripts/staticmesh_sway_actors.py --write  # regenerate
"""
import json
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
UNITY = os.path.join(ROOT, "l2-unity", "Assets")
MAPS = os.path.join(UNITY, "Resources", "Data", "Maps")
WORLD = os.path.join(UNITY, "StreamingAssets", "Data", "Meta", "World")
MESH_TABLE = os.path.join(WORLD, "ue2-staticmesh-sway.tsv")
OUT = os.path.join(WORLD, "staticmesh-sway-actors.tsv")
HEADER = "tile\tactor\tmesh\tpackage\tstatus\tx\ty\tz\tpitch\tyaw\troll\tFrequency\tMaxSwayAngle"


def load_mesh_table(path=MESH_TABLE):
    table = {}
    with open(path, encoding="utf-8") as f:
        header = f.readline().rstrip("\n").split("\t")
        if header != ["mesh", "package", "bSwayObject", "Frequency", "MaxSwayAngle"]:
            raise SystemExit("unexpected header in " + path + ": " + "\t".join(header))
        for n, line in enumerate(f, 2):
            cells = line.rstrip("\n").split("\t")
            if len(cells) != 5 or cells[2] not in ("0", "1"):
                raise SystemExit(path + ":" + str(n) + " unparseable row: " + line.rstrip())
            float(cells[3]); float(cells[4])
            key = cells[0].lower()
            if key in table:
                raise SystemExit(path + ":" + str(n) + " duplicate mesh " + cells[0])
            table[key] = (cells[0], cells[1], cells[2] == "1", cells[3], cells[4])
    return table


ROT_RE = re.compile(r"(Pitch|Yaw|Roll)=(-?\d+)")
VEC_RE = re.compile(r"([XYZ])=(-?[\d.]+)")

# Two dumps of the same level round positions differently (Text floats print ~1e-4 relative) and
# ue2 actor pivots sit on the same spot, so "same actor" is 1 uu, not exact equality.
SOURCE_MATCH_UU = 1.0

# UE rotators are ints with 65536 per full turn, and exporters disagree on the sign/wrap of that
# representation: the 16_24/16_25 exports differ from the t3d by exactly one turn on 44/80 rows,
# the same pose written twice. Reducing every rotator to [0, 65536) makes the coverage identical
# whether a tile is read from the t3d or from the JSON, and keeps the index byte-stable across a
# re-export that only changes representation.
ROTATOR_UNITS = 65536


def parse_t3d(path):
    actors = []
    with open(path, encoding="utf-8", errors="replace") as f:
        lines = [l.strip() for l in f]
    i = 0
    while i < len(lines):
        line = lines[i]
        if line.startswith("Begin Actor Class=StaticMeshActor Name="):
            a = {"actor": line[len("Begin Actor Class=StaticMeshActor Name="):].strip(),
                 "mesh": None, "loc": (0.0, 0.0, 0.0), "rot": None, "sway": None}
            i += 1
            while i < len(lines) and "End Actor" not in lines[i]:
                l = lines[i]
                if l.startswith("StaticMesh=StaticMesh'") and l.endswith("'"):
                    a["mesh"] = l[len("StaticMesh=StaticMesh'"):-1]
                elif l.startswith("SwayRotationOrig="):
                    a["sway"] = rot(l)
                elif l.startswith("Rotation="):
                    a["rot"] = rot(l)
                elif l.startswith("Location="):
                    v = dict(VEC_RE.findall(l))
                    a["loc"] = tuple(float(v.get(k, 0)) for k in "XYZ")
                i += 1
            if a["mesh"]:
                r = a["sway"] if a["sway"] is not None else (a["rot"] or (0, 0, 0))
                actors.append((a["actor"], a["mesh"], a["loc"], r))
        i += 1
    return actors


def rot(line):
    """Rotator as written, with yaw reduced to one turn.

    Only yaw may be reduced. `L2StaticMeshSwayStep` interpolates from `Orig` to an absolute target
    for pitch and roll (`target.x = Vx·M·K`, `target.z = Vy·M·K`) and only preserves yaw relatively
    (`target.y = Orig.Yaw + S2·M·K`). Adding a full turn to Orig.Yaw therefore changes the drawn
    pose by exactly one turn - the same angle - while doing it to pitch or roll moves the
    interpolation start and swings the actor by up to half a turn (measured: 148 deg instead of
    0.5 deg). So pitch and roll keep whatever the dump wrote.
    """
    v = dict(ROT_RE.findall(line))
    pitch = int(v.get("Pitch", 0))
    yaw = int(v.get("Yaw", 0)) % ROTATOR_UNITS
    roll = int(v.get("Roll", 0))
    return (pitch, yaw, roll)


def parse_json(path):
    with open(path, encoding="utf-8") as f:
        d = json.load(f)
    ox, oy, oz = d.get("x", 0.0), d.get("y", 0.0), d.get("z", 0.0)
    out = []
    for n, s in enumerate(d.get("staticMeshes", [])):
        if not s.get("staticMesh"):
            continue
        loc = (s["x"] + ox, s["y"] + oy, s["z"] + oz)
        out.append(("json#" + str(n), s["staticMesh"], loc,
                    (int(s.get("pitch", 0)), int(s.get("yaw", 0)), int(s.get("roll", 0)))))
    return out


def tile_actors(tile):
    """StaticMeshActors of a tile from its `.t3d`, or from the JSON for a tile that ships none.

    A tile can carry both dumps (16_24, 16_25, 17_25), and they are two exports of the same
    UWorld rather than two inputs. Choosing between them is a residency question that belongs to
    one Meta resolver with an explicit conflict error, not to this script: see #2064. Until that
    resolver exists this reads the t3d first (the full level dump) and the JSON only when there
    is no t3d, and rotators are normalised below so a re-export cannot turn an actor by a full
    turn and silently churn the index.
    """
    meta = os.path.join(MAPS, tile, "Meta")
    t3d = os.path.join(meta, tile + ".t3d")
    if os.path.isfile(t3d):
        return parse_t3d(t3d)
    js = os.path.join(meta, "StaticMeshActor.json")
    if os.path.isfile(js):
        return parse_json(js)
    return []



def fmt(v):
    return ("%.4f" % v).rstrip("0").rstrip(".")


def build():
    table = load_mesh_table()
    rows, errors = [], []
    tiles = sorted(t for t in os.listdir(MAPS)
                   if os.path.isfile(os.path.join(MAPS, t, "StaticMeshes.prefab")))
    for tile in tiles:
        for actor, mesh, loc, r in tile_actors(tile):
            hit = table.get(mesh.lower())
            if hit is None:
                pkg = mesh.split(".", 1)[0]
                errors.append(tile + " " + actor + ": mesh " + mesh + " has no row in package " + pkg)
                rows.append([tile, actor, mesh, pkg, "missing-mesh", fmt(loc[0]), fmt(loc[1]), fmt(loc[2]),
                             str(r[0]), str(r[1]), str(r[2]), "", ""])
                continue
            name, pkg, sway, freq, angle = hit
            if not sway:
                continue
            rows.append([tile, actor, name, pkg, "sway", fmt(loc[0]), fmt(loc[1]), fmt(loc[2]),
                         str(r[0]), str(r[1]), str(r[2]), freq, angle])
    text = HEADER + "\n" + "".join("\t".join(r) + "\n" for r in rows)
    return text, rows, errors


def main():
    text, rows, errors = build()
    for e in errors:
        print("ERROR " + e, file=sys.stderr)
    sway = sum(1 for r in rows if r[4] == "sway")
    if "--write" in sys.argv:
        with open(OUT, "w", encoding="utf-8", newline="\n") as f:
            f.write(text)
        print("wrote " + OUT + ": " + str(sway) + " swaying actors, " + str(len(errors)) + " missing-mesh")
        return 0
    try:
        with open(OUT, encoding="utf-8") as f:
            current = f.read()
    except FileNotFoundError:
        print("missing " + OUT + "; run with --write", file=sys.stderr)
        return 1
    if current != text:
        print(OUT + " is stale; run scripts/staticmesh_sway_actors.py --write", file=sys.stderr)
        return 1
    print("ok: " + str(sway) + " swaying actors, " + str(len(errors)) + " missing-mesh rows")
    return 0


if __name__ == "__main__":
    sys.exit(main())
