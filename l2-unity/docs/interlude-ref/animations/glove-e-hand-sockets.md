# Glove `e_Hand` fist attach sockets (Interlude `.ukx`)

Every playable race glove skeletal mesh (`*_g`) in Interlude carries an **`e_Hand`** AttachCoords socket on
bone **`Weapon_R_Bone`** (and rarely **`e_LHand`**). This is the same bone name as the character skeleton
weapon socket, but on the **cosmetic glove mesh** it marks effect / emitter anchors (retail skill VFX, ribbons),
**not** the Pawn equipped-weapon parent. Fist and dual-fist weapons (`weapongrp` handness **7**) still mount with
**identity** local transform on skeleton `Weapon_R_Bone` / `Weapon_L_Bone` (left hand keeps `MirrorScaleZ` when both
hands share one mesh). Exported `e_Hand` data is kept for VFX parity and diagnostics; do **not** apply it (or its
inverse) at weapon attach — that shifts the mesh ~8–30 cm off the fist (see `Docs/FIST_WEAPON_MOUNT_INVESTIGATION.md`
§2.2, #2577 regression).

## Export

```bash
tools/interlude/export_glove_e_hand_sockets.sh
```

Writes `l2-unity/Assets/Resources/Data/Animations/glove_e_hand_sockets.json` (schemaVersion 1, UE units).

## Gap (Fineage vs original)

| Original | Fineage |
|---|---|
| 166 `*_g` glove meshes scanned | 150 entries with `e_Hand` |
| 16 meshes without socket (e.g. `MFighter_m013_g`, high-id raid/event gloves) | No metadata row — VFX that need `e_Hand` must log if a glove mesh is missing |

Regenerate after client/`Cruma` updates or new glove imports.