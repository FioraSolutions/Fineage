# StaticMesh actor sway (`FWind::Sway` / `UStaticMesh`)

## Binary (`Engine.dll`, Interlude retail)

| Item | Value |
|------|--------|
| Path | `Lineage II/system/engine.dll` (local: `~/Projects/l2-ref/interlude/...`) |
| `ImageBase` | `0x10300000` (PE32; matches [L2AssetPipeline FINDINGS](https://github.com/jota2rz/L2AssetPipeline/blob/main/docs/FINDINGS.md)) |
| Sections | One large packed region + `.rsrc` / `.idata` / **`Themida`** — no plain `.text` export |
| Clayton cite `FUN_10588960` / VA `0x10588960` | File offset `0x288960`: repeating `37 88 5f 03` pattern; Capstone decodes as `aaa` / `mov byte [edi+3], bl` — **not** valid `FWind::Sway` code on this binary |

**Conclusion:** `FWind::Sway` cannot be disassembled from the shipped Interlude `Engine.dll` on this machine without unpacking Themida. Do not treat Ghidra notes tied to `0x10588960` as verified on retail.

## Script / data (confirmed without Engine.dll)

| Source | What is confirmed |
|--------|-------------------|
| `tools/interlude-extract/ExportStaticMeshSway.java` + client `.usx` | Per-mesh `bSwayObject`, `Frequency`, `MaxSwayAngle` (licensee fields on `UStaticMesh`) |
| `ue2-staticmesh-sway.tsv` | Example bush `field_deco_S.Aden_grass.Aden_gardengrass003`: `Frequency=1`, `MaxSwayAngle=1` |
| `GameEngine.uc` (decompiled `Engine.u`) | `struct FWind { … float DeltaSeconds; }` — wind tick carries **seconds** |
| UE rotator | `65536` units per full turn → `MaxSwayAngle` is **degrees** (`65536/360` per degree) |

## Fineage implementation (post #2348)

Retail draws each swaying `StaticMeshActor` once per frame and advances phase by that frame’s elapsed seconds (`FWind.DeltaSeconds` semantics). `Frequency` is the **half-wave duration in seconds** (phase reset when `S1 > Frequency`).

`L2StaticMeshSwayStep.Step(..., deltaSeconds)` does `S1 += deltaSeconds` (not a fixed `0.05` per call and not a decoupled 60 Hz clock). `sin(π·S1/F)` and `MaxSwayAngle` scaling are unchanged from the prior Clayton-shaped model until a future unpacked `Engine.dll` cite revises them.

## Deco grass (`L2WorldWind` / terrain shader)

Separate path; not covered by this document. Same **seconds vs tick** risk may apply there — audit separately.