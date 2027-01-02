# Terrain deco grass wind (`TerrainInfo.DecoInfo` / `Env.int` [WIND])

## Retail data

| Source | Fields used |
|--------|-------------|
| `l2-unity/Assets/StreamingAssets/Data/Meta/World/env-wind.ini` | `DefaultWind`, `Direction`, `Speed=48`, `Accel=4` |
| `TerrainInfo.uc` `DecoInfo` | `OrigRotation`, `VertexPos`, `Distance`, `Speed`, `Accel` |
| Grass materials (`Shader Graphs/L2Grass`) | `_WindMovement`, `_Wind_Stength`, `_Sway_Intensity`, `_Y_Offset` (retail bake per material) |

StaticMesh `FWind::Sway` (#2037) is a separate path — see `staticmesh-sway-fwind.md`.

## Fineage mechanism (#2038)

| Piece | Role |
|-------|------|
| `L2DecoGrassWindEnv` | Parses committed `env-wind.ini`; missing/unparseable keys → `Debug.LogError`, wind disabled |
| `L2DecoGrassWindStep` | `GlobalState.CurrentSpeed` integrates toward env `Speed` at constant env `Accel`; per-spawn `DecoInfo` on `L2DecoInstance.WindDeco` |
| `L2DecoGrassWindSystem` | One tick per frame from `L2WorldWind` |
| `L2DecoGrassWindGlobals` | Scales material `_WindMovement` / `_Wind_Stength` by `CurrentSpeed / env.Speed` and env `Direction` (no authored scene multipliers) |
| `L2DecoInstancedRenderer` | `MaterialPropertyBlock` applies the same scale on instanced draws |

At retail `DefaultWind=true` and `Speed=48`, gust ratio is **1.0** — movement matches the material bake (e.g. `Darkelf_grass002` `_WindMovement` 1.5).

## Native RE gap

Interlude `Engine.dll` is Themida-packed; the exact native `DecoInfo` tick was not disassembled in this repo. If parity review needs binary confirmation, run Ghidra on an unpacked Interlude `Engine.dll` on Mac and locate `ATerrainInfo` decoration update (search for writes to `DecoInfo.Speed` / use of `Env.int` `[WIND]`). Document the function address in this file after RE.

## Mac extraction (env only)

When refreshing `env-wind.ini` from the retail client, decrypt `system/Env.int` with the usual Interlude client toolchain on Mac, then copy the **`[WIND]`** section verbatim (including `DefaultWind`, `Direction`, `Speed`, `Accel`) into:

`l2-unity/Assets/StreamingAssets/Data/Meta/World/env-wind.ini`