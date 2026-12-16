# StaticMesh actor sway (`FWind::Sway` / `UStaticMesh`)

## Source search (2026-12-16, ~20 min)

| Attempt | Result |
|---------|--------|
| **(a) Interlude `engine.dll`** | `~/Projects/l2-ref/interlude/Lineage II/system/engine.dll` — Themida-packed; VA `0x10588960` not valid code (see run 1 report). **No export table symbol** `?Sway@FWind@@` (packed blob). |
| **(a) H5 client** | `~/Projects/l2-ref/h5/` — **no `engine.dll`** (only installer `ISSetup.dll`; decrypted/extracted trees hold `.u` / `.dat`, not UE2 render DLLs). **Not used as sway source.** |
| **(a) All DLLs under `~/Projects/l2-ref`** | 24 DLLs scanned (Interlude `system/*.dll` + H5 installer). **No** `FWind::Sway` / `Sway` export on `Engine.dll`/`Core.dll`/`D3DDrv.dll`; `Window.dll` false-positives on `FWindow*`. |
| **(b) Clayton `l2unity`** | Public [`WindSway.cs`](https://github.com/claytonhmagalhaess/l2unity/blob/793413f46b84a67a1f41c26c75e923d232127f92/l2unity/Assets/L2Web/Scripts/Render/WindSway.cs) — **verbatim formula** (Portuguese header): |

```text
RenderStaticMesh … chama FWind::Sway (0x10588960) …
Rotation = Orig + (R - Orig) * sin(pi S1 / F)
S1 = float(S1 + 0,05); se S1 > F: S1 = 0, S0 = -S0, S2 = 0,5 M (appSRand() - 0,5)
O passo e por quadro desenhado (nao por segundo)
```

C# implementation: `s1 = (float)(s1 + 0.05);` per `Step` call; Unity `Tick` accumulates **`StepRate = 60`** Hz (`acc * 60` steps). **Clayton does not use `DeltaSeconds` for S1.**

| Confirmed without disasm | Source |
|--------------------------|--------|
| Mesh fields | `ExportStaticMeshSway.java` / TSV — e.g. `Aden_gardengrass003`: `Frequency=1`, `MaxSwayAngle=1` |
| `FWind` struct | `GameEngine.uc` lines 18–27 — includes `DeltaSeconds` (decompile under `l2-ref/interlude/decompiles/.../Engine.u/GameEngine.uc`) |
| Rotator scale | 65536/turn; Clayton uses `m * 182` |

## Fineage choice (run 2+, #2348)

**Retail `Engine.dll` disasm unavailable (Themida).** Clayton’s published path is **+0.05 per sway invocation per drawn frame** (fps-dependent unless normalized).

Fineage **intentionally diverges** for fps-stable play:

- `L2StaticMeshSwayStep.Step(..., deltaSeconds)` → **`S1 += deltaSeconds`**
- **`Frequency` treated as half-wave duration in seconds** (reset when `S1 > Frequency`)
- `sin(π·S1/F)`, target rotator, `MaxSwayAngle` in degrees — still Clayton-shaped; **not verified** in retail binary

**Needs visual side-by-side with Interlude retail** to confirm period/amplitude. Do not treat EditMode expectations as ground truth from the client.

## Behavioral tests

Expectations live in `StaticMeshSwayFWindDeltaSecondsInterpretation` (values **derived from the DeltaSeconds interpretation above**, not from Clayton’s `+0.05`/frame).

## Deco grass (`L2WorldWind`)

Separate shader path — not fixed here; possible tick/unit mismatch worth a separate audit.