#!/usr/bin/env python3
"""Guard: every shipped terrain sheet mesh is a 257x257 retail vertex lattice (#2937).

Interlude ships a 256x256 heightmap meshed as 257x257 = 66,049 vertices (256x256 quads).
Legacy 65,536-vertex sheets left tile-border holes and must not return. UInt32 indices are
required (m_IndexFormat: 1).

Checks, per shipped sheet (every ``<tile>_Mesh.asset``, ``Safenet_Mesh.asset`` and the lobby
``l2_lobby_Mesh.asset``):

* ``m_IndexFormat`` matches the vertex count (16-bit only up to 65,535 vertices);
* every index is inside ``[0, vertexCount)``;
* positions and normals are finite;
* no zero-area triangles;
* every triangle edge spans at most one grid step on X and one on Z, so a triangle is a
  quad half and never a needle (a wrapped index spans tens to hundreds of steps);
* the triangle count fits the sheet's quad budget (quads x2, minus bitmap holes).

The same law is asserted in ``L2TerrainMeshGridEditModeTests``; this script is the fast
version that runs in ``pr-sanity`` without the Unity test runner.
"""
from __future__ import annotations

import re
import struct
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
MAPS = REPO / "l2-unity" / "Assets" / "Resources" / "Data" / "Maps"
RETAIL_VERTEX_COUNT = 257 * 257
RETAIL_SIDE = 257


def sheet_meshes() -> list[Path]:
    found: list[Path] = []
    for path in sorted(MAPS.glob("*/*_Mesh.asset")):
        tile = path.parent.name
        name = path.stem
        if name in (tile + "_Mesh", "Safenet_Mesh", "l2_lobby_Mesh"):
            found.append(path)
    return found


def int_field(raw: bytes, field: str) -> int:
    match = re.search(rb"^ *" + re.escape(field.encode()) + rb": *(\d+) *$", raw, re.MULTILINE)
    if not match:
        raise ValueError(f"no {field}")
    return int(match.group(1))


def hex_field(raw: bytes, field: str) -> bytes:
    match = re.search(
        rb"^ *" + re.escape(field.encode()) + rb": *([0-9a-fA-F]*) *$", raw, re.MULTILINE
    )
    if not match:
        raise ValueError(f"no {field}")
    text = match.group(1).decode()
    if not text:
        return b""
    if len(text) % 2:
        raise ValueError(f"{field} has an odd hex length")
    return bytes.fromhex(text)


def indices(raw: bytes, fmt: int) -> list[int]:
    payload = hex_field(raw, "m_IndexBuffer")
    size = 2 if fmt == 0 else 4
    if not payload:
        raise ValueError("empty m_IndexBuffer")
    count = len(payload) // size
    code = "<H" if size == 2 else "<I"
    return list(struct.unpack("<%d%s" % (count, code[-1]), payload[: count * size]))


def vertex_stream(raw: bytes, vertex_count: int):
    data = hex_field(raw, "_typelessdata")
    if not data:
        raise ValueError("empty _typelessdata")
    channels_at = raw.find(b"m_Channels:")
    if channels_at < 0:
        raise ValueError("no m_Channels")
    offsets: list[int] = []
    dimensions: list[int] = []
    at = channels_at
    for _ in range(14):
        offset_at = raw.find(b"offset:", at)
        dim_at = raw.find(b"dimension:", offset_at)
        if offset_at < 0 or dim_at < 0:
            raise ValueError("truncated m_Channels")
        offsets.append(int(re.match(rb"offset: *(\d+)", raw[offset_at : offset_at + 32]).group(1)))
        dimensions.append(int(re.match(rb"dimension: *(\d+)", raw[dim_at : dim_at + 32]).group(1)))
        at = dim_at + 10

    if dimensions[0] != 3:
        raise ValueError("position channel is not 3D")
    if len(data) % vertex_count:
        raise ValueError(f"_typelessdata is not a whole number of {vertex_count} vertices")
    stride = len(data) // vertex_count
    end = offsets[0] + 12
    has_normals = dimensions[1] == 3
    if has_normals:
        end = max(end, offsets[1] + 12)
    if len(dimensions) > 4 and dimensions[4] == 2:
        end = max(end, offsets[4] + 8)
    if stride < end:
        raise ValueError(f"vertex stride {stride} is shorter than its channels ({end})")

    positions = []
    normals = []
    for i in range(vertex_count):
        base = i * stride
        positions.append(struct.unpack_from("<3f", data, base + offsets[0]))
        if has_normals:
            normals.append(struct.unpack_from("<3f", data, base + offsets[1]))
    return positions, normals, has_normals


