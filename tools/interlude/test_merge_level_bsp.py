#!/usr/bin/env python3
"""Unit tests for tools/interlude/merge_level_bsp.py (#2298 / #2333).

Synthetic mini .t3d fixtures only — always run on CI (no extract dir, no skip).
"""

from __future__ import annotations

import re
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
MERGE = REPO / "tools/interlude/merge_level_bsp.py"
FIXTURES = Path(__file__).resolve().parent / "fixtures" / "merge_level_bsp"

_PF_INVISIBLE = 1
_PF_NOT_SOLID = 8
_PF_PORTAL = 67108864
_PF_FAKE_BACKDROP = 128

_POLY = """          Begin Polygon Texture={tex} Flags={flags}
             Origin   +0000001.000000,+0000000.000000,+0000000.000000
             Normal   +0000000.000000,+0000000.000000,+0000001.000000
             TextureU +0000001.000000,+0000000.000000,+0000000.000000
             TextureV +0000000.000000,+0000001.000000,+0000000.000000
             Vertex   +0000100.000000,+0000100.000000,+0000100.000000
             Vertex   +0000110.000000,+0000100.000000,+0000100.000000
             Vertex   +0000100.000000,+0000110.000000,+0000100.000000
          End Polygon
"""


def _brush(
    name: str,
    *,
    csg: str = "CSG_Add",
    tex: str = "Some_Package.floor01",
    flags: int = 0,
    loc: tuple[float, float, float] = (1000.0, 2000.0, 3000.0),
    extra_polys: str = "",
    model_name: str | None = None,
    brush_ref: str = "",
) -> str:
    lx, ly, lz = loc
    poly = _POLY.format(tex=tex, flags=flags)
    mname = model_name or f"Model_{name}"
    ref_line = f"    Brush=Model'{brush_ref}'\n" if brush_ref else ""
    return (
        f"Begin Actor Class=Brush Name={name}\n"
        f"    CsgOper={csg}\n"
        f"    Location=(X={lx},Y={ly},Z={lz})\n"
        f"{ref_line}"
        f"    Begin Brush Name={mname}\n"
        f"       Begin PolyList\n"
        f"{poly}{extra_polys}"
        f"       End PolyList\n"
        f"    End Brush\n"
        f"    PrePivot=(X=0.000000,Y=0.000000,Z=0.000000)\n"
        f"End Actor\n"
    )


def _run_merge(
    authored: Path,
    compiled: Path,
    out: Path,
    *extra_args: str,
) -> subprocess.CompletedProcess[str]:
    return subprocess.run(
        [
            sys.executable,
            str(MERGE),
            "--authored",
            str(authored),
            "--compiled",
            str(compiled),
            "--out",
            str(out),
            *extra_args,
        ],
        cwd=REPO,
        capture_output=True,
        text=True,
    )


def _world_shell_subtract(name: str = "BrushShell") -> str:
    """CSG_Subtract whose world X span is exactly ±327680 (location == prepivot)."""
    poly = (
        "          Begin Polygon Texture=Engine.AntiPortal Flags=0\n"
        "             Origin   +0000001.000000,+0000000.000000,+0000000.000000\n"
        "             Normal   +0000000.000000,+0000000.000000,+0000001.000000\n"
        "             TextureU +0000001.000000,+0000000.000000,+0000000.000000\n"
        "             TextureV +0000000.000000,+0000001.000000,+0000000.000000\n"
        "             Vertex   -327680.000000,+0000100.000000,+0000100.000000\n"
        "             Vertex   +327680.000000,+0000100.000000,+0000100.000000\n"
        "             Vertex   +0000000.000000,+0000110.000000,+0000100.000000\n"
        "          End Polygon\n"
    )
    return (
        f"Begin Actor Class=Brush Name={name}\n"
        f"    CsgOper=CSG_Subtract\n"
        f"    Location=(X=0.0,Y=0.0,Z=0.0)\n"
        f"    Begin Brush Name=Model_{name}\n"
        f"       Begin PolyList\n"
        f"{poly}"
        f"       End PolyList\n"
        f"    End Brush\n"
        f"    PrePivot=(X=0.000000,Y=0.000000,Z=0.000000)\n"
        f"End Actor\n"
    )


