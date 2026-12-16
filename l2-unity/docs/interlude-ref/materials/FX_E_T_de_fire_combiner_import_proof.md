# FX_E_T `de_fire_glow_s` — Material1 package from export outer chain

Source package: `textures/FX_E_T.utx` (dump via `tools/interlude-extract/export_client_packages.sh`).

## Export table (lossless JSON)

| Field | `de_fire_glow` (Texture) | `Flameset` (Package) | `de_fire_glow_s` (Combiner) |
|-------|--------------------------|----------------------|-----------------------------|
| `export_index` | 43 | 175 | 74 |
| `outer_index` | 176 | 0 | 176 |
| `outer` | `export:FX_E_T:175:Package:Flameset` | `none` | `export:FX_E_T:175:Package:Flameset` |

`de_fire_glow` lives under inner group **Flameset** inside top-level package **FX_E_T** — not a separate texture package name.

## Combiner property ref (from dump)

```
Material1.type = Object
Material1.ref = export:FX_E_T:43:Texture:de_fire_glow
```

Props token after `material_props.qualified_export_path` (run 2):

```
Material1 = Texture'FX_E_T.Flameset.de_fire_glow'
```

Committed corpus: `de_fire_glow_s.props.txt` has `Material2 = None` (1 of 6 committed Combiners). Full retail dump also lists `Material2 = FadeColor'FX_E_T.Flameset.FadeColor0'`. `Combiner.uc` does not define a None operand; `ResolveCombiner` throws when Material2 is missing (no white fallback).