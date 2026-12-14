# Skill fly / projectile effects — research for #2253

[agent-4] Research only. No game code was changed. Sources are the already-extracted
Interlude catalog in this repo (`l2-unity/Docs/interlude-ref/`), the lossless
`skill.usk` / `lineageeffect.u` dumps, the private `.uc` dumps under
`~/Projects/Fineage-ref-extracted/scripts/` (read-only, not committed), Mobius CT0
under `ref/mobius-ct0-interlude/`, and Fineage client code on `dev`
(`ceac1398f9`). No NCSoft binaries, `.uc` dumps, or Unity runs are included.

Related prior docs: `skills/gap-report.md` §“Sonic Blaster (skill 6)”,
`README.md` §“Skill-effect table (skill.usk)”, `skills/skill-effect-placement.tsv`,
`skill-effects-engine.tsv`. `~/Projects/Fineage-deco` does not exist on this Mac;
the equivalent extracted root is `~/Projects/Fineage-ref-extracted/`.

## TL;DR — the root

Player **Sonic Blaster (skill 6)** has **no flying effect in the Interlude data at
all**: every level has an empty `skillgrp.desc`, there is no `SkillVisualEffect`
named `6` in `skill.usk`, and its animation (`Mix06` → `SpAtk18`) has no
`AnimNotify_Effect` row. The visual everyone remembers — the flying blade
`at_sonic_blast_fl` — belongs to **NPC skill 4573** (`skill.py.4573`, also shared
by NPC Super Sonic Blaster 5043 via `desc`). Wiring 4573's blade onto player
skill 6 would invent data the original does not have.

The general fly mechanism itself is healthy in Fineage: of the 17 own-visual
projectile skills in `skill.usk`, 16 resolve to a `Projectile` part and play;
exactly one — **4204 Bleed** (and 4088 via `desc`) — is dropped because its
authored `FlyingTime` is `0` while its class carries `Speed=1000`. Skills 6 and
54 (Force Blaster) are **not broken fly skills**; they are skills the original
presents with animation + sound only. Whether that is acceptable product-wise
(next decision in the doc) is separate from the data fact.

## 1. Sonic Blaster chain in the original

### 1.1 skillgrp / skillname (player 6, Force Blaster 54, NPC 4573/5043)

`dats/skillgrp.tsv` header: `skill_id, skill_level, oper_type, mp_consume,
cast_range, cast_style, hit_time, is_magic, ani_char, desc, icon_name, extra_eff,
is_ench, ench_skill_id, hp_consume, UNK_0, UNK_1` (29748 rows, 2630 unique ids).

| skill | name (`skillname-e.tsv`) | lv1 row | all levels | `ani_char` | `desc` |
|---|---|---|---|---|---|
| 6 | Sonic Blaster | `skillgrp.tsv:7285` | 97 rows, lv 1–170 | `Mix06` | `''` (empty, every level) |
| 54 | Force Blaster | `skillgrp.tsv:4680` | — | `Mix07` | `''` (empty, every level) |
| 4573 | NPC Sonic Blaster | `skillgrp.tsv:25607` | 12 rows | `''` | `skill.py.4573` |
| 5043 | NPC Super Sonic Blaster | `skillgrp.tsv:28855` | lv1 `desc=skill.py.4573`, range 1200 | `''` | `skill.py.4573` |

Lv1 values: skill 6 — `cast_range=600, hit_time=1.9, cast_style=10, is_magic=0,
ani_char=Mix06, extra_eff=0`; skill 4573 — `cast_range=600, hit_time=1.9,
cast_style=7`. `skills/skill-visuals.tsv` lv1: skill 6 and 54 are
`resolution=skillgrp_ani_only, effect_class=''`; 4573 is `skillgrp_desc_key`
(`skill.py.4573`).

Mobius datapack agrees on gameplay numbers (server has no visual data):
`ref/mobius-ct0-interlude/dist/game/data/stats/skills/00000-00099.xml:158`
`<skill id="6" name="Sonic Blaster">`, `:167 castRange=600`, `:171 hitTime=1900`,
`:175 operateType=A1`, `:159` “Discharges a solid beam of sonic force toward a
distant target…”. The local `ref/` tree has no `.git` (plain files), so the
`/pinned e4b90cdf` label from the task could not be verified as a git object on
this Mac; Mobius citations below are path:line as found on 2026-12-14.

