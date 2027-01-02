#!/usr/bin/env python3
"""Unit tests for #2016 deco density mask reader guard."""
from __future__ import annotations

import contextlib
import importlib.util
import io
import sys
import tempfile
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
GUARD_PATH = REPO / "scripts/check-deco-density-mask-reader.py"


def load_guard():
    spec = importlib.util.spec_from_file_location("check_deco_density_mask_reader", GUARD_PATH)
    mod = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    sys.modules[spec.name] = mod
    spec.loader.exec_module(mod)
    return mod


class DecoDensityMaskReaderGuardTests(unittest.TestCase):
    def test_live_repo_passes(self) -> None:
        guard = load_guard()
        self.assertEqual(0, guard.main())

    def test_forbidden_read_alpha_fails(self) -> None:
        guard = load_guard()

        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            domain = root / "l2-unity/Assets/Scripts/Fineage.Domain/World"
            domain.mkdir(parents=True)
            (domain / "L2DecoMapReader.cs").write_text(
                "class X { byte[] PackTopDownGrayscaleMask() { return null; } "
                "byte GrayscaleMaskSample() { return 0; } }",
                encoding="utf-8",
            )
            (domain / "L2DecoArchiveBakeCore.cs").write_text(
                "class Y { void ReadGrayscaleMaskFile() {} PackTopDownGrayscaleMask(); }",
                encoding="utf-8",
            )
            bad = domain / "L2DecoFoo.cs"
            bad.write_text("void ReadAlpha() { var a = pixels[i].a; }", encoding="utf-8")

            old_repo = guard.REPO
            old_domain = guard.DOMAIN_DECO
            try:
                guard.REPO = root
                guard.DOMAIN_DECO = domain
                guard.READER = domain / "L2DecoMapReader.cs"
                guard.BAKE_CORE = domain / "L2DecoArchiveBakeCore.cs"
                with contextlib.redirect_stderr(io.StringIO()):
                    self.assertEqual(1, guard.main())
            finally:
                guard.REPO = old_repo
                guard.DOMAIN_DECO = old_domain
                guard.READER = old_repo / "l2-unity/Assets/Scripts/Fineage.Domain/World/L2DecoMapReader.cs"
                guard.BAKE_CORE = old_repo / "l2-unity/Assets/Scripts/Fineage.Domain/World/L2DecoArchiveBakeCore.cs"


if __name__ == "__main__":
    unittest.main()