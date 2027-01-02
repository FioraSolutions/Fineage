# Skill-effect placement gap report

Built from the lossless skill.usk / lineageeffect.u dump and compared to the
client resolver (SkillVisualCatalog + SkillVisualPlayback) as of this change.

**Refs #3569 / #2746:** `attach_on=9` PHYS_Trailer `_ta` on shot/explosion/union_target

**#2746 / #3572:** Shot/explosion/union_target `_ta` maps to cylinder center (buff rings). Casting/channeling `_ta` defaults to cylinder center (#3572); committed `skill-effect-placement-socket-overrides.tsv` lists BD `ph_dance_*_ta` that keep `weapon_trail` → `EAM_Trail`. Unknown override values fail at load/resolve. Generator launch table uses the same `SkillVisualAttachOnRules` path as runtime.
Field names are the original Unreal properties, not invented aliases.

- SkillVisualEffect entries with actions: 238
- Action rows (LocateEffect): 522

## Features the original data has that the client does not fully use

| Feature | Actions | Skills | Notes |
|---|---:|---:|---|
| `b_use_character_rotation` | 13 | 13 | Serialized on the LocateEffect. Playback now sets CompositePart.inheritRotation from this flag. |
| `b_size_scale` | 107 | 91 | Serialized on the LocateEffect. Playback applies LineageEffect DrawScale as CompositePart.scale, but still does not scale the effect with the pawn when this flag is set (Notify() is packed). |
| `attach_on_raw rf/lf (feet)` | 0 | 0 | Interlude EAttachMethod EAM_RF/EAM_LF. Cruma remaps them to AM_RIGHT_FOOT=101 and AM_LEFT_FOOT=102. TryMapAttach now accepts 101/102 as named bones; it logs attach_on=N without bone when AttachBoneName is empty. Interlude skill.usk has zero such rows. |
| `b_relative_to_cylinder effective true` | 491 | 234 | Default in Engine.u is true. Playback now treats relative offsets with max \|component\| <= 5 as cylinder units from the attach point (Unity X = UE Y * radius, Unity Y = UE Z * half-height, Unity Z = UE X * radius) so (0,0,-1) from CasterCenter lands at the feet. Larger relative offsets convert as UU and are logged. This convention is inferred: the native Notify() formula is in packed Engine.dll and was not dumped. |
| `b_relative_to_cylinder explicitly false` | 31 | 10 | These actions overrode the default and want a non-cylinder offset. |
| `b_absolute` | 16 | 13 | Serialized on the LocateEffect. The catalog only uses this to force Immediate spawn timing when a delay is also set; it does not change the position/orientation space. |
| `spawn_delay != 0` | 34 | 17 | Maps to CompositePart.spawnDelaySeconds. Already applied when delay > 0. |
| `specific_stage != 0` | 0 | 0 | SkillActionInfo.SpecificStage from SkillVisualEffect. The client has no stage filter. |
| `channeling phase` | 6 | 3 | ChannelingActions exist in Interlude skill.usk (skills 426, 427, 3626). Playback uses MagicCastData.HitTime (skillgrp hit_time: 15s / 15s / 25s) as the composite lifetime instead of a hardcoded 3s. If a channeling action is played with HitTime missing, playback logs `phase=channeling missing field=HitTime`. |
| `draw_scale present on effect class` | 454 | 221 | LineageEffect class default DrawScale (for example Wind Strike ca=0.25, pr/ta=0.1). Playback now uses it as CompositePart.scale when the value is greater than 0. |
| `Rotation present on effect class` | 63 | 55 | LineageEffect default Rotation (Unreal rotator units). Playback now applies it as CompositePart.spawnEuler via VectorUtils.ConvertRotToUnity. |
| `bRotEmitter` | 88 | 70 | LineageEffect default. Playback stores the flag on the part. Spin uses official RotPerSecond when that rotator is non-zero (49 of these rows). Flag-only rows with RotPerSecond=0 are left unspun; no invented default rate. |
| `bSelfRotation` | 5 | 5 | LineageEffect default. Playback stores the flag on the part. Spin uses official RotPerSecond when that rotator is non-zero; a zero official rate is not replaced with an invented spin. |
| `bDirectional` | 353 | 193 | LineageEffect default. Playback stores the flag on the part. Flying shots already use ProjectileManager `LookRotation * Euler(0,90,0)` (L2 emitter X-forward vs Unity Z-forward). Stationary parts do not get an extra yaw: the packed Notify() axis formula was not dumped, and applying 90° to every flagged attach would invent a convention. |
| `projectile Speed/AccSpeed` | 17 | 17 | LineageEffect projectile defaults (Wind Strike and Prominence flying shots use Speed=1000, AccSpeed=3000; skill 1419 shot uses Speed=500, AccSpeed=1000). Playback still uses distance/FlyingTime when FlyingTime > 0, otherwise Speed converted from UU. AccSpeed is converted like Speed (UU → Unity) and passed to ProjectileFlightTimeCalculator / ProjectileManager; 0 keeps the existing ANProjectile default of 3000 UU/s². |
| `effect class defaults missing` | 2 | 2 | The LocateEffect.EffectClass was not found in the lineageeffect.u class-default dump. |
| `attach bone specified` | 22 | 18 | AttachBoneName is used when attach_on is bone or alias. Already parsed into the catalog Bone field. |
| `RotPerSecond present` | 63 | 44 | LineageEffect default RotPerSecond (Unreal rotator units per second). Playback applies VectorUtils.ConvertRotToUnity as degrees/sec: OfficialSkillVisualMotion on stationary parts, ProjectileData.spinEuler on launched shots. |

