#!/usr/bin/env python3
from __future__ import annotations

import sys
import unittest
from pathlib import Path

TOOLS = Path(__file__).resolve().parent
if str(TOOLS) not in sys.path:
    sys.path.insert(0, str(TOOLS))

import props_layout_guard as guard  # noqa: E402
from props_umodel_loss import overlay_umodel_none_loss, umodel_text_is_degraded_subset  # noqa: E402

UMODEL_COMBINER = """\
CombineOperation = CO_Multiply (2)
AlphaOperation = AO_Use_Mask (0)
Material1 = Texture'Flameset.de_fire_glow'
Material2 = None
Mask = None
InvertMask = false
Modulate2X = true
Modulate4X = false
FallbackMaterial = None
DefaultMaterial = None
SurfaceType = 0
bUseTextureAsHeat = false
HeatMaterial = None
"""

RETAIL_COMBINER = """\
CombineOperation = CO_Multiply (2)
AlphaOperation = AO_Use_Mask (0)
Material1 = Texture'FX_E_T.Flameset.de_fire_glow'
Material2 = FadeColor'FX_E_T.Flameset.FadeColor0'
Mask = None
InvertMask = false
Modulate2X = true
Modulate4X = false
FallbackMaterial = None
DefaultMaterial = None
SurfaceType = 0
bUseTextureAsHeat = false
HeatMaterial = None
"""


class PropsUmodelLossTests(unittest.TestCase):
    def test_degraded_subset_detects_fadecolor_loss(self) -> None:
        ok, err = umodel_text_is_degraded_subset(UMODEL_COMBINER, RETAIL_COMBINER)
        self.assertTrue(ok, err)

    def test_overlay_restores_material2(self) -> None:
        merged = overlay_umodel_none_loss(UMODEL_COMBINER, RETAIL_COMBINER)
        self.assertIn("FadeColor'FX_E_T.Flameset.FadeColor0'", merged)

    def test_layout_guard_accepts_umodel_flat_against_grouped(self) -> None:
        guard._ref_catalog.cache_clear()
        ok, err = guard.props_texts_materially_equal("FX_E_T", UMODEL_COMBINER, RETAIL_COMBINER)
        self.assertTrue(ok, err)


if __name__ == "__main__":
    unittest.main()