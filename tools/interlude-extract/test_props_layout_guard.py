#!/usr/bin/env python3
from __future__ import annotations

import sys
import tempfile
import unittest
from pathlib import Path

TOOLS = Path(__file__).resolve().parent
if str(TOOLS) not in sys.path:
    sys.path.insert(0, str(TOOLS))

import props_layout_guard as guard  # noqa: E402


class PropsLayoutGuardTests(unittest.TestCase):
    def test_prune_only_when_flat_matches_grouped(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            pkg = Path(tmp) / "FX_E_T"
            grouped_dir = pkg / "Shader" / "Flameset"
            grouped_dir.mkdir(parents=True)
            flat = pkg / "Shader" / "de_fire_glow_shader.props.txt"
            grouped = grouped_dir / "de_fire_glow_shader.props.txt"
            body = b"Diffuse = Texture'foo'\n"
            flat.write_bytes(body)
            grouped.write_bytes(body)
            rel = Path("Shader") / flat.name
            self.assertTrue(guard.prune_flat_duplicate_if_grouped(pkg, rel))
            self.assertFalse(flat.exists())

    def test_prune_refuses_different_material_data(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            pkg = Path(tmp) / "FX_E_T"
            grouped_dir = pkg / "Shader" / "Flameset"
            grouped_dir.mkdir(parents=True)
            flat = pkg / "Shader" / "de_fire_glow_shader.props.txt"
            grouped = grouped_dir / "de_fire_glow_shader.props.txt"
            flat.write_text("A=1\n", encoding="utf-8")
            grouped.write_text("B=2\n", encoding="utf-8")
            rel = Path("Shader") / flat.name
            with self.assertRaises(SystemExit):
                guard.prune_flat_duplicate_if_grouped(pkg, rel)
            self.assertTrue(flat.is_file())


if __name__ == "__main__":
    unittest.main()