# StaticMesh actor sway (`FWind::Sway` / `UStaticMesh`)

## Source search (2026-12-16)

| Attempt | Result |
|---------|--------|
| Interlude `engine.dll` | Themida-packed; `0x10588960` not disassemblable here. |
| H5 `~/Projects/l2-ref/h5/` | No `engine.dll` (installer only). |
| Clayton [`WindSway.cs`](https://github.com/claytonhmagalhaess/l2unity/blob/793413f46b84a67a1f41c26c75e923d232127f92/l2unity/Assets/L2Web/Scripts/Render/WindSway.cs) | `S1 += 0.05` per drawn frame; Unity `StepRate = 60`. |

## Fineage #2348 (Nikita — dev 60 Hz in seconds)

Pre-#2348 **`dev`** used a **fixed 60 Hz** sway clock: each tick added **`0.05`** to `S1` (same increment Clayton documents per call). That made `Frequency = 1` bushes cycle in about **0.67 s** at 60 Hz, but the rate was wrong at other frame rates.

**Prod (`L2StaticMeshSwayStep`):**

| Constant | Value |
|----------|--------|
| `StepPerReferenceFrame` | `0.05f` |
| `ReferenceFrameRate` | `60f` |
| `UnitsPerSecond` | `3f` (`0.05 × 60`) |

Each rendered frame calls `FWind::Sway` once with that frame’s wall-clock `deltaSeconds`. Phase rate **`UnitsPerSecond`** (3 S1 units/s): integrate wall time in **`ElapsedSeconds`** (double), set folded **`S1`** from `ElapsedSeconds × UnitsPerSecond mod F`, and apply **`S0`/`S2` updates in O(1)** when half-wave count increases (same outcome as `S1 += deltaSeconds × UnitsPerSecond` with modulo fold, without per-tick loops or 60 Hz banking). Smooth every frame at any fps; 600 s hitches do not spin on `Math.Sin`.

Half-wave wall time when `S1` crosses `F`: **`t ≈ F / UnitsPerSecond`**. Examples:

- `F = 1` → half-wave ≈ **0.333 s**, full S0 cycle ≈ **0.67 s** (matches old dev at 60 Hz).
- `F = 2` → half-wave ≈ **0.67 s**.

`sin(π·S1/F)`, target rotator, `MaxSwayAngle` in degrees — Clayton-shaped; retail binary not verified.

## Tests

`StaticMeshSwayFWindDeltaSecondsInterpretation` holds the numbers above for EditMode checks (not a second copy of the step math in assertions).

## Deco grass (`TerrainInfo.DecoInfo` / `L2Grass`)

Separate path from `FWind::Sway` — not part of #2348. See **`deco-grass-wind-decoinfo.md`** (#2038).

| Piece | Role |
|-------|------|
| `env-wind.ini` | `[WIND]` `DefaultWind`, `Direction`, `Speed=48`, `Accel=4` |
| `L2DecoGrassWindStep` / `L2DecoGrassWindSystem` | Gust integration; `L2DecoInstance.WindDeco` per spawn |
| `L2DecoGrassWindGlobals` | Material `_WindMovement` / `_Wind_Stength` × `CurrentSpeed / Speed`, env direction |
| `L2WorldWind` | Ticks system + pushes globals |
| `L2DecoInstancedRenderer` | `MaterialPropertyBlock` on instanced draws |

Reference material: `Darkelf_grass002.mat` — `_WindMovement` 1.5, `_Wind_Stength` 0.06 at full retail gust (`Speed=48`).