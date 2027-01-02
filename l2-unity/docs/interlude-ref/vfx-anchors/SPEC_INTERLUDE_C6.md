# Interlude C6 visual-effect anchor specification (#3569)

Serialized placement catalog for **player/NPC skills**, **monster animation FX**, and **NPC body FX** in the retail Interlude (Chronicle 6) client. **Authoritative** here means fields taken verbatim from Interlude package/dat dumps (flags, offsets as stored, attach enums, notify props) — not inferred native coordinate math (§1.4, §6). Fineage runtime should consume the derived tables here instead of per-skill playtest offsets.

**Verified from originals** (read-only on extractor Mac):

| Role | Client path |
|------|-------------|
| Skill phases & attach | `Animations/skill.usk` → `SkillVisualEffect` + `SkillAction_LocateEffect` |
| Effect actor defaults | `system/lineageeffect.u` class defaults (`DrawScale`, `Speed`, `Rotation`, emitters) |
| Enum / field names | `system/Engine.u` → `SkillAction_LocateEffect.uc`, `AnimNotify_Effect.uc`, `SkillVisualEffect.uc` |
| Monster anim FX | `animations/LineageMonsters*.ukx`, `LineageNpcs*.ukx` → `AnimNotify_Effect` on `MeshAnimation` sequences |
| NPC ambient body FX | `system/npcgrp.dat` → `dats/npcgrp.tsv` (`effect`, `rb_effect*`) |
| IL empty-`desc` skills | Not in `skill.usk`; H5 `LineageSkillEffect.u` documents the native `Engine.dll` fallback (`il-empty-desc-h5-placement.tsv`) |

Lossless dumps: `packages/usk-dump/skill.usk.json`, `lineageeffect.u.manifest.json`, `world/anims/*.ukx.json.gz`.

Regenerate:

```bash
tools/interlude-extract/export_package_properties.sh   # when binaries change
python3 tools/interlude-extract/build_skill_effect_placement.py
python3 tools/interlude-extract/build_vfx_anchor_catalog.py
```

Tests: `python3 -m unittest -q scripts/test_vfx_anchor_spec_3569.py`

---

## 1. Skill magic (`SkillAction_LocateEffect`)

Declared in `Engine.u/SkillAction_LocateEffect.uc` (native `Notify(AActor *BaseActor, AActor *DestActor)`).

### 1.1 Phases (`SkillVisualEffect`)

| Property | Meaning |
|----------|---------|
| `CastingActions` | Cast start / hands / chant VFX |
| `ChannelingActions` | Sustained channel (few skills) |
| `PreshotActions` | **Zero rows** in Interlude `skill.usk` |
| `ShotActions` | Projectile launch, weapon trails, multi-target shot |
| `ExplosionActions` | Target hit / ground burst (`bSpawnOnTarget` common) |
| `FlyingTime` | Seconds for `NSkillProjectile` flight when > 0 (pairs with `Speed`/`AccSpeed` on effect class) |

Each action entry is `SkillActionInfo { Action, SpecificStage }`. **`SpecificStage`** is serialized; the shipped client does not filter playback by stage in data reviewed here.

**Table:** `skills/skill-effect-placement.tsv` (522 action rows, 238 skill IDs, 243 visuals).

### 1.2 `EAttachMethod` (`AttachOn` byte)

| Raw (`AttachOn`) | UScript name | Cruma / Fineage generator (`attach_on_visual`) |
|---:|---|---:|
| 0 | `EAM_None` | 0 |
| 1 | `EAM_RH` | 2 |
| 2 | `EAM_LH` | 3 |
| 3 | `EAM_BoneSpecified` | 7 |
| 4 | `EAM_AliasSpecified` | 8 |
| 5 | `EAM_Trail` | 9 |
| 6 | `EAM_RF` | 101 |
| 7 | `EAM_LF` | 102 |

Cruma remap array (verified in `build_skill_effect_placement.py`): `VISUAL_ATTACH = [0, 2, 3, 7, 8, 9, 101, 102]`.

**Omitted field:** `AttachOn` defaults to **0 (`EAM_None`)** when not serialized on the `SkillAction_LocateEffect` object.

### 1.3 Locate-effect properties and defaults

