# Water — original Interlude chain and the Fineage path

Values below come from the committed map dump
(`l2-unity/docs/interlude-ref/world/maps/17_25.unr.json.gz`), the committed props corpus
(`Data/Textures/FX_E_T/**.props.txt`) and the lossless Cruma property dump of `FX_E_T.utx`
(kept outside git on the extraction machine, `.work/lobby-extract/property-dumps/FX_E_T.utx.json`).
No package binary or decrypted data is committed; only values.

## 1. How the sea is placed (17_25, human fighter start, Talking Island shore)

The sea is **not** a StaticMesh and not a `FluidSurfaceInfo`. It is one `WaterVolume` brush whose
polys carry the material `FX_E_T.WaterSurfaceShaderSet.WaterShader01` (map import 212).

| Field | Value |
|---|---|
| Actor | `WaterVolume0` (export 32), Brush `Model269` |
| Location | (-98304, 262144, -3776) |
| PrePivot | (-16384.0078, 16384.0156, 503.99292) |
| Brush box | ±16384 × ±16384 × ±500 UU (one whole tile) |
| Top face | z = -3779.99 UU, normal +Z, Base (-16384, 16384, 500), TextureU (1,0,0), TextureV (0,1,0) |
| Rotation / scale | 0 / 1 |

Same `WaterVolume` + `WaterShader01` on 37 of 38 water tiles; `21_22` uses `ssq_water_01sh`.
No `FluidSurfaceInfo` is imported by any of the 153 dumped maps; there is no shore-foam mesh and
no wave emitter in 17_25 (its 4 Emitters are `fly_smoke`/`star01` ambience). The shore-wave sound is
an `AmbientSoundObject`, independent of the surface.

UV rule (UE2 BSP / FPoly): `u = (P - Base) . TextureU / MaterialUSize`,
`v = (P - Base) . TextureV / MaterialVSize`. For WaterShader01 MaterialUSize = USize of the texture
at the end of the Diffuse chain = `ocean011` = 256. So **one ocean tile per 256 UU (≈ 4.9 m)**,
128 tiles across a map tile.

## 2. WaterShader01 material chain (exact props)

```
Shader WaterShader01
  Diffuse  = Combiner reflection
  Opacity  = Texture base1                   8x8, constant RGBA (43,57,60,150)
  OutputBlending OB_Normal, TwoSided false, ZWrite false, AlphaTest false, AlphaRef 0,
  ModulateStaticLighting2X true, PerformLightingOnSpecularPass true

Combiner reflection  CO_Add_With_Mask_Modulation (6), AO_Multiply (1)
  Material1 = TexOscillator TexOscillator0
  Material2 = Combiner com
Combiner com         CO_Add (3), AO_Multiply (1)
  Material1 = Combiner ocn_s,  Material2 = Texture base1
Combiner ocn_s       CO_Multiply (2), AO_Use_Mask (0)
  Material1 = TexOscillatorTriggered ocean-s    (umodel prints None: it cannot read this class)
  Material2 = TexOscillator TexOscillator0

TexOscillator TexOscillator0
  U/V OscillationRate 0.1, Phase 0.1, Amplitude 0.05, Type OT_Pan, U/VOffset 0,
  TexCoordSource TCS_NoChange, Material = ocean011
TexOscillatorTriggered ocean-s   (lossless dump only)
  StopAfterPeriod 0.05, VOscillationRate 0.05, VOscillationPhase 0.3, VOscillationAmplitude 0.05,
  UOscillationType OT_StretchRepeat (2), U/VOffset 10, Material = ocn_rot
TexRotator ocn_rot   TR_FixedRotation, Rotation Yaw 4096 (1/16 turn), Material = ocean011

Texture ocean011 .. ocean030   256x256, AnimNext chain, ocean011 MaxFrameRate 9.0, TotalFrameNum 20
```

So the original sea moves three ways:

1. **Flipbook**: 20 frames (`ocean011..030`) at **9 fps** (2.2 s loop) — the main motion.
2. **Sway**: TexOscillator0 pans both axes `0.05 * sin(2π(0.1 + 0.1 t))` tiles (10 s period,
   ±0.05 tile ≈ ±13 UU).
3. **Second layer**: `ocean-s` → `ocn_rot` (rotated 22.5°), V pan frozen after 1 s
   (`StopAfterPeriod / rate = 1 s`), at t = 1 V offset 0.040451 (live capture).

Color = `saturate((c0*c1 + base1 + c0.a*base1.a*c1) * BSPAmbient * 2)`, alpha = `base1.a` = 150/255.

Oscillator formula (verified by the live `ocean-s` capture): OT_Pan offset
`amp * sin(2π(phase + rate t))`; U/VOffset are not added to an OT_Pan translation.

Other water chains in FX_E_T (all through the same evaluator):

| Material | Diffuse | Motion |
|---|---|---|
| `WaterShaderPan01` | TexPanner1 → Water02 | PanRate 0.2, yaw 0 (+U) |
| `ssq_water_01sh` | TexOscillator ssq_water_01_tex → SSQ_water_01 | same oscillator values as TexOscillator0; Opacity Water01 |
| `elf_water_01sh` | elf_fallwater02, TwoSided | SpecMask panner elf_water_01 PanRate 0.2 |
| `WaterFinal` | FinalBlend FB_AlphaBlend, ZWrite true → Water02 | static; imported by 17_18, 18_17, 19_16, 20_22, 20_25, 21_19, 21_21, 23_22 |
| `variableWaterC/C2/C3` | Diffuse = reflection, Specular = WaterCcomb (ConstantColor × ocean-s, Modulate2X) | imported by none of the 153 dumped maps |