### 1.2 skill.usk — where fly effects actually live

Interlude stores per-skill visuals in `Animations/skill.usk`: one
`SkillVisualEffect` object per visual, named by skill id inside a package outer
(e.g. `skill.el.1177`), each with `CastingActions / ChannelingActions /
PreshotActions / ShotActions / ExplosionActions` (`SkillActionInfo{Action,
SpecificStage}`) and `FlyingTime`. Lossless dump:
`packages/usk-dump/skill.usk.json` (243 `SkillVisualEffect`, 522
`SkillAction_LocateEffect`, 0 `SkillAction_SwordTrail`). Derived table:
`skills/skill-effect-placement.tsv` (522 rows). Class declarations (private
`.uc` dump, read-only): `Engine.u/SkillVisualEffect.uc:1-29` declares
`TriggerCasting/TriggerShot/TriggerExplosion/TriggerPreshot` (native, declared
in `cpptext`) and `FlyingTime` at line 29; `Engine.u/SkillAction_LocateEffect.uc`
declares `AttachOn/AttachBoneName/bAbsolute/SpawnDelay/bUseCharacterRotation/
offset/bRelativeToCylinder/bSpawnOnTarget/bSizeScale` with
`bRelativeToCylinder=true` default; `Engine.u/SkillAction.uc` declares
`EffectClass` + `bOnMultiTarget`.

Player skill 6: **no object named `6`** among the 243 visuals (verified in
`skill.usk.json`: `has 6? False`, `has 54? False`). NPC 4573 visual
`skill.py.4573` (in `skill.usk.json`, export `4573`, class `SkillVisualEffect`):
`Desc="NPC Sonic Blaster"`, `FlyingTime=0.4`, `CastingActions[0]` →
`SkillAction_LocateEffect10` (`at_fatal_strike_ca`, trail, offset (0,0,-1),
size-scale), `ShotActions[0]` → `SkillAction_LocateEffect11`
(`offset=(1,0,0)`, no `AttachOn` ⇒ `none`, no `bSpawnOnTarget` ⇒ false,
`EffectClass=at_sonic_blast_fl`), `ExplosionActions[0]` →
`SkillAction_LocateEffect12` (`at_sonic_blast_ta`, trail, on-target).
`skill-effect-placement.tsv` rows for 4573 (casting/shot/explosion) match.

### 1.3 The flying blade class (`at_sonic_blast_fl`)

`packages/classes.tsv`: `system lineageeffect.u at_sonic_blast_fl
NSkillProjectile 158`; `at_sonic_blast_ta Emitter 147`. Lossless class defaults
(`packages/usk-dump/lineageeffect.u.part01.json`, export 42): `Speed=1000,
AccSpeed=3000, Emitters[3] = SpriteEmitter9 "Tail" + SpriteEmitter10 "Ticks" +
MeshEmitter4 "MeshBlade", AutoDestroy=true, bRotEmitter=true,
RotPerSecond=(0,0,20000), bSelfRotation=true, bDirectional=true,
DrawScale=0.1`. The mesh emitter is the single-particle blade
(`MaxParticles=1, InitialParticlesPerSecond=10000`); sprite emitters are the
tail/ticks. `at_sonic_blast_ta` (export 44): 5 emitters incl. `MeshRing` +
`Slash` mesh particles — the impact burst. `5043` has no own visual; it reuses
`skill.py.4573` through `skillgrp.desc` (see §3 table). `at_sonic_blast_ta` is
also the explosion on `skill.py.4641` (NPC Super Strike shot phase).

### 1.4 Animation notifies for player 6

`ani_char=Mix06` maps to the `SpAtk18` takes. Runtime notify table
`Assets/StreamingAssets/Data/Meta/AnimNotifies/anim-sequence-notifies.tsv`:
`SpAtk18_Dual_MFighter` — `AnimNotify_AttackShot` @0.550000012 (line 1569),
`AnimNotify_Sound` @0.529 / @0.583; `SpAtk18_1HS_MFighter` — AttackShot @0.554
(line 1567); `SpAtk18_2HS_MFighter` — AttackShot @0.583 (line 1788). **No
`AnimNotify_Effect` row on any `SpAtk18_*_MFighter` take** (grep over the same
file). `FFighter` takes likewise carry only AttackShot/Sound/AttackItem rows.
So the original player presentation is: swing animation + AttackShot timing +
skillsoundgrp cues, with no emitter spawn from the animation either.

