# #2800 — Player race `m_EditorCurves` audit (dev)

Audit date: 2026-01-02 (Cloud Agent on `origin/dev`).

## Scope

- 14 playable race clip trees under `l2-unity/Assets/Resources/Data/Animations/{Fighter,Magic,Elf,DarkElf,Dwarf,Orc}/…/Clips/`
- **1,371** `.anim` clips total
- ~**1,484 MiB** YAML is the `m_EditorCurves` block (67% of player `.anim` footprint per #2800)

## Method

Offline Hermite check (`scripts/strip_anim_editor_curves.py audit`):

- Parse editor float channels from YAML (`m_EditorCurves`)
- Parse runtime channels via `tools/anim-keyreduce/anim_keyreduce.py` (`m_RotationCurves` / `m_PositionCurves`)
- At each editor key time, compare editor scalar vs runtime component; tolerance **1e-4**

## Result on current `dev`

| Outcome | Clips |
|--------|------:|
| Editor aligned with runtime | 1,371 |
| Divergent | 0 |
| Parse error | 0 |

No clip on `dev` still requires `m_EditorCurves` for playback data: runtime curves carry the authoritative poses (including shield hold #2628 and MOrc weapon sockets #2621).

Historical issue text mentioned **127** divergent clips before socket/shield fixes; that set is cleared on `dev`.

## Follow-up (separate bulk PR)

Run:

```bash
python3 scripts/strip_anim_editor_curves.py check    # CI guard
python3 scripts/strip_anim_editor_curves.py strip     # ~1.48 GiB shrink
```

`PostProcessPlayerExportClip` now sets `clearEditorCurves: true` so re-imported player clips stay stripped.