# FX_E_T `de_fire_glow_s` — Combiner export (FX_E_T.utx)

Source: `ref/l2-interlude-client/Lineage II/textures/FX_E_T.utx` via `ExportClientPackages.java` → `/tmp/fx_e_t_dump/FX_E_T.utx.json`.

## Retail export (`export_index` 74, class **Combiner**, group **Flameset**)

| Property | Dump value |
|----------|------------|
| CombineOperation | `CO_Multiply (2)` |
| AlphaOperation | `AO_Use_Mask (0)` (class default; not serialized on export) |
| Material1 | `Texture'FX_E_T.Flameset.de_fire_glow'` |
| Material2 | `FadeColor'FX_E_T.Flameset.FadeColor0'` |
| Modulate2X | `true` (stored as `Modulate2X[0]` in package) |
| Mask / InvertMask / Modulate4X | defaults (`None` / `false` / `false`) |

`FadeColor0` (export 79): Color1 `(B=21,G=27,R=49,A=0)`, Color2 `(B=46,G=67,R=124,A=0)`, FadePeriod `0.4`, FadePhase `1`, ColorFadeType `FC_Sinusoidal (1)`, FallbackMaterial `Texture'FX_E_T.Flameset.de_fire_glow'`.

Props regenerated with `tools/interlude-extract/material_props.py` (enum bytes + `Combiner.uc` class defaults).

There is no `CO_FadeColor` on `Combiner` — fade is **Material2** of type `FadeColor` (`Engine.u/FadeColor.uc`).