Sounds (`dats/skillsoundgrp.tsv:7`, skill 6 lv1): `spelleffect_sound_1 =
SkillSound4.fatal_strike_cast`, `_2 = SkillSound.wind_strike_shot`, `_3 =
SkillSound.wind_strike_explotion` (vol 250; radii 40/40/80). `skills/gap-report.md`
already notes these shared cues are the Interlude row, not a parse shift.

### 1.5 How the original client launches flight (contract)

There is **no separate fly packet**. The server sends cast facts only:
Mobius `MagicSkillUse.java:60-84` writes caster id, target id, skill id/level,
`hitTime (ms)`, reuse delay, caster XYZ, crit flag, target XYZ; and
`MagicSkillLaunched.java:60-72` writes caster id, skill id/level, target ids
(the hit moment). The client then runs its native state machine:
`Actor.uc` `NMagicInfo` struct (lines 341–373) holds `SkillVisualEffect Agent,
MagicID, LevelID, AniIndex, StageShot, StagePreshot, SkillHitTime, ShotTime,
TweenTime, ActiveTime, TargetPawn, MagicSpeed, MagicAniStatus
(NMAS_CastStart…NMAS_ShotEnd)`. Native `SkillVisualEffect.TriggerCasting /
TriggerShot / TriggerExplosion` run the phase `SkillAction`s;
`SkillAction_LocateEffect.Notify` spawns `EffectClass`. When the class is an
`NSkillProjectile` (`Engine.u/NSkillProjectile.uc`: `SkillID, HitRot`;
`Engine.u/NProjectile.uc`: `Speed, AccSpeed, TargetActor,
LastTargetLocation…`), the projectile actor travels caster→target; on arrival
`TriggerExplosion(projectile)` runs the explosion actions. `FlyingTime` is the
visual's authored flight budget (0.4 s for every projectile visual in this
client except 4204's 0); `hitTime` (skillgrp seconds → packet ms) is the whole
cast duration, **not** the flight time. `AnimNotify_AttackShot` is the
anim-side shot/hit clock (see `MeleeHitClockRules.cs:4-5` citing
`Engine.u/AnimNotify_AttackShot.uc`); the visual shot phase is triggered from
`NMagicInfo` stage state, not from an `AnimNotify_Effect`.

## 2. Fineage today — why skill 6 shows no blade, and what does fly

Entry: `SkillVisualEffectDispatch.PlayIfKnown` (`SkillVisualEffectDispatch.cs:9`)
→ `SkillVisualCatalog.Resolve` (`SkillVisualCatalog.cs:69`) → 
`SkillVisualPlayback.Play` (`SkillVisualPlayback.cs:20`). Resolution order:
skillgrp `desc` path → matching `skill.usk` visual (`TryMatchDesc`), else
follow the desc's skill id (`FollowSkillDesc`, `SkillVisualCatalog.cs:518`),
else own `skill.usk` row by skill id, else `Status.None` (“ani + sound only”,
already the documented behavior in `skills/gap-report.md`).

* **Skill 6 / 54:** empty `desc` + no `skill.usk` row ⇒ `Status.None` ⇒
  `SkillVisualPlayback.Play` returns at `SkillVisualPlayback.cs:20-21`. The
  catalog even documents this: `SkillVisualCatalog.cs:352` “NPC skill 4573 is
  not player skill 6”, and `SkillVisualRuntime.ReportOfficialFlightGap`
  (`SkillVisualRuntime.cs:46-63`) deliberately stays quiet when
  `HasOfficialFlyingPart(6)==false`. The blade asset **is** imported —
  `Assets/Resources/Data/Effects/viz_6/at_sonic_blast_fl/at_sonic_blast_fl.prefab`
  + runtime index `effect-prefabs.txt:24` — but it is only reachable through
  skill 4573/5043's visual. Duplicates also exist under `m_u006_d_v7/`.
  **Root cause for #2253's report: not a missing import and not a missing
  player — the original data has no player-6 fly row to play.**