## 3. Waterfalls

Waterfalls are StaticMeshes with TwoSided Shader chains whose Diffuse/Opacity are TexPanners over
`fallwater.*` sheets, e.g. `evil_fallwater01_pan` PanRate 1.1, `darkfallwater01_pan` 1.3,
`evil_fallwater02_pan` 0.7, `fx_e_waterpan` 0.7, `anghel_fall_pan01` 0.3, `elf_water_01` 0.2 (yaw 0
= +U along the fall). `waterfall001_shader` is OB_Brighten (additive), TwoSided. They render through
the generic `L2Ue2Chain` path (CPU `SampleUv` ticks `_ST`). There are none in 17_25.

## 4. Sand shore

The beach is **terrain layers**, not decals or meshes. `TerrainInfo0` of 17_25 has 10 layers, each
`Texture` + its own 8-bit `AlphaMap` (TEXMAPAXIS_XY):

| # | Texture | AlphaMap | UScale/VScale | Scale (UU per texel) |
|---|---|---|---|---|
| 0 | T_texture.Base | T_texture.layer0 | 1 | 128 |
| 1 | T_sland.SL_G | 17_25_G1 | 1 | 32 |
| 2 | T_sland.SL_S3 | 17_25_S3 | 1 | 32 |
| 3 | T_sland.SL_WR | 17_25_WR | 2 | 32 |
| 4 | T_sland.SL_S6 | 17_25_S | 1 | 32 |
| 5 | T_sland.SL_G3 | 17_25_G | 1 | 32 |
| 6 | T_sland.SL_G2 | 17_25_G2 | 1 | 32 |
| 7 | T_sland.SL_S1 | 17_25_S2 | 1.5 | 64 |
| 8 | T_sland.SL_R1 | 17_25_R | 1 | 32 |
| 9 | T_sland.SL_C | 17_25_C | 1.5 | 32 |

`SL_S*` are the sand layers, `SL_WR` the wet-rock/shore layer, `SL_G*` grass. They blend by their
alpha maps in layer order. Terrain is a separate task.

## 5. What Fineage had and what was dropped

- Shader `L2/World/WaterModulate2X` (`L2WaterCommon.hlsl`) already emulated the WaterShader01 stages,
  the 9 fps flipbook atlas and both oscillators; `L2WaterMaterial` binds it from the props chain.
- **Root cause of the flat static sea**: `L2InterludeWaterVolumes` wrote brush texel coordinates
  (no division by MaterialUSize, world vertex minus local Base). UVs were up to ~250000: the 256-px
  ocean tile repeated every 1 UU (2 cm), the GPU sampled the smallest mip (one average colour) and
  float precision ate the fractional part, so the flipbook and sway were invisible.
  History: 2026-11-22 `4f279f9010` (#1739) and `46a139d88a` (#1748) created the water quads bound to
  SpeedTree8 (flat colour); `214cbceffc` (#2018, 2026-12-06) moved them to the water shader with the
  texel UVs.
- The CPU oscillator (`ApplyOsc`) used `sin(rate t + phase)` (radians), the GPU sheet path copied it,
  and the atlas path used a hard-coded TexOscillator0 with the captured formula — two formulas.
- The atlas lookup took `frac(uv)` before sampling, so every tile edge dropped to the smallest mip.
- The water shader does not depend on `L2FxCompositorRendererFeature` (single UniversalForwardOnly
  unlit pass), so the UltraLow renderer gap does not affect it.

## 6. Current path

- `L2BrushTexCoords.Project/ProjectUe` — the one FPoly projection, used by the BSP builder, the sky
  dome and the water builder. Divisor = original U/V size (`TrySourceSize`: source PNG = mip 0).
- `L2InterludeWaterVolumes.TryBuildTile` — the one water bake; `L2WaterMaterialCli.TryMaterialTexelSize`
  gives the divisor through the same texture resolver that binds the material.
- `L2Ue2MaterialChain.ApplyOsc` (CPU) = `L2_Ue2OscAxis` (GPU); the atlas TexOscillator0 layer runs
  from the material's `_Osc*` props.
- Guards: `L2WaterVolumeUvEditModeTests`, `scripts/check-water-materials.py` (texel UVs fail CI),
  `Oscillator_pan_matches_the_live_ocean_s_capture`.

## 7. Not done yet

- `ocean-s` / `ocn_rot` and the 9 fps / 20-frame flipbook are constants in `L2WaterCommon.hlsl`:
  their props (TexOscillatorTriggered, Texture AnimNext/MaxFrameRate) are not in the props corpus.
  Adding Texture/TexOscillatorTriggered props to the corpus would make them data.
- OT_Stretch semantics are not verified by a capture (only `Orc_Dgn_floor03_Oscil` uses it).
- No specular/env reflection on the Interlude sea (WaterShader01 has no Specular slot; the
  `variableWaterC*` chains with a Specular combiner are imported by none of the 153 dumped maps).
