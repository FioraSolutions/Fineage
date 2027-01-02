#!/usr/bin/env python3
"""All committed world/town/staticmesh .mat files bind albedo to live diffuse PNG .meta guids (#2713)."""
from __future__ import annotations

import sys
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
LIB = ROOT / "scripts" / "lib"
if str(LIB) not in sys.path:
    sys.path.insert(0, str(LIB))

import committed_mat_albedo_guids as cma  # noqa: E402


def self_test() -> None:
    rows = cma.iter_all_world_material_mats()
    assert len(rows) > 1000
    png = cma.TEX_ROOT / "dion_v_tx" / "di_tent02.png"
    mat = cma.TEX_ROOT / "dion_v_tx" / "Materials" / "di_tent02.mat"
    assert cma.png_guid(png) == cma.mat_base_map_guid(mat)
    print("check-world-material-albedo: self-test ok")


def _repair_stats(rows: list[cma.AlbedoGuidMismatch]) -> tuple[Counter, Counter]:
    kind_counts: Counter = Counter()
    shader_counts: Counter = Counter()
    for row in rows:
        for kind in row.repair_kinds:
            bucket = kind.split(":", 1)[0]
            kind_counts[bucket] += 1
        shader = cma.mat_shader_guid(row.mat_path)
        if shader:
            shader_counts[shader] += 1
    return kind_counts, shader_counts


def _print_unmapped() -> None:
    unmapped = cma.collect_unmapped_world_materials()
    by_reason: Counter = Counter(u.reason.split(":")[0] for u in unmapped)
    print(
        f"unmapped_materials total={len(unmapped)} "
        + " ".join(f"{k}={v}" for k, v in sorted(by_reason.items()))
    )
    for row in unmapped[:25]:
        rel = row.mat_path.relative_to(ROOT).as_posix()
        print(f"  unmapped {rel} package={row.package} name={row.material_name} ({row.reason})")
    if len(unmapped) > 25:
        print(f"  ... and {len(unmapped) - 25} more unmapped slots")


def main() -> int:
    if len(sys.argv) > 1 and sys.argv[1] == "--self-test":
        self_test()
        return 0
    do_fix = "--fix" in sys.argv
    report_unmapped = do_fix or "--report-unmapped" in sys.argv

    cma.clear_runtime_caches()
    mismatches = cma.find_world_albedo_mismatches()
    conflicts = cma.pop_props_direct_conflicts()
    repairable = [m for m in mismatches if not m.skip_repair]
    skipped = [m for m in mismatches if m.skip_repair]
    if not repairable and not skipped and not do_fix:
        print("check-world-material-albedo: ok")
        if report_unmapped:
            _print_unmapped()
        return 0

    by_pkg = Counter(m.package for m in repairable)
    kind_before, shader_before = _repair_stats(repairable)

    patched = 0
    errors: list[str] = []
    for row in repairable if do_fix else repairable + skipped:
        rel = row.mat_path.relative_to(ROOT).as_posix()
        if do_fix and row.png_guid:
            if cma.patch_mat_albedo_guids(row.mat_path, row.png_guid):
                patched += 1
                print(f"patched {rel} -> {row.png_guid} kinds={','.join(row.repair_kinds)}")
        else:
            note = " (guid still resolves; not auto-patched)" if row.skip_repair else ""
            errors.append(
                f"{rel}: base={row.mat_guid} main={row.main_tex_guid} "
                f"!= diffuse {row.png_guid} ({row.png_path}){note}"
            )

    if conflicts:
        print(f"props_vs_direct_conflicts={len(conflicts)}", file=sys.stderr)
        for pkg, name, props_png, direct_png in conflicts[:15]:
            print(
                f"  {pkg}/{name}: props->{props_png.name} direct->{direct_png.name}",
                file=sys.stderr,
            )

    if do_fix:
        cma.clear_runtime_caches()
        remaining = [m for m in cma.find_world_albedo_mismatches() if not m.skip_repair]
        if remaining:
            for row in remaining[:20]:
                errors.append(f"still mismatched {row.mat_path.relative_to(ROOT)}")
        kind_after, shader_after = _repair_stats(remaining)
        print(
            f"check-world-material-albedo: patched={patched} "
            f"remaining_repairable={len(remaining)} skipped_resolve={len(skipped)}"
        )
        print(
            "repair_kinds_before="
            + ",".join(f"{k}:{v}" for k, v in sorted(kind_before.items()))
        )
        print(
            "top_shaders_before="
            + ",".join(f"{g}:{n}" for g, n in shader_before.most_common(8))
        )
        if by_pkg:
            print("by_package=" + ",".join(f"{k}:{v}" for k, v in sorted(by_pkg.items())))
        if report_unmapped:
            _print_unmapped()
        return 1 if remaining else 0

    if not repairable:
        for row in skipped:
            rel = row.mat_path.relative_to(ROOT).as_posix()
            print(
                f"check-world-material-albedo: warn only (guid resolves): {rel}",
                file=sys.stderr,
            )
        print("check-world-material-albedo: ok (no stale/missing guid drift)")
        if report_unmapped:
            _print_unmapped()
        return 0

    print(
        f"check-world-material-albedo: {len(repairable)} stale/missing mismatch(es)"
        f" ({len(skipped)} guid-resolves not counted as failures)",
        file=sys.stderr,
    )
    print(
        "repair_kinds="
        + ",".join(f"{k}:{v}" for k, v in sorted(kind_before.items())),
        file=sys.stderr,
    )
    for e in errors[:40]:
        print("  " + e, file=sys.stderr)
    if len(errors) > 40:
        print(f"  ... and {len(errors) - 40} more", file=sys.stderr)
    if report_unmapped:
        _print_unmapped()
    return 1


if __name__ == "__main__":
    raise SystemExit(main())