* **Working fly path (16 of 17):** `FillFromActions` classifies a shot row as
  projectile iff `IsProjectile` (`SkillVisualCatalog.cs:380-389`: phase `shot`,
  not on-target, `FlyingTime>0`, suffix `_fl/_pr/_fo`) ⇒
  `SkillVisualPartKind.Projectile` (`TryMapPhase`, `:411-415`) ⇒
  `ShotProjectilePart` (`SkillVisualPlayback.cs:117-127`) with speed =
  distance/`FlyingTime` when target known (`:244-255`), else class `Speed`
  converted UU→Unity. `ShotProjectilePart.Core.cs:12-20` re-derives lifetime
  from `ProjectileFlightTimeCalculator` at launch distance, matching the
  original `NProjectile` travel. Every such asset is imported (see CSV).
* **The one real drop — 4204 Bleed:** `skill.dp.4204` shot `el_ice_dagger_fl`
  is an `NSkillProjectile` with `Speed=1000, AccSpeed=3000` but authored
  `FlyingTime=0`. `FillFromActions` adds `phase:shot missing
  field=FlyingTime` and **skips the action** (`SkillVisualCatalog.cs:253-257,
  296-297`), so no projectile spawns (casting/pr/explosion parts still play;
  status `Missing`). `4088` shares the visual via `desc=skill.dp.4204` and
  drops identically. This is already listed in
  `skills/skill-visual-missing-assets.tsv` (e.g. `4204 lv1 … FlyingTime`).
* **Companion shot Emitters are not projectiles:** deepest trap in a naive
  audit. `el_aqua_swirl_pt` (1175), `el_prominence_cs` (1230),
  `mo_battle_roar_ta` (346) sit in `ShotActions` with `FlyingTime=0.4` but their
  classes are plain `Emitter` (`classes.tsv`), attach `trail`, no `Speed`.
  The catalog correctly keeps them `Stationary` on-animation-shoot parts.
  Defining “fly skill” by `phase=shot` alone overcounts; the original
  projectile test is **class super == `NSkillProjectile`** (see §3).

## 3. Census — every skill with a fly/projectile effect

Definition used for the tables: a `ShotActions` row whose `EffectClass` super is
`NSkillProjectile` in `lineageeffect.u` (`packages/classes.tsv`). In this
client that is exactly **17 rows / 17 own-visual skills** (12 distinct effect
classes; 39 `NSkillProjectile` subclasses exist in the package, the other 27
are unused by `skill.usk`). All 17 have `bSpawnOnTarget=0`; 16 have
`FlyingTime=0.4`, 4204 has `0`. Via `skillgrp.desc` pointing at one of these
visuals, **30 further skill ids** (mostly NPC/item variants, incl. 5043 and
4088) resolve to the same projectile: **47 skill ids total** reach a fly
effect, 45 play it, 2 (4204, 4088) drop it on `FlyingTime=0`.

Full machine-readable tables:

* `skill-fly-effects.csv` — 17 own-visual projectile rows + explicit negative
  rows for player 6 and 54 (`skill_id | name | visual_key | effect_class |
  effect_super | flying_time | speed | acc_speed | attach | on_target |
  skillgrp_desc | ani_char | hit_time | asset_imported | asset_path |
  catalog_reads | catalog_plays | note`).
* `skill-fly-effects-desc-follow.csv` — the 30 desc-routed ids.

Summary (own-visual, `plays` = catalog emits a `Projectile` part with an
imported prefab):

| skill | name | effect | FlyingTime | asset | reads | plays |
|---|---|---|---:|---|---|---|
| 345 | Sonic Rage | `at_sonic_rage_fl` | 0.4 | yes | yes | yes |
| 346 | Raging Force | `oa_force_rage_fl` | 0.4 | yes | yes | yes |
| 1159 | Curse Death Link | `el_flame_strike_fl` | 0.4 | yes | yes | yes |
| 1175 | Aqua Swirl | `el_aqua_swirl_fl` | 0.4 | yes | yes | yes |
| 1177 | Wind Strike | `el_wind_strike_fl` | 0.4 | yes | yes | yes |
| 1178 | Twister | `el_twister_fl` | 0.4 | yes | yes | yes |
| 1181 | Flame Strike | `el_flame_strike_fl` | 0.4 | yes | yes | yes |
| 1220 | Blaze | `el_flame_strike_fl` | 0.4 | yes | yes | yes |
| 1230 | Prominence | `el_prominence_fl` | 0.4 | yes | yes | yes |
| 1237 | Ice Dagger | `el_ice_dagger_fl` | 0.4 | yes | yes | yes |
| 1239 | Hurricane | `el_hurricane_fl` | 0.4 | yes | yes | yes |
| 1419 | Volcano | `s_u807_fl` (Speed 500) | 0.4 | yes | yes | yes |
| 4204 | Bleed | `el_ice_dagger_fl` | **0** | yes | yes | **no — dropped** |
| 4236 | Decrease Heal | `el_hurricane_fl` | 0.4 | yes | yes | yes |
| 4289 | Wyvern Breath | `mu_wyvern_breath_fl` | 0.4 | yes | yes | yes |
| 4573 | NPC Sonic Blaster | `at_sonic_blast_fl` | 0.4 | yes | yes | yes |
| 4607 | Magma Attack | `el_flame_strike_fl` | 0.4 | yes | yes | yes |
| 6 | Sonic Blaster (player) | — none in original — | — | n/a | no visual row | animation+sound only |
| 54 | Force Blaster | — none in original — | — | n/a | no visual row | animation+sound only |

