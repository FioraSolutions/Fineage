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

Each rendered frame banks wall time; every **`1 / ReferenceFrameRate`** seconds consumed in the bank runs one reference tick: **`S1 += StepPerReferenceFrame`** (same phase rate as **`deltaSeconds × UnitsPerSecond`** averaged over time; identical to pre-#2348 `dev` at 60 Hz across 30/60/120 fps).

Half-wave wall time when `S1` resets at `S1 > F`: **`t ≈ F / UnitsPerSecond`**. Examples:

- `F = 1` → half-wave ≈ **0.333 s**, full S0 cycle ≈ **0.67 s** (matches old dev at 60 Hz).
- `F = 2` → half-wave ≈ **0.67 s**.

`sin(π·S1/F)`, target rotator, `MaxSwayAngle` in degrees — Clayton-shaped; retail binary not verified.

## Tests

`StaticMeshSwayFWindDeltaSecondsInterpretation` holds the numbers above for EditMode checks (not a second copy of the step math in assertions).

## Deco grass (`L2WorldWind`)

Separate path — not part of #2348.