| Property | Type | When omitted (Engine.uc defaultproperties) |
|----------|------|---------------------------------------------|
| `AttachBoneName` | name | empty (`none`) — used with `EAM_BoneSpecified` / `EAM_AliasSpecified` |
| `bAbsolute` | bool | **false** |
| `SpawnDelay` | float | **0** |
| `bUseCharacterRotation` | bool | **false** |
| `offset` | Vector | **(0,0,0)** |
| `bRelativeToCylinder` | bool | **true** |
| `bSpawnOnTarget` | bool | **false** |
| `bSizeScale` | bool | **false** |
| `EffectClass` | class | (required for meaningful spawn; parent `SkillAction`) |
| `bOnMultiTarget` | bool | **false** (on `SkillAction` base) |

From `SkillAction.uc`: `EffectClass` and `bOnMultiTarget` live on the action base class; all placement rows are `SkillAction_LocateEffect`.

### 1.4 Coordinate space — **partially unverified**

Serialization is authoritative; the native `Notify()` formula lives in **packed `Engine.dll`** (Themida) and was not reverse-engineered in this dump pass.

Documented inference (see `skills/gap-report.md`):

- When `bRelativeToCylinder` is **true** (default), offsets with **max |component| ≤ 5** are treated as **fractions of the pawn collision cylinder** from the attach point: Unity X = UE **Y** × radius, Unity Y = UE **Z** × half-height, Unity Z = UE **X** × radius. Example (**unverified** retail interpretation; see [#2746](https://github.com/FioraSolutions/Fineage/issues/2746) and PR #3578): serialized offset `(0,0,-1)` with `AttachOn` = `EAM_Trail` is *described* as feet-under-center in `skills/gap-report.md` — do not treat that as dump-ground truth.
- Larger relative offsets may be absolute Unreal units — runtime must **log** when applying, not silently guess.

When `bSpawnOnTarget` is true, `BaseActor`/`DestActor` roles in native code swap for the target anchor (**unverified** native detail; flag is authoritative).

`bUseCharacterRotation`: orient effect with pawn facing when true.

`bSizeScale`: scale effect with pawn collision size when true (packed `Notify()`).

### 1.5 LineageEffect class defaults (joined columns)

Pulled from `lineageeffect.u` class defaults for each `EffectClass` on the action:

`draw_scale`, `rotation_*`, `rot_per_second_*`, `b_rot_emitter`, `b_self_rotation`, `b_directional`, `speed`, `acc_speed`.

Projectile skills (e.g. Wind Strike 1177): shot `Speed=1000`, `AccSpeed=3000` on `NSkillProjectile` with `FlyingTime` on the visual.

### 1.6 Resolution chain (skill_id → visual)

`skill-visual-resolution-lv1.tsv`: for each lv1 `skillgrp` row:

1. Non-empty `desc` → visual key (`skill.el.1177`, `skill.py.4573`, …).
2. Else own numeric `SkillVisualEffect` in `skill.usk` (238 IDs).
3. Else **unresolved** in data (`desc` empty, no usk row) — retail may still show FX via **native fallback**; see §1.7.

### 1.7 Empty `skillgrp.desc` (native + H5 evidence)

1731+ skill IDs have empty lv1 `desc` in Interlude `skillgrp`. Example: player **Sonic Blaster (6)** — no `skill.usk` row; retail presumably maps to NPC visual `skill.py.4573` via a hardcoded table in `Engine.dll` (**unverified**; table not found in IL client data — §6).

**H5 moved this table into data:** `skill-effects-h5-map.csv` + `il-empty-desc-h5-placement.tsv` (subset of H5 `LineageSkillEffect.u` placement). Fineage should treat H5 rows as **evidence of IL native behavior**, not as IL package bytes.

---

## 2. Monster / NPC animation FX (`AnimNotify_Effect`)

Declared in `Engine.u/AnimNotify_Effect.uc`. Interlude exposes **223** `AnimNotify_Effect` **sequence notify bindings** in `anim-sequence-notifies` (one row per animation sequence time slot), all in monster/NPC UKX packages (`LineageMonsters` 116, `LineageMonsters3` 82, `LineageMonsters2` 24, `LineageNpcs` 1). **Player** animation packages (`LineageCharacters*`, weapons, etc.) have **zero** such bindings. The catalog also lists **223** distinct `AnimNotify_Effect` **export objects** (`anim-notify-effect-objects.tsv`, one row per notify template in those UKX dumps); binding count and export-object count match because every binding resolves to a serialized export.

| Property | Default (`.uc` defaultproperties) |
|----------|-----------------------------------|
| `EffectClass` | none |
| `Bone` | none |
| `OffsetLocation` | (0,0,0) |
| `OffsetRotation` | (0,0,0) |
| `Attach` | **false** |
| `Tag` | none |
| `DrawScale` | **1.0** |
| `DrawScale3D` | (1,1,1) |
| `TrailCamera` | **false** |
| `IndependentRotation` | **false** |
| `EffectScale` | **1.0** |

Native `Notify(UMeshInstance*, AActor* Owner)` spawns `EffectClass` at sequence time. Tables:

- `anim-notify-effect-objects.tsv` — per-export defaults + `*_serialized` flags
- `anim-notify-effect-sequences.tsv` — join `anim-sequence-notifies` × object props (package, anim, sequence, time)

**Unverified:** exact bone lookup for non-standard skeleton bones (`Bone02`, `Dummy04`, …); names are verbatim from UKX exports.

---

## 3. NPC persistent body FX (`npcgrp`)

From `npcgrp.dat` (columns `effect`, `rb_effect_on`, `rb_effect`, `rb_effect_fl`). Values are `LineageEffect.<class>` style paths. Not tied to skills; spawned as NPC ambient/state FX.

**Table:** `npc-grp-persistent-effects.tsv` (one row per NPC with any non-empty effect field).

---

## 4. What is **not** in these tables

| Feature | Source | Note |
|---------|--------|------|
| Weapon swing trails on basic attacks | `weapongrp` / animation | Not `skill.usk` |
| Footsteps / swing sounds | `AnimNotify_Sound`, etc. | `#1670` sound catalog |
| Abnormal status icon FX on HUD | UI / `AbnormalStatusWnd` | Not effect anchors |
| `variationeffectgrp-e.dat` | Augmentation glow | Rows have **empty** `effect` in IL extract |
| Cruma-only action fields | — | `scale`, `turn`, `curve`, `forceLife` — not in IL `LocateEffect` |

---

## 5. Fineage consumption

This project targets **Interlude only** (Chronicle 6). Later-chronicle artifacts must not drive runtime behavior.

| Runtime need | Read |
|--------------|------|
| Full skill phase placement | `StreamingAssets/.../skill-effect-placement.txt` or `skills/skill-effect-placement.json` |
| Generator launch table (prefab bake) | `Assets/Editor/L2EffectGenerator/Data/skill-effects.tsv` (Interlude attach/bone/on_target synced from placement by `build_vfx_anchor_catalog.py`; H5/manual rows retained) |
| Phase 2 attach sync report | `vfx-anchors/phase2-attach-sync-report.md` (before/after vs `origin/dev` baseline; no runtime overlay) |
| Native-fallback skills | `il-empty-desc-h5-placement.tsv` + `skill-effects-h5-map.csv` (see below) |
| Mob anim FX | `anim-notify-effect-sequences.tsv` |
| NPC body FX | `npc-grp-persistent-effects.tsv` |

**`il-empty-desc-h5-placement.tsv`:** derived from **High Five** `LineageSkillEffect.u` / `skill-effects-h5-map.csv` as a **hint** for Interlude skills with empty `skillgrp.desc` and no `skill.usk` row. It is **not** Interlude package data. **Each row** (skill id, phase, attach, offset, effect class) must be checked against Interlude retail or other IL evidence before Fineage treats it as canonical; do not bulk-import H5 placement as Interlude truth.

Mismatch report vs generator TSV: `fineage-launch-mismatch.md`.

---

## 6. Unverified / follow-up

- Native `SkillAction_LocateEffect::Notify()` offset math for `bRelativeToCylinder` and attach points (RH/LH/trail/center) — **inferred only**.
- Native IL skill-id → visual fallback table — **not** in `skill.usk`; H5 + retail behavior only.
- `AnimNotify_Effect` detach/lifetime when `Attach=false` — native only.
- `EAM_RF` / `EAM_LF`: **zero** rows in IL `skill.usk`; enum values verified in `.uc` only.