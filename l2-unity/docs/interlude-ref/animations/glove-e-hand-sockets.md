# Glove `e_Hand` fist attach sockets (Interlude `.ukx`)

Retail fist / dual-fist weapons (`weapongrp` handness **7**) align to the glove skeletal mesh socket **`e_Hand`**
on bone **`Weapon_R_Bone`**. No separate **`e_LHand`** was found across the seven race animation packages
(Fighter, Elf, DarkElf, Dwarf, Magic, Orc, Shaman); left-hand mounts use the same `e_Hand` offset on
`Weapon_L_Bone` with the existing `MirrorScaleZ` palm flip.

## Export

```bash
tools/interlude/export_glove_e_hand_sockets.sh
```

Writes `l2-unity/Assets/Resources/Data/Animations/glove_e_hand_sockets.json` (schemaVersion 1, UE units).

## Gap (Fineage vs original)

| Original | Fineage |
|---|---|
| 166 `*_g` glove meshes scanned | 150 entries with `e_Hand` |
| 16 meshes without socket (e.g. `MFighter_m013_g`, high-id raid/event gloves) | No metadata row — runtime logs `Debug.LogError` if equipped without data |

Regenerate after client/`Cruma` updates or new glove imports.