class MergeLevelBspSyntheticTests(unittest.TestCase):
    def test_happy_path_sky_first_omits_sky_subtract_and_filters_poly_flags(self) -> None:
        authored = FIXTURES / "authored_happy.t3d"
        compiled = FIXTURES / "compiled_happy.t3d"
        with tempfile.TemporaryDirectory() as td:
            out = Path(td) / "merged.t3d"
            proc = _run_merge(authored, compiled, out)
            self.assertEqual(0, proc.returncode, proc.stderr + proc.stdout)
            text = out.read_text(encoding="utf-8")
            names = re.findall(r"^Begin Actor Class=Brush Name=(\S+)$", text, re.M)
            self.assertEqual(["BrushSkyA", "BrushSkyB", "BrushWorld"], names)
            self.assertNotIn("BrushSkySubtract", names)
            self.assertNotRegex(text, r"^\s+CsgOper=CSG_Subtract", re.M)
            world = re.search(
                r"Begin Actor Class=Brush Name=BrushWorld\b[\s\S]*?^End Actor",
                text,
                re.M,
            )
            self.assertIsNotNone(world)
            polys = re.findall(r"Begin Polygon Texture=(\S+) Flags=(\d+)", world.group(0))
            self.assertEqual(1, len(polys))
            self.assertEqual(("World.Tile.floor", "0"), polys[0])

    def test_partition_overlap_authored_sky_and_compiled_world_fails(self) -> None:
        sky = _brush("BrushDup", tex="L2_Skies.Field.Sky01")
        world_auth = _brush("BrushFloor", tex="World.Tile.floor")
        authored_text = sky + world_auth
        compiled_text = _brush("BrushDup", tex="World.Tile.floor") + _brush(
            "BrushOther", tex="World.Tile.floor"
        )
        with tempfile.TemporaryDirectory() as td:
            td_path = Path(td)
            authored = td_path / "a.t3d"
            compiled = td_path / "c.t3d"
            out = td_path / "out.t3d"
            authored.write_text(authored_text, encoding="utf-8")
            compiled.write_text(compiled_text, encoding="utf-8")
            proc = _run_merge(authored, compiled, out)
            self.assertNotEqual(0, proc.returncode)
            self.assertIn("partition", proc.stderr.lower() + proc.stdout.lower())
            self.assertIn("BrushDup", proc.stderr + proc.stdout)

    def test_world_shell_actor_excluded_from_compiled_world(self) -> None:
        sky = _brush("BrushSkyA", tex="L2_Skies.Field.Sky01")
        shell = _world_shell_subtract()
        compiled = _brush("BrushBuild", tex="World.Tile.floor")
        with tempfile.TemporaryDirectory() as td:
            td_path = Path(td)
            authored = td_path / "a.t3d"
            compiled_path = td_path / "c.t3d"
            out = td_path / "out.t3d"
            authored.write_text(sky + shell, encoding="utf-8")
            compiled_path.write_text(compiled, encoding="utf-8")
            proc = _run_merge(authored, compiled_path, out)
            self.assertEqual(0, proc.returncode, proc.stderr + proc.stdout)
            text = out.read_text(encoding="utf-8")
            self.assertNotRegex(text, r"Name=BrushShell\b")

    def test_all_invisible_world_polys_omit_actor(self) -> None:
        sky = _brush("BrushSkyA", tex="L2_Skies.Field.Sky01")
        compiled = _brush("BrushWorld", tex="World.Tile.floor", flags=_PF_INVISIBLE)
        with tempfile.TemporaryDirectory() as td:
            td_path = Path(td)
            authored = td_path / "a.t3d"
            compiled_path = td_path / "c.t3d"
            out = td_path / "out.t3d"
            authored.write_text(sky, encoding="utf-8")
            compiled_path.write_text(compiled, encoding="utf-8")
            proc = _run_merge(authored, compiled_path, out)
            self.assertEqual(0, proc.returncode, proc.stderr + proc.stdout)
            world_polys = re.findall(
                r"Begin Actor Class=Brush Name=BrushWorld[\s\S]*?End Actor",
                out.read_text(encoding="utf-8"),
                re.M,
            )
            self.assertEqual([], world_polys)

    def test_portal_poly_dropped_visible_poly_kept(self) -> None:
        sky = _brush("BrushSkyA", tex="L2_Skies.Field.Sky01")
        compiled = _brush(
            "BrushWorld",
            tex="World.Tile.floor",
            flags=_PF_PORTAL,
            extra_polys=_POLY.format(tex="World.Tile.floor", flags=0),
        )
        with tempfile.TemporaryDirectory() as td:
            td_path = Path(td)
            authored = td_path / "a.t3d"
            compiled_path = td_path / "c.t3d"
            out = td_path / "out.t3d"
            authored.write_text(sky, encoding="utf-8")
            compiled_path.write_text(compiled, encoding="utf-8")
            proc = _run_merge(authored, compiled_path, out)
            self.assertEqual(0, proc.returncode, proc.stderr + proc.stdout)
            world = re.search(
                r"Begin Actor Class=Brush Name=BrushWorld\b[\s\S]*?^End Actor",
                out.read_text(encoding="utf-8"),
                re.M,
            )
            self.assertIsNotNone(world)
            self.assertEqual(1, len(re.findall(r"Begin Polygon", world.group(0))))


    def test_not_solid_world_poly_renders_through_merge(self) -> None:
        sky = _brush("BrushSkyA", tex="L2_Skies.Field.Sky01")
        compiled = _brush("BrushCarpet", tex="Castle_Kent_t.Kent_capet_m", flags=_PF_NOT_SOLID)
        with tempfile.TemporaryDirectory() as td:
            td_path = Path(td)
            authored = td_path / "a.t3d"
            compiled_path = td_path / "c.t3d"
            out = td_path / "out.t3d"
            authored.write_text(sky + compiled, encoding="utf-8")
            compiled_path.write_text(compiled, encoding="utf-8")
            proc = _run_merge(authored, compiled_path, out)
            self.assertEqual(0, proc.returncode, proc.stderr + proc.stdout)
            text = out.read_text(encoding="utf-8")
            self.assertIn("Begin Actor Class=Brush Name=BrushCarpet", text)
            self.assertIn("Texture=Castle_Kent_t.Kent_capet_m Flags=8", text)

    def test_not_solid_antiportal_and_l2_etc_textures_filtered_by_merge(self) -> None:
        sky = _brush("BrushSkyA", tex="L2_Skies.Field.Sky01")
        compiled = _brush(
            "BrushMixed",
            tex="World.AntiPortal.Cap",
            flags=_PF_NOT_SOLID,
            extra_polys=(
                _POLY.format(tex="L2_ETC_Textures.PortalSheet", flags=_PF_NOT_SOLID)
                + _POLY.format(tex="Castle_Kent_t.Kent_capet_m", flags=_PF_NOT_SOLID)
            ),
        )
        compiled_only_etc = _brush(
            "BrushOnlyEtc",
            tex="l2_etc_textures.HiddenCap",
            flags=_PF_NOT_SOLID,
        )
        with tempfile.TemporaryDirectory() as td:
            td_path = Path(td)
            authored = td_path / "a.t3d"
            compiled_path = td_path / "c.t3d"
            out = td_path / "out.t3d"
            authored.write_text(sky + compiled + compiled_only_etc, encoding="utf-8")
            compiled_path.write_text(compiled + compiled_only_etc, encoding="utf-8")
            proc = _run_merge(authored, compiled_path, out)
            self.assertEqual(0, proc.returncode, proc.stderr + proc.stdout)
            text = out.read_text(encoding="utf-8")
            self.assertNotIn("AntiPortal", text)
            self.assertNotIn("L2_ETC_Textures", text)
            self.assertNotIn("l2_etc_textures", text)
            self.assertNotIn("Begin Actor Class=Brush Name=BrushOnlyEtc", text)
            world = re.search(
                r"Begin Actor Class=Brush Name=BrushMixed\b[\s\S]*?^End Actor",
                text,
                re.M,
            )
            self.assertIsNotNone(world)
            self.assertEqual(1, len(re.findall(r"Begin Polygon", world.group(0))))
            self.assertIn("Castle_Kent_t.Kent_capet_m", world.group(0))

    def test_keep_authored_exports_restores_model_name_and_retains_unrendered_brushes(self) -> None:
        sky = _brush("BrushSkyA", tex="L2_Skies.Field.Sky01", model_name="Model10")
        sky_sub = _brush("BrushSkySub", csg="CSG_Subtract", tex="L2_Skies.Field.Sky01", model_name="Model11")
        shell = _world_shell_subtract("BrushShell")
        portal_authored = _brush("BrushPortal", tex="World.Tile.floor", flags=_PF_PORTAL, model_name="Model12")
        world_authored = _brush("BrushWorld", tex="World.Tile.floor", model_name="Model42")
        world_compiled = _brush(
            "BrushWorld",
            tex="World.Tile.floor",
            model_name="Model500_BrushWorld",
            brush_ref="Model500_BrushWorld",
        )
        portal_compiled = _brush("BrushPortal", tex="World.Tile.floor", flags=_PF_PORTAL, model_name="Model500_BrushPortal")
        with tempfile.TemporaryDirectory() as td:
            td_path = Path(td)
            authored = td_path / "a.t3d"
            compiled_path = td_path / "c.t3d"
            out = td_path / "out.t3d"
            authored.write_text(sky + sky_sub + shell + portal_authored + world_authored, encoding="utf-8")
            compiled_path.write_text(world_compiled + portal_compiled, encoding="utf-8")
            proc = _run_merge(authored, compiled_path, out, "--keep-authored-exports")
            self.assertEqual(0, proc.returncode, proc.stderr + proc.stdout)
            text = out.read_text(encoding="utf-8")
            names = re.findall(r"^Begin Actor Class=Brush Name=(\S+)$", text, re.M)
            self.assertEqual(["BrushSkyA", "BrushWorld", "BrushSkySub", "BrushShell", "BrushPortal"], names)
            world = re.search(
                r"Begin Actor Class=Brush Name=BrushWorld\b[\s\S]*?^End Actor",
                text,
                re.M,
            )
            self.assertIsNotNone(world)
            self.assertIn("Begin Brush Name=Model42", world.group(0))
            self.assertIn("Brush=Model'Model42'", world.group(0))
            self.assertNotIn("Model500_BrushWorld", world.group(0))

    def test_restore_authored_model_name_raises_on_missing_or_malformed(self) -> None:
        sys.path.insert(0, str(MERGE.parent))
        import merge_level_bsp as mlb

        authored = _brush("BrushA", model_name="Model7")
        compiled = _brush("BrushA", model_name="Model500_BrushA", brush_ref="Model500_BrushA")
        restored = mlb.restore_authored_model_name(compiled, authored)
        self.assertIn("Begin Brush Name=Model7", restored)
        self.assertIn("Brush=Model'Model7'", restored)

        with self.assertRaises(ValueError):
            mlb.restore_authored_model_name(compiled, None)
        with self.assertRaises(ValueError):
            mlb.restore_authored_model_name(compiled, authored.replace("Begin Brush Name=Model7", "Begin Brush"))
        with self.assertRaises(ValueError):
            mlb.restore_authored_model_name(compiled.replace("Begin Brush Name=Model500_BrushA", "Begin Brush"), authored)

if __name__ == "__main__":
    unittest.main()