## Leftover skillgrp desc keys

A skillgrp `desc` of the form `skill.<group>.<id>` that is not itself a
SkillVisualEffect class name is resolved by following that skill id's official
visual (same catalog path, with cycle detection). This covers Scroll of Escape
2036 lv2 (`skill.it.2178` → 2178 → `skill.it.2177` / `it_scroll_of_escape_ta`)
and 4028/4029 (`skill.mo.87` → 87 → `skill.mo.78` / `mo_war_cry_*`).

4999 and 5001 still have no visual: their desc is `skill.bl.1147`, and skill
1147 has an empty desc at every level and no skill.usk row. The catalog logs
`followed skill=1147 empty desc` and leaves them in
`skill-visual-missing-assets.tsv`. No Vampiric Touch class is invented.

Skills 832 and 4548 still log empty EffectClass; no class is invented.

`b_size_scale` still does not scale the effect with the pawn. Notify() is
packed in Engine.dll and was not dumped, so no pawn-scale formula is invented.

## Fields confirmed absent from Interlude skill.usk actions

Cruma's SkillEffects.Action exposes scale, turn, curve, forceLife,
adjustLife, chaining and channeling as Action fields. A full pass over the
243 Interlude listVisuals() entries found no non-default values for those
fields. They are not properties of SkillAction_LocateEffect in Engine.u and
are not written into this placement table. Duration and loop flags also do not
exist on the LocateEffect; lifetime lives on the emitter (AutoDestroy, emitter
Lifetime ranges) inside lineageeffect.u.

PreshotActions is declared on SkillVisualEffect but has zero rows in this
client. UnionTarget is a Cruma phase that Interlude's SkillVisualEffect does
not have.

## Wind Strike, Prominence, Vortex

### Wind Strike

| phase | effect | attach raw | offset | flags | actor |
|---|---|---|---|---|---|
| casting | `el_wind_strike_ca` | 5 `trail` | (0, 0, -1) | rel_cyl size_scale | DrawScale=0.25 |
| casting | `el_wind_strike_pr` | 5 `trail` | (1, 0, 0) | rel_cyl use_char_rot | DrawScale=0.100000001 |
| shot | `el_wind_strike_fl` | 0 `none` | (1, 0, 0) | rel_cyl | DrawScale=0.0500000007, Speed=1000.0, AccSpeed=3000.0, bDirectional |
| explosion | `el_wind_strike_ta` | 5 `trail` | (0, 0, 0) | rel_cyl on_target | DrawScale=0.100000001, bDirectional |

### Prominence

| phase | effect | attach raw | offset | flags | actor |
|---|---|---|---|---|---|
| casting | `el_prominence_ca` | 5 `trail` | (1, 0, 0) | rel_cyl | bRotEmitter, bDirectional |
| shot | `el_prominence_fl` | 0 `none` | (0, 0, 0) | rel_cyl | Speed=1000.0, AccSpeed=3000.0, bRotEmitter, bDirectional |
| shot | `el_prominence_cs` | 5 `trail` | (1, 0, 0) | rel_cyl | bRotEmitter, bDirectional |
| explosion | `el_prominence_ta` | 5 `trail` | (0, 0, 0) | rel_cyl on_target | bRotEmitter, bDirectional |

