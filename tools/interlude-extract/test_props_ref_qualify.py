#!/usr/bin/env python3
"""PropsRefCatalog qualification: package-relative texture and material refs."""
from __future__ import annotations

import shutil
import sys
import tempfile
import unittest
from pathlib import Path

TOOLS = Path(__file__).resolve().parent
if str(TOOLS) not in sys.path:
    sys.path.insert(0, str(TOOLS))

import props_layout_guard as guard  # noqa: E402
from material_props import PropsRefCatalog  # noqa: E402

TAIL = (
    "NormalMap = None\nOpacity = None\nSpecular = None\n"
    "SpecularityMask = None\nSelfIllumination = None\n"
)


def _mini_index(tmp: Path, rows: list[tuple[str, str, str, str]]) -> Path:
    """rows: package, name, kind, group"""
    path = tmp / "ue2-props-index.tsv"
    lines = ["package\tname\tkind\tgroup\troot\tresourcePath"]
    for pkg, name, kind, group in rows:
        rel = f"Data/Textures/{pkg}/Shader/{name}.props"
        lines.append(f"{pkg}\t{name}\t{kind}\t{group}\tTextures\t{rel}")
    path.write_text("\n".join(lines) + "\n", encoding="utf-8")
    return path


class PropsRefQualifyPathTests(unittest.TestCase):
    def setUp(self) -> None:
        guard._ref_catalog.cache_clear()

    def test_texture_group_name_qualifies_to_owner_package(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            index = _mini_index(
                Path(tmp),
                [("FX_E_T", "de_fire_glow_s", "Combiner", "Flameset")],
            )
            cat = PropsRefCatalog.load(index)
            self.assertEqual(
                "FX_E_T.Flameset.de_fire_0000",
                cat.qualify_path("FX_E_T", "Flameset.de_fire_0000"),
            )
            self.assertEqual(
                "FX_E_T.fallwater.elf_fallwater02",
                cat.qualify_path("FX_E_T", "fallwater.elf_fallwater02"),
            )

    def test_index_row_wins_for_material_chain(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            index = _mini_index(
                Path(tmp),
                [("FX_E_T", "de_fire_glow_s", "Combiner", "Flameset")],
            )
            cat = PropsRefCatalog.load(index)
            self.assertEqual(
                "FX_E_T.Flameset.de_fire_glow_s",
                cat.qualify_path("FX_E_T", "Flameset.de_fire_glow_s"),
            )

    def test_known_package_two_part_ref_stays_external(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            index = _mini_index(
                Path(tmp),
                [
                    ("FX_E_T", "x", "Shader", ""),
                    ("Deco_T", "Leaf", "Texture", ""),
                ],
            )
            cat = PropsRefCatalog.load(index)
            self.assertEqual("Deco_T.Leaf", cat.qualify_path("FX_E_T", "Deco_T.Leaf"))

    def test_qualify_props_text_matches_explicit_owner_prefix(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            index = _mini_index(Path(tmp), [])
            cat = PropsRefCatalog.load(index)
            flat = "Diffuse = Texture'Flameset.de_fire_0000'\n" + TAIL
            grouped = "Diffuse = Texture'FX_E_T.Flameset.de_fire_0000'\n" + TAIL
            flat_q, _ = cat.qualify_props_text("FX_E_T", flat)
            grouped_q, _ = cat.qualify_props_text("FX_E_T", grouped)
            self.assertEqual(grouped_q, flat_q)


class PropsLayoutGuardTexturePairsTests(unittest.TestCase):
    """Self-contained flat vs grouped pairs (retail-style texture qualification)."""

    NIGHT = Path("/tmp/fineage-wt-3065-night/l2-unity/Assets/Resources/Data")

    PAIRS: tuple[tuple[str, str, str], ...] = (
        ("FX_E_T", "Shader/Default_Flame_Final.props.txt", "Shader/Flameset/Default_Flame_Final.props.txt"),
        ("FX_E_T", "Shader/darkfallwater01_sh.props.txt", "Shader/fallwater/darkfallwater01_sh.props.txt"),
        ("FX_E_T", "Shader/ssq_line_sh.props.txt", "Shader/Etc/ssq_line_sh.props.txt"),
        ("FX_E_T", "Shader/waterfall001_shader.props.txt", "Shader/WaterSurfaceShaderSet/waterfall001_shader.props.txt"),
        ("speaking2f_t", "Shader/2f_fire_shader.props.txt", "Shader/Effect/2f_fire_shader.props.txt"),
        ("FX_E_T", "Shader/de_fire_glow_shader.props.txt", "Shader/Flameset/de_fire_glow_shader.props.txt"),
        ("FX_E_T", "Shader/evil_fallwater_sh.props.txt", "Shader/fallwater/evil_fallwater_sh.props.txt"),
    )

    def setUp(self) -> None:
        guard._ref_catalog.cache_clear()

    def test_all_seven_retail_pairs_match_after_canonicalization(self) -> None:
        if not self.NIGHT.is_dir():
            self.skipTest("rebake worktree not present")
        committed_index = (
            TOOLS.parents[1]
            / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/ue2-props-index.tsv"
        )
        if not committed_index.is_file():
            self.skipTest("committed ue2-props-index.tsv missing")

        tmp = Path(tempfile.mkdtemp())
        try:
            for pkg, flat_rel, grouped_rel in self.PAIRS:
                src_pkg = self.NIGHT / "Textures" / pkg
                dst_pkg = tmp / "Textures" / pkg
                for rel in (flat_rel, grouped_rel):
                    src = src_pkg / rel
                    if not src.is_file():
                        self.fail(f"missing retail fixture {src}")
                    dest = dst_pkg / rel
                    dest.parent.mkdir(parents=True, exist_ok=True)
                    shutil.copy2(src, dest)

            # Point guard catalog at committed index (parent of tmp is synthetic data root)
            data_root = tmp
            errors: list[str] = []
            for pkg, flat_rel, _grouped_rel in self.PAIRS:
                pkg_dir = data_root / "Textures" / pkg
                ok, err = guard.flat_duplicate_contents_match(pkg_dir, Path(flat_rel))
                if not ok:
                    errors.append(f"{pkg}/{flat_rel}: {err}")
            self.assertEqual([], errors)
        finally:
            shutil.rmtree(tmp)

    def test_different_texture_ref_fails_canonical_match(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            pkg_name = "FX_E_T"
            pkg = Path(tmp) / "Textures" / pkg_name
            grouped_dir = pkg / "Shader" / "Flameset"
            grouped_dir.mkdir(parents=True)
            flat = pkg / "Shader" / "de_fire_glow_shader.props.txt"
            grouped = grouped_dir / "de_fire_glow_shader.props.txt"
            flat.write_text("Diffuse = Texture'Flameset.de_fire_0000'\n" + TAIL, encoding="utf-8")
            grouped.write_text("Diffuse = Texture'Flameset.de_fire_9999'\n" + TAIL, encoding="utf-8")
            ok, err = guard.props_texts_materially_equal(
                pkg_name,
                flat.read_text(encoding="utf-8"),
                grouped.read_text(encoding="utf-8"),
            )
            self.assertFalse(ok)
            self.assertIsNotNone(err)
            self.assertIn("differ", err)

    def test_texenvmap_umodel_flat_matches_committed_grouped(self) -> None:
        """Rebake guard: umodel flat TexEnvMap exports must match group-qualified committed props."""
        export_root = Path("/tmp/fineage-wt-3065-night/.work")
        if not export_root.is_dir():
            self.skipTest("rebake export cache not present")
        repo_textures = TOOLS.parents[1] / "l2-unity/Assets/Resources/Data/Textures"
        pairs: tuple[tuple[str, str, str, str], ...] = (
            (
                "speaking2f_t",
                "umodel-export-18_22/speaking2f_t/TexEnvMap/spenv.props.txt",
                "speaking2f_t/TexEnvMap/Effect/spenv.props.txt",
                "18_22",
            ),
            (
                "FX_E_T",
                "umodel-export-18_20/FX_E_T/TexEnvMap/HighlightEnv01.props.txt",
                "FX_E_T/TexEnvMap/Cubes/HighlightEnv01.props.txt",
                "18_20",
            ),
        )
        for pkg, flat_rel, grouped_rel, tile in pairs:
            flat = export_root / flat_rel
            grouped = repo_textures / grouped_rel
            if not flat.is_file():
                self.skipTest(f"missing umodel flat export for tile {tile}: {flat}")
            if not grouped.is_file():
                self.fail(f"missing committed grouped props {grouped}")
            ok, err = guard.props_texts_materially_equal(
                pkg,
                flat.read_text(encoding="utf-8"),
                grouped.read_text(encoding="utf-8"),
            )
            self.assertTrue(ok, f"{pkg} tile {tile}: {err}")


if __name__ == "__main__":
    unittest.main()