Desc-routed fly ids (30): 1176 Tempest, 1289 Inferno, 1290 Blizzard,
1291 Demon Wind, 3165/3173/3180 Item Prominence, 3168/3175/3182 Item Hurricane,
3631 Void Flow, 4001 NPC Windstrike, 4088 Bleed (**dropped**, via 4204),
4100 NPC Prominence, 4151 NPC Windstrike-Magic, 4191 BOSS Windstrike,
4247 NPC Windstrike-Slow, 4472 NPC Strike Golem, 4560/4561 NPC Fire Burn,
4630 NPC MR-Twister, 4654/4655 NPC Death Link, 4998 Lidia-Twister,
5003 Giselle-Tempest, **5043 NPC Super Sonic Blaster** (plays `at_sonic_blast_fl`),
5056 Castle DD Wind, 5073 Quest Trap-Power Shot, 5185 Production Magic Guard,
7033 Test Flame Strike.

## 4. Gap report

1. **Player 6 / 54 have no fly data to import.** Any blade on player Sonic
   Blaster would be an invented visual (4573's) — a deliberate-divergence
   decision for the product owner, not an importer fix. If they choose it, it
   must be recorded as such, never as “the original”. (Original-vs-Fineage
   screenshot in the eventual implementation PR will show exactly this.)
2. **4204 (+4088): `FlyingTime=0` with a real projectile class.** The catalog
   treats a flying-shaped shot with zero time as missing data and drops it.
   The original native code path for a zero `FlyingTime` is inside packed
   `Engine.dll` and was not dumped; do not guess a substitute duration in the
   importer. The honest options are (a) keep the loud `Missing` until the
   native rule is known, or (b) a documented divergence: fall back to
   distance/class-`Speed` flight time. Either way it is one shared rule, not a
   4204 special case.
3. **Classification by suffix is a proxy.** `IsProjectile` keys on `_fl/_pr/_fo`
   suffixes + `FlyingTime>0`; the original keys on the class being
   `NSkillProjectile`. They agree on all 17 current rows, but the suffix rule
   would misclassify a future `Emitter` named `*_fl` (or miss an
   `NSkillProjectile` without the suffix). The lossless fix is to carry the
   class-super into the placement runtime table and classify on it.
4. **Unused projectile classes:** 27 `NSkillProjectile` subclasses (spears,
   daggers, arrows, cannon…) are not referenced by any `skill.usk` visual.
   They are presumably spawned by non-skill paths (weapon/projectile actors);
   out of scope here, listed so nobody “discovers” them as missing skills.
5. **`viz_6` naming is misleading.** The imported blade lives under
   `Effects/viz_6/` (viz named after player skill 6) while its only catalog
   route is 4573/5043. Renaming is cosmetic; routing is what matters — but the
   folder name has already caused the #2253 confusion once.

## 5. Proposed architecture (proposal only, no implementation)

One shared path `skill → fly effect`, no per-id hardcode:

1. **Data (lossless):** add `effect_super` (and keep `FlyingTime`, `Speed`,
   `AccSpeed`) to the placement runtime table from `packages/classes.tsv`;
   regenerate via the existing `build_skill_effect_placement.py` flow.
2. **Catalog:** classify projectile iff `phase==shot && effect_super=="NSkillProjectile" && !bSpawnOnTarget`, replacing the suffix
   proxy. Keep the `_fl` check only as a consistency assert that logs on
   mismatch. If `FlyingTime<=0` on a projectile row, keep today's loud
   `Missing` (skill, level, phase, effect, field) unless/until the 4204
   divergence in §4.2 is explicitly taken — then apply the one documented
   fallback (distance ÷ class `Speed`) to every such row at once.
3. **Playback:** unchanged — `ShotProjectilePart` + `ProjectileManager` already
   own travel/lifetime; `SkillVisualPlayback.ProjectileSpeed` already prefers
   `distance/FlyingTime` and falls back to class `Speed`.
4. **Missing-effect failure:** at resolve time, a projectile-class row whose
   prefab key is absent from `effect-prefabs.txt` (or whose `Resources.Load`
   fails) must throw/log at Error level naming **skill id + level + visual key
   + effect class + expected Resources path** — never silently degrade to a
   stationary part. `SkillVisualPlayback.Play` currently logs and `continue`s
   per part (`:50-55`); for `Kind==Projectile` parts that should become a
   thrown/logged data error so CI/import audits catch it. Skills with **no**
   projectile row (6, 54) must stay quiet `Status.None` — “no row” is data,
   “row but no asset” is an error.
5. **Import:** the effect importer already imports every placement effect
   class used by `skill.usk` (100% of the 17). Add an audit step to the
   existing missing-assets report: every `NSkillProjectile` shot row must have
   a prefab on disk, else the import job fails with the path. No new importer
   path is needed.
6. **Tests (for the implementation PR, red-proof):** catalog-level — (a) every
   `NSkillProjectile` shot row in the runtime placement table resolves to
   `Kind==Projectile` or appears in `MissingAssets` with `FlyingTime` named;
   (b) skill 6/54 resolve `Status.None` with no missing-asset error;
   (c) 4573/5043 resolve the same `at_sonic_blast_fl` projectile. Plus the
   required original-vs-Fineage screenshot for any window/effect touched.

## Sources index

| claim | source |
|---|---|
| skillgrp shape, 29748 rows | `dats/skillgrp.tsv` header; `dats/summary.json` |
| skill 6 empty desc / Mix06 / range 600 / hit 1.9, all 97 levels | `dats/skillgrp.tsv:7285` (lv1); full-column scan of skill_id=6 |
| skill 4573 `desc=skill.py.4573` | `dats/skillgrp.tsv:25607` |
| no `6`/`54` SkillVisualEffect; 243 visuals, 522 LocateEffects | `packages/usk-dump/skill.usk.json` (class census) |
| 4573 phases + FlyingTime 0.4 | `skill.usk.json` export `4573`; `skills/skill-effect-placement.tsv` |
| `at_sonic_blast_fl` NSkillProjectile, Speed/AccSpeed/emitters | `packages/classes.tsv:684`; `lineageeffect.u.part01.json` export 42; private `lineageeffect.u/at_sonic_blast_fl.uc` |
| SkillVisualEffect/NMagicInfo/NProjectile contract | private `Engine.u/SkillVisualEffect.uc`, `SkillAction_LocateEffect.uc`, `NSkillProjectile.uc`, `NProjectile.uc`, `Actor.uc:197-373` (read-only dumps) |
| no separate fly packet; hitTime in MagicSkillUse | Mobius `MagicSkillUse.java:60-84`, `MagicSkillLaunched.java:60-72` (`ref/mobius-ct0-interlude/…/serverpackets/`) |
| Mobius skill 6 hitTime 1900 / castRange 600 | `dist/game/data/stats/skills/00000-00099.xml:158-178` |
| SpAtk18 notifies, no AnimNotify_Effect | `Assets/StreamingAssets/Data/Meta/AnimNotifies/anim-sequence-notifies.tsv:1565-1571,1787-1790` |
| Fineage resolve/classify/play + 4573≠6 note | `SkillVisualCatalog.cs:69,253-257,296,352,380-389,411-415`; `SkillVisualPlayback.cs:20-21,50-55,117-127,244-255`; `SkillVisualRuntime.cs:46-63`; `SkillVisualEffectDispatch.cs:9` |
| asset present under viz_6 | `Assets/StreamingAssets/Data/Meta/SkillVisual/effect-prefabs.txt:24-25`; `Assets/Resources/Data/Effects/viz_6/at_sonic_blast_fl/` |
| prior Sonic Blaster note | `skills/gap-report.md` §“Sonic Blaster (skill 6)” |