### Dryad Root (skill.sp.1201, used by Vortex 1339-1343 via skillgrp desc)

| phase | effect | attach raw | offset | flags | actor |
|---|---|---|---|---|---|
| casting | `sp_agility_ca` | 5 `trail` | (0, 0, -1) | rel_cyl | DrawScale=0.100000001, bRotEmitter, bDirectional |
| shot | `sp_dryad_root_ta` | 5 `trail` | (0, 0, 0) | rel_cyl on_target multi | DrawScale=0.100000001, bDirectional |

Vortex skills 1339-1343 are not in skill.usk. Their skillgrp desc is
skill.sp.1201 (Dryad Root), so they share that visual: a casting effect at
offset (0,0,-1) with bRelativeToCylinder and an on-target shot/impact.

## Skill sounds

Every skillsoundgrp token (spell, shot, explosion, and hero voice) and every
LineageEffect SpawnSound / Sound object ref is in
`skills/skill-effect-sounds.tsv` (and `.json`). Nothing is dropped.
skillsoundgrp `spelleffect_sound_1/2/3` are the Interlude cast / launch /
impact cues (Wind Strike: `SkillSound.wind_strike_cast` / `_shot` /
`_explotion`). `shoteffect_*` and `expeffect_*` are additional official
slots. Hero voice is the `*_sub` (cast) and `*_throw` (release) columns.
World, ambient and footstep audio is tracked separately in Fineage #1670
and is not part of this table.

- Sound rows: 12740
- From skillsoundgrp: 12718
- From LineageEffect SpawnSound: 22
- Other lineageeffect Sound refs not reached from skill.usk: 0

