#!/usr/bin/env python3
"""Derive the per-actor sway index from the map sources.

Sources (all already in the repo, no original binaries):
  * Data/Meta/World/ue2-staticmesh-sway.tsv  -- per-mesh bSwayObject / Frequency /
    MaxSwayAngle, baked from the client .usx by tools/interlude-extract/ExportStaticMeshSway.java.
  * the tile's Meta placement dump, resolved by scripts/lib/meta_dump_resolver.py -- one
    parser for the whole repo: `Meta/<tile>.t3d` Location + bake rotator (`bSwayObject ?
    SwayRotationOrig : Rotation`, #2095), same rule as L2T3DInfoParser. The retired
    `Meta/StaticMeshActor.json` sidecar is gone and the resolver refuses a tile that
    still carries one, so this script has exactly one read path (#2064).

Output: Data/Meta/World/staticmesh-sway-actors.tsv, one row per actor whose mesh has
bSwayObject, plus one `missing-mesh` row per actor whose mesh has no row in the mesh table.
A missing mesh is an ERROR: it means the level references geometry the repo cannot draw,
so it fails the guard even when the committed TSV happens to match what this run produced.

  scripts/staticmesh_sway_actors.py          # check: exit 1 if stale or a mesh is missing
  scripts/staticmesh_sway_actors.py --write  # regenerate
"""
import os
import re
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "scripts", "lib"))

import meta_dump_resolver  # noqa: E402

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

# UE rotators are ints with 65536 per full turn, and exporters disagree on the sign/wrap of that
# representation: the 16_24/16_25 exports differ from the t3d by exactly one turn on 44/80 rows,
# the same pose written twice. Reducing every rotator to [0, 65536) makes the coverage identical
# across a re-export and keeps the index byte-stable when only the representation changes.
ROTATOR_UNITS = meta_dump_resolver.ROTATOR_UNITS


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


def tile_actors(tile):
    """StaticMeshActors of a tile from its resolved Meta dump.

    Which file that is -- and refusing a tile that still carries the retired sidecar --
    belongs to ``meta_dump_resolver``: a tile with a lingering sidecar raises there instead
    of this script quietly picking one (#2064). Yaw is normalised to one turn so a re-export
    cannot turn an actor by a full turn and churn the index.
    """
    actors = []
    mesh_sways = meta_dump_resolver.load_mesh_sway_flags(MESH_TABLE)
    for actor in meta_dump_resolver.resolve(tile, MAPS).actors:
        pitch, yaw, roll_angle = actor.bake_pose(mesh_sways)
        actors.append((actor.name, actor.mesh_ref, (actor.x, actor.y, actor.z),
                       (pitch, yaw % ROTATOR_UNITS, roll_angle)))
    return actors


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
    wrote = False
    if "--write" in sys.argv:
        with open(OUT, "w", encoding="utf-8", newline="\n") as f:
            f.write(text)
        wrote = True
        print("wrote " + OUT + ": " + str(sway) + " swaying actors, " + str(len(errors)) + " missing-mesh")

    if not wrote:
        try:
            with open(OUT, encoding="utf-8") as f:
                current = f.read()
        except FileNotFoundError:
            print("missing " + OUT + "; run with --write", file=sys.stderr)
            return 1
        if current != text:
            print(OUT + " is stale; run scripts/staticmesh_sway_actors.py --write", file=sys.stderr)
            return 1

    # A missing mesh is a level the repo cannot draw, not a formatting detail: the committed
    # TSV matching this run does not make the tile correct, so it fails the guard (#2063 / #2064).
    if errors:
        print("staticmesh_sway_actors: " + str(len(errors)) + " actor(s) reference a mesh with no "
              "bake-table row; add the mesh or remove the actor", file=sys.stderr)
        return 1

    if not wrote:
        print("ok: " + str(sway) + " swaying actors, 0 missing-mesh rows")
    return 0


if __name__ == "__main__":
    sys.exit(main())