def finite(values) -> bool:
    for value in values:
        if value != value or value in (float("inf"), float("-inf")):
            return False
    return True


def grid_steps(positions):
    xs = sorted({round(p[0], 6) for p in positions})
    zs = sorted({round(p[2], 6) for p in positions})
    if len(xs) < 2 or len(zs) < 2:
        return None
    step_x = (xs[-1] - xs[0]) / (len(xs) - 1)
    step_z = (zs[-1] - zs[0]) / (len(zs) - 1)
    if step_x <= 0 or step_z <= 0:
        return None
    return len(xs), len(zs), step_x, step_z


def check(mesh: Path) -> list[str]:
    problems: list[str] = []
    raw = mesh.read_bytes()
    name = mesh.name
    vertex_count = int_field(raw, "m_VertexCount")
    fmt = int_field(raw, "m_IndexFormat")
    expected = 1 if vertex_count >= RETAIL_VERTEX_COUNT else 0
    if vertex_count != RETAIL_VERTEX_COUNT:
        problems.append(
            f"{name}: expected {RETAIL_VERTEX_COUNT} retail vertices (257x257), asset has {vertex_count}"
        )
    if fmt != expected:
        problems.append(
            f"{name}: {vertex_count} vertices needs m_IndexFormat {expected} "
            f"({'UInt16' if expected == 0 else 'UInt32'}), asset has {fmt}"
        )

    try:
        idx = indices(raw, fmt)
    except ValueError as error:
        return problems + [f"{name}: {error}"]

    largest = max(idx)
    if largest >= vertex_count:
        problems.append(f"{name}: index {largest} >= vertexCount {vertex_count}")

    try:
        positions, normals, has_normals = vertex_stream(raw, vertex_count)
    except ValueError as error:
        return problems + [f"{name}: {error}"]

    for i in range(vertex_count):
        if not finite(positions[i]) or (has_normals and not finite(normals[i])):
            problems.append(f"{name}: vertex {i} is not finite (position {positions[i]})")
            break

    steps = grid_steps(positions)
    if steps is None:
        return problems + [f"{name}: positions are not a regular sheet grid"]
    sides_x, sides_z, step_x, step_z = steps
    if sides_x != RETAIL_SIDE or sides_z != RETAIL_SIDE:
        problems.append(
            f"{name}: position grid is {sides_x}x{sides_z}, expected {RETAIL_SIDE}x{RETAIL_SIDE} retail lattice"
        )

    bad = degenerate = 0
    first_bad = -1
    for t in range(0, len(idx) - 2, 3):
        a = positions[idx[t]]
        b = positions[idx[t + 1]]
        c = positions[idx[t + 2]]
        spans = (
            abs(a[0] - b[0]) > step_x * 1.5
            or abs(a[2] - b[2]) > step_z * 1.5
            or abs(b[0] - c[0]) > step_x * 1.5
            or abs(b[2] - c[2]) > step_z * 1.5
            or abs(a[0] - c[0]) > step_x * 1.5
            or abs(a[2] - c[2]) > step_z * 1.5
        )
        if spans:
            bad += 1
            if first_bad < 0:
                first_bad = t // 3
        area = (b[0] - a[0]) * (c[2] - a[2]) - (b[2] - a[2]) * (c[0] - a[0])
        if abs(area) <= 1e-12:
            degenerate += 1

    triangles = len(idx) // 3
    if bad:
        problems.append(
            f"{name}: {bad}/{triangles} triangles span more than one grid step "
            f"(first at triangle {first_bad}); that is the wrapped-index needle pattern"
        )
    if degenerate:
        problems.append(f"{name}: {degenerate} zero-area triangles")
    budget = (sides_x - 1) * (sides_z - 1) * 2
    if triangles > budget:
        problems.append(
            f"{name}: {triangles} triangles exceed the {sides_x}x{sides_z} sheet quad budget {budget}"
        )
    return problems


def main() -> int:
    meshes = sheet_meshes()
    if not meshes:
        print(f"check-terrain-mesh-grid: no sheet meshes under {MAPS}", file=sys.stderr)
        return 1

    problems: list[str] = []
    for mesh in meshes:
        problems.extend(check(mesh))

    if problems:
        print("check-terrain-mesh-grid: shipped terrain meshes are not a UE2 vertex grid:", file=sys.stderr)
        for problem in problems:
            print(f"  {problem}", file=sys.stderr)
        print(
            "  Rebake with L2TerrainMeshCli.RunCli (no -nographics); do not hand-edit the mesh assets.",
            file=sys.stderr,
        )
        return 1

    print(f"check-terrain-mesh-grid: {len(meshes)} sheet meshes are 257x257 retail vertex lattices.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