| Feature | Rows | Skills | Notes |
|---|---:|---:|---|
| `skillsoundgrp shoteffect_* not played` | 0 | 0 | Official shoteffect_sound_1/2/3 cues. SkillCastSound now plays every non-empty shoteffect slot at release with the table volume and radius. |
| `skillsoundgrp expeffect_* not played` | 0 | 0 | Official expeffect_sound_1/2/3 cues. SkillCastSound now plays every non-empty expeffect slot at impact with the table volume and radius. |
| `lineageeffect SpawnSound not played` | 0 | 0 | Emitter.SpawnSound is wired into CompositeEffectV2 spawn via SkillEffectSpawnSound, using the table volume and radius. Missing clips log package+name. |
| `SpawnSound flight loop not played` | 0 | 0 | SpawnSound with SoundLooping on a shot-phase effect. None of the Interlude class defaults use a looping flight cue. |
| `skillsoundgrp spell/shot/explode played but clip missing` | 3 | 3 | SkillCastSound resolves package+name through OfficialWaveTable first (ItemSound / ItemSound2 / EtcSound / MonSound clips imported in #1682), then the SkillSound Resources folder. The three leftovers are official tokens that are not in the uax catalog: SkillSound2.antaras_creak, SkillSound4.doublewind_explotion (catalog has doublewind_explosion — the typo is not aliased), MonSound3.antars_ground_wave. Missing clips still log package+name. |
| `hero voice mapped but clip missing` | 0 | 0 | SkillCastSound.PlayVoiceKind will look up Data/Sounds/SkillVoice/{racePrefix}_{kind} and miss. |
| `skillsoundgrp hero-voice volume/radius unused` | 10108 | 379 | Hero voice still uses SkillCastSound.VoiceVolume=1. Effect cues (cast/shot/flight/impact/exp, including shoteffect, expeffect, and SpawnSound) now use the table volume (vol/255) and radius (UU/52.5 meters). |
| `SpawnSound clip missing` | 0 | 0 | SkillEffectSpawnSound resolves package+name through OfficialWaveTable first, then SkillSound / ItemSound Resources folders. ItemSound2 C3_Firework_explosion / C3_Firework_shotup are in official-waves.tsv from #1682. Missing clips still log package+name. |
| `lineageeffect SpawnSound not referenced by skill.usk` | 22 | 0 | These Emitter.SpawnSound cues exist on LineageEffect class defaults (teleport, Baium, Frintezza drops, fireworks, meteor, bubbles) but no skill.usk LocateEffect points at that class. They are still in the sound table so the dump is lossless. |

### Missing skill-sound clips

SkillCastSound logs `package` and `name` when a table cue has no clip.
These remaining skillsoundgrp effect rows are played from the
table but have no wave under the official token name in the uax catalog
(no invented alias is used):

| skill_id | level | slot | package | name |
|---:|---:|---|---|---|
| 4110 | 1 | `shoteffect_sound_2` | `SkillSound2` | `antaras_creak` |
| 4110 | 1 | `spelleffect_sound_2` | `SkillSound2` | `antaras_creak` |
| 4141 | 1 | `spelleffect_sound_3` | `SkillSound4` | `doublewind_explotion` |
| 4142 | 1 | `spelleffect_sound_3` | `SkillSound4` | `doublewind_explotion` |
| 4606 | 1 | `shoteffect_sound_2` | `MonSound3` | `antars_ground_wave` |

### Wind Strike, Prominence, Vortex sounds

#### Wind Strike

| phase | slot | token | Fineage plays | asset |
|---|---|---|---|---|
| casting | `spelleffect_sound_1` | `SkillSound.wind_strike_cast` | yes | yes |
| explosion | `spelleffect_sound_3` | `SkillSound.wind_strike_explotion` | yes | yes |
| shot | `spelleffect_sound_2` | `SkillSound.wind_strike_shot` | yes | yes |
| voice_cast | `*_sub` | 14 race slots (`chrsound.f_darkelf_element`, `chrsound.f_dwarf_type_b`, `chrsound.f_elf_element`, `chrsound.f_hfighter_element`, `chrsound.f_hmagician_element`, `chrsound.f_orc_fighter_type_b`, `chrsound.f_orc_magician_type_b`, `chrsound.m_darkelf_element`, `chrsound.m_dwarf_type_b`, `chrsound.m_elf_element`, `chrsound.m_hfighter_element`, `chrsound.m_hmagician_element`, `chrsound.m_orc_fighter_type_b`, `chrsound.m_orc_magician_type_b`) | yes | — |
| voice_shot | `*_throw` | 14 race slots (`chrsound.f_darkelf_shot`, `chrsound.f_dwarf_shot`, `chrsound.f_elf_shot`, `chrsound.f_hfighter_shot`, `chrsound.f_hmagician_shot`, `chrsound.f_orc_fighter_shot`, `chrsound.f_orc_magician_shot`, `chrsound.m_darkelf_shot`, `chrsound.m_dwarf_shot`, `chrsound.m_elf_shot`, `chrsound.m_hfighter_shot`, `chrsound.m_hmagician_shot`, `chrsound.m_orc_fighter_shot`, `chrsound.m_orc_magician_shot`) | yes | — |

#### Prominence

| phase | slot | token | Fineage plays | asset |
|---|---|---|---|---|
| casting | `spelleffect_sound_1` | `SkillSound.blaze_cast` | yes | yes |
| explosion | `spelleffect_sound_3` | `SkillSound.blaze_explotion` | yes | yes |
| shot | `spelleffect_sound_2` | `SkillSound.blaze_shot` | yes | yes |
| voice_cast | `*_sub` | 14 race slots (`chrsound.f_darkelf_element`, `chrsound.f_dwarf_type_b`, `chrsound.f_elf_element`, `chrsound.f_hfighter_element`, `chrsound.f_hmagician_element`, `chrsound.f_orc_fighter_type_b`, `chrsound.f_orc_magician_type_b`, `chrsound.m_darkelf_element`, `chrsound.m_dwarf_type_b`, `chrsound.m_elf_element`, `chrsound.m_hfighter_element`, `chrsound.m_hmagician_element`, `chrsound.m_orc_fighter_type_b`, `chrsound.m_orc_magician_type_b`) | yes | — |
| voice_shot | `*_throw` | 14 race slots (`chrsound.f_darkelf_throw`, `chrsound.f_dwarf_throw`, `chrsound.f_elf_throw`, `chrsound.f_hfighter_throw`, `chrsound.f_hmagician_throw`, `chrsound.f_orc_fighter_throw`, `chrsound.f_orc_magician_throw`, `chrsound.m_darkelf_throw`, `chrsound.m_dwarf_throw`, `chrsound.m_elf_throw`, `chrsound.m_hfighter_throw`, `chrsound.m_hmagician_throw`, `chrsound.m_orc_fighter_throw`, `chrsound.m_orc_magician_throw`) | yes | — |

#### Dryad Root (Vortex 1339-1343 share the visual, not this sound row)

| phase | slot | token | Fineage plays | asset |
|---|---|---|---|---|
| casting | `spelleffect_sound_1` | `SkillSound4.dryad_root_cast` | yes | yes |
| shot | `spelleffect_sound_2` | `SkillSound4.dryad_root_shot` | yes | yes |
| voice_cast | `*_sub` | 14 race slots (`chrsound.f_darkelf_element`, `chrsound.f_dwarf_type_b`, `chrsound.f_elf_element`, `chrsound.f_hfighter_element`, `chrsound.f_hmagician_element`, `chrsound.f_orc_fighter_type_b`, `chrsound.f_orc_magician_type_b`, `chrsound.m_darkelf_element`, `chrsound.m_dwarf_type_b`, `chrsound.m_elf_element`, `chrsound.m_hfighter_element`, `chrsound.m_hmagician_element`, `chrsound.m_orc_fighter_type_b`, `chrsound.m_orc_magician_type_b`) | yes | — |
| voice_shot | `*_throw` | 14 race slots (`chrsound.f_darkelf_throw`, `chrsound.f_dwarf_throw`, `chrsound.f_elf_throw`, `chrsound.f_hfighter_throw`, `chrsound.f_hmagician_throw`, `chrsound.f_orc_fighter_throw`, `chrsound.f_orc_magician_throw`, `chrsound.m_darkelf_throw`, `chrsound.m_dwarf_throw`, `chrsound.m_elf_throw`, `chrsound.m_hfighter_throw`, `chrsound.m_hmagician_throw`, `chrsound.m_orc_fighter_throw`, `chrsound.m_orc_magician_throw`) | yes | — |

#### Vortex (1341)

| phase | slot | token | Fineage plays | asset |
|---|---|---|---|---|
| casting | `spelleffect_sound_1` | `SkillSound5.clear_vision_cast` | yes | yes |
| shot | `spelleffect_sound_2` | `SkillSound5.clear_vision_shot` | yes | yes |

Vortex 1339-1343 have their own skillsoundgrp rows
(`SkillSound5.clear_vision_cast` / `_shot`), not Dryad Root's sounds,
even though they reuse the skill.sp.1201 visual.

## H5 LineageSkillEffect.u placement (#3050 groups D and F)

The committed `skill-effects-h5-placement.tsv` dump adds structured columns
`etc_effect`, `etc_effect_info`, and `b_change_hand` on every L2EffectEmitter row
(lossless from serialized props; re-dump on Mac uses
`tools/interlude-extract/h5/DumpH5SkillEffectPlacement.java`).

`SkillVisualCatalog.FillFromActions` skips non-particle H5 emitters when
`EffectClass` is empty and `EtcEffect` is set (pawn light / etc.) or
`b_change_hand` is set (weapon-hand swap on preshot/shot). Those paths are
handled in the native client outside LineageEffect prefabs; Fineage does not
invent stand-in particles for them.

Mob skills that only had such rows (for example cubic drain 4050–4055 sharing
`l2_4050_skill`, or 5039 sharing `l2_2025_skill`) now resolve `Ready` with zero
particle actions at level 1. Skill 4165 keeps its `el_ice_dagger_ta` explosion
after the casting `EtcEffect=4` row is skipped.

Group **E** (Mac rebake): LineageEffect leaf classes under
`Assets/Resources/Data/Effects/imported-missing/` via `write_lineageeffect_uc.py`
and `L2EffectGeneratorWindow.GenerateListedFoldersCli` (`CreateLeafPrefabsFromFolder`).
40 mob skills left the allowlist; `4049` / `4228` also became Ready (`m_u000_d`,
`NSpear_sp`). Group B mob skills `4766` / `4771` now have `s_u003_d_v4766_composite` /
`s_u003_d_v4771_composite` (cloned from the canonical `v56` / `v101` H5 visual trees with
fresh `.meta` GUIDs). Still allowlisted group **E**: `4584` / `4656` / `4776` (see below);
group **F** residual: `4159`.
Mob skill `5006` (Frintezza's Melody) is Ready with zero particle actions: the H5
`l2_5006_skill` casting row is a placeholder export with no `EffectClass`, `effect_super`, or
particle props; `SkillVisualCatalog` skips it like `EtcEffect` / `bChangeHand` rows (#3050 group D).

**4144 → 4614 → skill.mm.4143** (Interlude C6 authority, not H5):

- `dats/skillgrp.tsv` skill **4144** level 1: `desc` is **empty** (no text path).
- `dats/skillgrp-supplement.txt` / runtime `Skillgrp_Supplement.txt` (Interlude C6
  sidecar; authority per `#3140` / `scripts/gen_skillgrp_supplement.py`, rows filtered
  from committed `Skillgrp_Classic.txt` to Interlude keys): **`skill_visual_effect=[4614]`**.
- Step-3 `skill-visual-table.txt` encodes that numeric reference as
  `desc=4614→l2_4614_skill` in `skill-effects-h5-map.csv` nomenclature only; the
  **4144→4614** link is **not** an H5-only invention.
- `dats/skillgrp.tsv` skill **4614** level 1: `desc=skill.mm.4143` (Interlude retail).
- `skills/skill-effect-placement.tsv`: `skill.mm.4143` → `el_flame_strike_ra` /
  `el_flame_strike_ta`.

When H5 class `l2_4614_skill` is absent from `skill-effects-h5-placement.txt`,
`SkillVisualCatalog` follows reference id **4614** to that Interlude `skillgrp.desc`
skill.usk tree when **Ready** (mob **4144** at L1; `ReferencedSkillId=4614`).

**Group E residuals (`4584`, `4656`, `4776`):** H5 placement rows name effect
classes that are **not** listed in committed Interlude
`scripts/lineageeffect.classes.txt` for this C6 export. Fineage does not import
from H5 LineageEffect; these need a matching class in the **Interlude** client
export (Mac rebake) or proof they are absent on retail Interlude before waiving.

**4159** (group **F**): step-3 names missing `l2_4159_skill`; supplement has
`skill_visual_effect=[4159]` but skill **4159** has no Interlude `skillgrp.desc`
or `skill.usk` row. Fail-soft **Unresolved** on the allowlist.

## Sonic Blaster (skill 6) — no player flying blade in this client

Player skill 6 (Sonic Blaster, animation `Mix06` → `SpAtk18`) is `skillgrp_ani_only`:
every level has an empty skillgrp `desc` and there is no SkillVisualEffect whose
object name is `6`. `MFighter_anim` / `SpAtk18_Dual_MFighter` notifies are
`AnimNotify_AttackShot` at normalized time `0.550000012` plus two
`AnimNotify_Sound` rows. There is no `AnimNotify_Effect` on that take
(Dual, 1HS, or 2HS).

`at_sonic_blast_fl` / `at_sonic_blast_ta` belong to NPC skill **4573**
(`skill.py.4573`, FlyingTime 0.4). `at_sonic_blast_ta` is also the impact on
4641. Those rows are not player skill 6 and are not wired onto it.
`SkillVisualCatalog.HasOfficialFlyingPart(6)` is false, so status `None` does
not log a missing flight. A skill whose own skill.usk row is a flying shot
(`_fl` / `_pr` / `_fo`, not on the target) with status `None` or `FlyingTime` 0
does log, and the zero-time shot is not spawned as a stationary substitute.

Re-dump on a Mac that has the Interlude client, if a different install contains
a skill 6 visual this tree does not:

```bash
CRUMA_CLIENT="$HOME/Downloads/L2_Interlude_Client/Lineage II" \
  tools/interlude-extract/export_package_properties.sh
python3 tools/interlude-extract/build_skill_effect_placement.py
CRUMA_CLIENT="$HOME/Downloads/L2_Interlude_Client/Lineage II" \
  tools/interlude-extract/export_client_packages.sh animations/Fighter.ukx
```

`CRUMA_JAR` must point at Cruma 1.2.0 or later when it is not in `~/Tools/Cruma`.

## skillsoundgrp columns

`spelleffect_sound_1/2/3` are cast / shot / explosion. That matches
`tools/interlude-extract/ddf/Interlude/skillsoundgrp.ddf` and the dumped rows.
Skill 6 is `SkillSound4.fatal_strike_cast`, `SkillSound.wind_strike_shot`,
`SkillSound.wind_strike_explotion`. Skills 1, 5, 8, 261, and 1177 use the same
columns. Those shared cues are the Interlude row, not a shifted parse.
The cast cue is a one-shot; it is not looped out to HitTime.

## How to regenerate

```bash
tools/interlude-extract/export_package_properties.sh
python3 tools/interlude-extract/build_skill_effect_placement.py
```

