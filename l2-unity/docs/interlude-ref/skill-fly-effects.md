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

> **Correction (2026-12-14, second pass).** The first revision of this doc
> concluded “player skill 6 has no flying effect in Interlude at all”. That
> conclusion is **refuted**: retail Interlude *does* show the whirlwind cast +
> the yellow-orange flying stripe for Sonic Blaster (user retail captures; the
> skill name/icon/anim are unambiguously skill 6 — see §1.0). The data files
> carry no `desc` for skill 6, so the binding lives in the **native client
> code** (`Engine.dll`, Themida-packed): a hardcoded skill-id → visual fallback
> that exists precisely for skills whose `skillgrp.desc` is empty. This
> revision documents the real chain, where Fineage loses it, and the full
> candidate set bound the same way.
>
> **H5 confirmation (2026-12-14, third pass, `agent4/h5-skill-effects`).** The
> native IL fallback table is now readable in data: in High Five the same
> binding moved out of `Engine.dll` into `Skillgrp.dat:desc` (numeric id) →
> `LineageSkillEffect.u` class `l2_<id>_skill` (`SkillID`, `CastingAction` /
> `ShotAction` / `ExplosionAction`, `FlyingTime`). For skill 6 H5 binds
> `desc="6"` → `l2_6_skill`: cast `at_fatal_strike_ca`, fly `at_sonic_blast_fl`
> (`NSkillProjectile`, Speed 1000 / AccSpeed 3000, `FlyingTime=0.4`), impact
> `at_sonic_blast_ta` — **exactly the IL `skill.py.4573` tree** (§1.7). The
> same empty-desc IL family resolves in H5: **7** reuses
> `at_sonic_blast_fl` (+`m_u006_d` area impact), **35** flies `m_u000_c`
> (+`m_u006_d`/`m_u006_e`), **54** flies `m_u006_c`. All key effect classes
> exist in IL `LineageEffect.u`. Full map: `skill-effects-h5-map.csv` (1731
> IL empty-desc ids; 519 bound, 375 with a shot phase, 1210 still empty in H5).

## TL;DR — the root

**Sonic Blaster (skill 6) flies in retail.** The cast whirlwind is
`at_fatal_strike_ca` (Emitter: `SpriteEmitter4` “FlowIn” + `MeshEmitter12`
“Wave” + `MeshEmitter11`) and the flying yellow-orange stripe is
`at_sonic_blast_fl` (`NSkillProjectile`, `Speed=1000`, `AccSpeed=3000`,
emitters `SpriteEmitter9` “Tail” / `SpriteEmitter10` “Ticks” / `MeshEmitter4`
“MeshBlade”). Together with the impact `at_sonic_blast_ta` they form the
authored visual **`skill.py.4573`** (“NPC Sonic Blaster”, `FlyingTime=0.4`).

The catch: **`skillgrp.desc` is empty for every level of skill 6**, and
`skill.usk` contains no `SkillVisualEffect` named `6` (nor `54`, `7`, `9`, `5`,
`3`). The only data-file route to that visual is NPC skill 4573’s own row
(`desc=skill.py.4573`, shared by 5043). For player skill 6 the retail client
resolves the same visual through a **native hardcoded fallback** in
`Engine.dll` (`FL2GameData::GetMSData` → `APawn::SetMagicInfo` →
`NMagicInfo.Agent`): when the `desc` string is empty, the native loader falls
back to a built-in skill-id → `SkillVisualEffect` table instead of playing
nothing. Community evidence says exactly this: MaxCheaters thread
“Skill animation” (2018) — a user adding a *custom* skill with the same grp/xml
as Sonic Blaster gets **no** visual, fixes it by copying 4573’s desc, and asks
why the original works with blank desc; the accepted answer: *“i think its
because its hardcoded in interlude as some skills dont need to have a skill usk
value”* (see §1.6 for the full trail and its limits).

**Fineage loses the effect at the catalog:** `SkillVisualCatalog.Resolve`
follows `desc` → `skill.usk` visual → own `skill.usk` row by id → `Status.None`.
Skill 6 has empty desc and no own row, so it resolves `None` and
`SkillVisualPlayback.Play` returns immediately — even though the blade prefab
is already imported (`Effects/viz_6/at_sonic_blast_fl/`). The fix is one shared
mechanism, not a per-id patch: teach the catalog the native fallback table
(skill id → authored visual) for empty-desc skills, fail loudly on any entry
whose visual/asset is missing. The table’s *proven* member is skill 6; the
remaining empty-desc ranged family (7 Sonic Storm, 35 Force Storm, 54 Force
Blaster — all `cast_style=10`, `Mix06`/`Mix07`, ranged `EnergyAttack`) is bound
by the same native mechanism and needs per-skill retail confirmation (§4).

The general fly mechanism is otherwise healthy: of the 17 own-visual projectile
visuals in `skill.usk`, 16 resolve to a `Projectile` part and play; one —
**4204 Bleed** (and 4088 via `desc`) — is dropped because its authored
`FlyingTime` is `0` while its class carries `Speed=1000`. With the hardcoded
fallback counted, **47 skill ids reach a fly effect via data files, plus skill
6 via the native fallback** (48 total; 7/35/54 pending retail capture — §3).

## 1. Sonic Blaster chain in the original

### 1.0 Identity check — the screenshot skill is skill 6

* `dats/skillname-e.tsv` lv1: id **6 = “Sonic Blaster”** (id 9 = Sonic Buster,
  id 345 = Sonic Rage). Icon `icon.skill0006`.
* `dats/skillgrp.tsv:7285` lv1 row (all 97 levels identical in kind):
  `6,1,0,28,600,10,1.9,0,Mix06,'',icon.skill0006,0,0,0,0,9,11` — Gladiator
  ranged physical, 600 range, 1.9 s hit time, `ani_char=Mix06` (the `SpAtk18`
  cast takes). Mobius agrees: `00000-00099.xml:158`
  `<skill id="6" name="Sonic Blaster">`, `castRange=600`, `hitTime=1900`,
  `operateType=A1`, description “Discharges a solid beam of sonic force toward
  a distant target…”.
* Animation: `Mix06` → `SpAtk18_*_MFighter` takes carry only
  `AnimNotify_AttackShot` + sounds (see §1.4) — no `AnimNotify_Effect`. So the
  whirlwind + stripe on the captures cannot come from the animation notifies;
  they come from the skill visual (§1.2/§1.3), triggered by the native magic
  state machine (§1.5).

### 1.1 skillgrp / skillname (player 6 family + NPC 4573/5043)

`dats/skillgrp.tsv` header: `skill_id, skill_level, oper_type, mp_consume,
cast_range, cast_style, hit_time, is_magic, ani_char, desc, icon_name, extra_eff,
is_ench, ench_skill_id, hp_consume, UNK_0, UNK_1` (29748 rows, 2630 unique ids).

| skill | name (`skillname-e.tsv`) | lv1 row | all levels | `ani_char` | `cast_style` | `desc` |
|---|---|---|---|---|---|---|
| 6 | Sonic Blaster | `skillgrp.tsv:7285` | 97 rows, lv 1–170 | `Mix06` | 10 | `''` (empty, every level) |
| 7 | Sonic Storm | lv1 | 28 levels | `Mix07` | 10 | `''` |
| 35 | Force Storm | lv1 | 28 levels | `Mix06` | 10 | `''` |
| 54 | Force Blaster | `skillgrp.tsv:4680` | — | `Mix07` | 10 | `''` (empty, every level) |
| 9 | Sonic Buster | lv1 | — | `U` | 3 | `''` (melee, 40 range — not a fly candidate) |
| 4573 | NPC Sonic Blaster | `skillgrp.tsv:25607` | 12 rows | `''` | 7 | `skill.py.4573` |
| 5043 | NPC Super Sonic Blaster | `skillgrp.tsv:28855` | lv1 `desc=skill.py.4573`, range 1200 | `''` | 7 | `skill.py.4573` |
| 345 | Sonic Rage | lv1 | — | `U` | 7 | `skill.at.345` |

Lv1 values: skill 6 — `cast_range=600, hit_time=1.9, extra_eff=0`;
skill 4573 — `cast_range=600, hit_time=1.9`. `skills/skill-visuals.tsv` lv1:
skill 6 and 54 are `resolution=skillgrp_ani_only, effect_class=''`; 4573 is
`skillgrp_desc_key` (`skill.py.4573`).

**Parser re-verification (raw bytes, parser-independent).** The decrypted
`skillgrp.dat` (`~/Projects/Fineage-ref-extracted/dat/decrypted/skillgrp.dat`)
was re-parsed directly with `tools/interlude-extract/ddf_parser.py` and the
length-prefixed UNICODE strings were also dumped byte-wise: after the
`Mix06` string for skill 6 lv1 the next field is a **zero-length** string,
immediately followed by `icon.skill0006`. Raw UTF-16LE counts: `skill.py.4573`
appears 24× in the file (4573’s rows), `icon.skill0006` 97×, `Mix06` 186×.
Full re-parse vs `dats/skillgrp.tsv`: **0 mismatches** across all 29,748 rows
(`desc`, `ani_char`, `icon_name`). The empty `desc` is a data fact, not a
column-shift bug. `dats/skillgrp.tsv:7285` is the lv1 row for skill 6.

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

**Object-ref encoding note (verified):** in `skill.usk.json` the `index` field
of an `Object` property is the UE export index **+1**; resolving `index-1`
matches the `ref` string (`export:skill:299:…:SkillAction_LocateEffect10`).
All trees below use the corrected resolution.

Object paths are `skill.<outer>.<name>` where `<outer>` is the package export
(e.g. `skill.py.4573` = outer `py`, export name `4573`); the in-object `Desc`
property is a display name (Korean/localized), **not** the resolution key.

Player skill 6: **no object named `6`** among the 243 visuals (verified in
`skill.usk.json`: numeric names `5,6,7,9,54,3` all absent; names <100 are
`4,8,28,69,72,78,81,82,86,92,99`, i.e. other skills). The `py` (physical)
subpackage holds exactly 7 visuals, all NPC physicals: `4032, 4101, 4168, 4573,
4579, 4641, 4737`. The `at` subpackage holds 11: `92, 100, 190, 223, 260, 263,
344, 345, 353, 358, 361`.

NPC 4573 visual `skill.py.4573` (in `skill.usk.json`, export `4573`, class
`SkillVisualEffect`): `Desc="NPC Sonic Blaster"`, `FlyingTime=0.4`,
`CastingActions[0]` → `SkillAction_LocateEffect10` (`at_fatal_strike_ca`,
trail, `bSizeScale`), `ShotActions[0]` → `SkillAction_LocateEffect11`
(no `AttachOn` ⇒ `none`, no `bSpawnOnTarget` ⇒ false,
`EffectClass=at_sonic_blast_fl`), `ExplosionActions[0]` →
`SkillAction_LocateEffect12` (`at_sonic_blast_ta`, trail, on-target).
`skill-effect-placement.tsv` rows for 4573 match.

Sibling `skill.at.345` (Sonic Rage, `Desc="소닉 레이지"` = “Sonic Rage”,
`FlyingTime=0.4`): Casting → `at_fatal_strike_ca` (**same whirlwind**),
Shot → `at_sonic_rage_fl` (`NSkillProjectile`), Explosion →
`at_sonic_rage_ta` (on-target, `bOnMultiTarget`). Both visuals share the cast
effect — consistent with the captures’ whirlwind being `at_fatal_strike_ca`
regardless of which of the two skills is cast.

### 1.3 The flying blade classes

`packages/classes.tsv`: `system lineageeffect.u at_sonic_blast_fl
NSkillProjectile 158`; `at_sonic_blast_ta Emitter 147`. Lossless class defaults
(`packages/usk-dump/lineageeffect.u.part01.json`): `at_sonic_blast_fl`
(`NSkillProjectile`) — `Speed=1000, AccSpeed=3000, DrawScale=0.1,
bRotEmitter=true`; emitters `SpriteEmitter9`, `SpriteEmitter10`,
`MeshEmitter4` (the rotating single-particle blade + tail/ticks — the
yellow-orange stripe in flight). `at_fatal_strike_ca` (`Emitter`,
`DrawScale=0.2`): `SpriteEmitter4`, `MeshEmitter11`, `MeshEmitter12` — the
inward-flow whirlwind around the caster. `at_sonic_blast_ta` (export 44): 5
emitters incl. `MeshRing` + `Slash` mesh particles — the impact burst.
`5043` has no own visual; it reuses `skill.py.4573` through `skillgrp.desc`
(see §3 table). `at_sonic_blast_ta` is also the explosion on `skill.py.4641`
(NPC Super Strike shot phase).

`at_sonic_rage_fl` (345’s shot) is likewise `NSkillProjectile`; there are **no**
`force_blaster` / `force_storm` / `sonic_storm` effect classes in
`lineageeffect.u` (name census over all 5484 exports: `sonic*` = only
`at_sonic_blast_*`, `at_sonic_rage_*`, `mo_focus_sonic_ca/_ta`; `force*` = only
`oa_force_rage_*`). So 7/35/54, if they fly in retail, must **reuse** an
existing visual’s classes — they have no authored classes of their own.

### 1.4 Animation notifies for player 6

`ani_char=Mix06` maps to the `SpAtk18` takes. Runtime notify table
`Assets/StreamingAssets/Data/Meta/AnimNotifies/anim-sequence-notifies.tsv`:
`SpAtk18_Dual_MFighter` — `AnimNotify_AttackShot` @0.550000012 (line 1569),
`AnimNotify_Sound` @0.529 / @0.583; `SpAtk18_1HS_MFighter` — AttackShot @0.554
(line 1567); `SpAtk18_2HS_MFighter` — AttackShot @0.583 (line 1788). **No
`AnimNotify_Effect` row on any `SpAtk18_*_MFighter` take** (grep over the same
file). Lossless cross-check over `world/anims/Fighter.ukx.json.gz` (797
exports): notify classes are `AnimNotify_Sound` 413, `AnimNotify_AttackShot`
107, `AnimNotify_AttackItem` 89, `AnimNotify_AttackVoice` 30,
`AnimNotify_AttackPreShot` 8, `AnimNotify_SwimSound` 2, `AnimNotify_Channeling`
2 — **`AnimNotify_Effect` count 0** in the whole Fighter package. All 223
`AnimNotify_Effect` entries in the client belong to monster packages
(`LineageMonsters*`, `LineageNpcs*`). So the whirlwind + stripe cannot come
from animation notifies, weapon trails (`weapongrp.tsv` effects are generic
`LineageEffect.c_u000..c_u008`), `LineageWarrior.u` pawn defaults (name table:
no `sonic`, no `SpAtk`, no `SkillVisual`), `clientdata.dat` (texture ids only),
or `mobskillanimgrp.tsv` (NPC cast→anim map; 4573 rows are monsters
`scorpion`/`scarab`/`death_knight`). The visual comes from the skill-magic
state machine (§1.5) via `NMagicInfo.Agent`.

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
visual’s authored flight budget (0.4 s for every projectile visual in this
client except 4204’s 0); `hitTime` (skillgrp seconds → packet ms) is the whole
cast duration, **not** the flight time. `AnimNotify_AttackShot` is the
anim-side shot/hit clock (see `MeleeHitClockRules.cs:4-5` citing
`Engine.u/AnimNotify_AttackShot.uc`); the visual shot phase is triggered from
`NMagicInfo` stage state, not from an `AnimNotify_Effect`.

`NMagicInfo.Agent` is assigned **natively**: no `.Agent =` write exists in any
committed `.uc` dump (`scripts/Engine.u`, `Interface.u`, `UWindow.u`);
`Engine.dll` exports the whole chain as symbols —
`FL2GameData::GetMSData@FL2GameData@@QAEPAUFL2MagicSkillData@@HH@Z`
(skill id, level → `FL2MagicSkillData*`, the native `skillgrp.dat` loader),
`APawn::SetMagicInfo@APawn@@QAEHHHMMPAVAActor@@MPAUFL2MagicSkillData@@@Z`,
`UGameEngine::OnReceiveMagicSkillUse`, `USkillVisualEffect::TriggerShot` etc.
`FL2GameData` loads `skillgrp.dat` natively; the `FL2MagicSkillData` record
carries the desc/effect fields. When desc is empty, `SetMagicInfo` has no
data-file object to point `Agent` at — so the empty-desc fallback must live in
this native path (or in the loader’s record construction). The data files rule
out every other channel (§1.4); `Engine.dll` is Themida-packed, so the table
itself cannot be read statically (§1.6).

### 1.6 The empty-desc binding: native hardcoded fallback

Negative evidence (all channels checked, none carries the binding):

* `skillgrp.dat` raw bytes: skill 6 `desc` is a zero-length UNICODE field
  (§1.1). `skill.py.4573` occurs 24× total (4573’s 12 rows + 5043’s 12), never
  for skill 6.
* `skill.usk`: no visual named `6`/`7`/`35`/`54` (§1.2); the exports index
  (`packages/exports.part01-03.tsv`) confirms `skill.usk` is the **only**
  package containing `SkillVisualEffect` instances (243, all there).
* All other decrypted `.dat` files: `skill.py` (UTF-16LE) occurs **only** in
  `skillgrp.dat`. `clientdata`/`mobskillanimgrp`/`skillsoundgrp` carry no
  visual key.
* Unpacked string dumps: `nwindow.dll.strings.tsv` and
  `engine.dll.strings.tsv` contain **0** hits for `sonic_blast`,
  `fatal_strike`, `skill.py`, `4573`. `LineageWarrior.u` name table: 0 hits for
  `sonic`/`SkillVisual`/`SpAtk18` (pawn class only knows `MMagic`/`FMagic` anim
  names).
* `Engine.dll` (the ref client build, `system/Engine.dll`, 30,359,572 bytes,
  Feb 2007 build dates shared with `skillgrp.dat`/`skill.usk`) is
  **Themida-packed**: sections `01a89000` (main, unnamed), `.rsrc`, `.idata`,
  `Themida`; `objdump -d` over the export RVAs yields no code. Static reads of
  the packed file bytes cannot confirm or refute a string table — runtime
  strings are encrypted until unpack.

Positive evidence:

1. **Retail behavior (user captures):** Gladiator/Duelist casts Sonic Blaster;
   whirlwind cast effect around the caster, then a yellow-orange stripe flies
   to the target. The pair matches `skill.py.4573`’s authored tree exactly
   (cast `at_fatal_strike_ca` + shot `at_sonic_blast_fl`), and skill 6’s data
   (§1.0) leaves no doubt it is skill 6, not Sonic Buster (9, melee `U` anim,
   40 range) and not Sonic Rage (345, bound by its own `desc` to
   `at_sonic_rage_fl`).
2. **Community primary source (MaxCheaters, “Skill animation”, 2018-06-30,
   thread 222644):** a developer copied Sonic Blaster’s grp/xml into a *new*
   custom skill id and got the animation but **no visual**; putting NPC Sonic
   Blaster’s desc (`4573`) fixed it. Asked why the original works with blank
   desc, the thread’s conclusion: *“i think its because its hardcoded in
   interlude as some skills dont need to have a skill usk value”*. A companion
   thread (170369) states the general rule from the other side: with a custom
   system, empty desc = no visual — originals are the exception.
3. **Scale argument:** 1,731 distinct skill ids (17,587 rows) have empty desc.
   Most are melee/passive/NPC rows that legitimately play animation+sound only.
   The native fallback is a *table*, not a blanket rule — it binds specific
   ids to authored visuals. The ranged `cast_style=10` family (below) is
   exactly the shape that needs it.

Sibling family bound by the same mechanism (candidates, §4): empty desc +
`cast_style=10` + ranged + `Mix06`/`Mix07` + 1.9–2.0 s hit time occurs for
exactly **four** level-1 skills in the whole dat: **6 Sonic Blaster** (proven),
**7 Sonic Storm** (AREA, 500/1000), **35 Force Storm** (AREA, 500/1000),
**54 Force Blaster** (ONE, 600/1100). All four are `EnergyAttack` in Mobius
(`00000-00099.xml` ids 6/7/35/54). Since no `*_storm`/`force_blaster` effect
classes exist (§1.3), each of 7/35/54 either reuses an existing visual (most
likely a sonic-blast variant) or plays cast-only. Which one is a retail-capture
question for the implementation PR — this doc does not guess (§4, §5).

Evidential limit, stated plainly: the fallback **table contents** cannot be
dumped from this Mac (Themida). What is proven is (a) the data files contain
no binding for skill 6, (b) retail shows the `skill.py.4573` tree for skill 6,
(c) the client-native path (`GetMSData`/`SetMagicInfo`/`NMagicInfo.Agent`) is
the only remaining channel, and (d) independent community reports describe the
same hardcoded behavior. The implementation PR must therefore treat the
fallback table as **extracted reference data to be verified per skill by
retail capture**, starting with the proven 6 → `skill.py.4573` row.

### 1.7 H5 data binding — the IL fallback table, moved into data

Starting with Kamael, NCSoft took the skill → visual map out of `Engine.dll`
and put it in client data. High Five (installer in
`~/Downloads/Lineage_II_High_FiveInstaller.zip`, InstallShield cabs extracted
outside the repo) proves the exact shape:

1. **`Skillgrp.dat` (H5, `Lineage2Ver413`) grew two UNICODE columns and a
   numeric `desc`.** Its schema differs from Interlude (see “H5 skillgrp
   schema” below). The `desc` slot that is empty for IL skill 6 now holds
   the **decimal string of the visual id**: skill 6 → `desc="6"`, 7 → `"7"`,
   35 → `"35"`, 54 → `"54"`, 345 → `"345"`, 5043 → `"4573"`. One IL-desc
   precedent already existed (IL skill 21 → `desc=1012` text in
   `skillname` routing, §1.2); H5 generalizes it to *every* bound skill.
2. **`system/LineageSkillEffect.u` (Ver111) holds one `L2SkillEffect`
   subclass per visual id**, named `l2_<id>_skill`
   (1,471 classes). Each class default carries `SkillID`, `Desc`,
   `CastingAction[]`, `ShotAction[]`, `ExplosionAction[]`, `FlyingTime`,
   and its `L2EffectEmitter` subobjects carry `EffectClass`,
   `AttachOn`, `bSpawnOnTarget`, `offset`, `ScaleSize`, `SpawnDelay`.
   There is **no `skill.usk` in H5** — the cab list has no `Animations\skill*`
   entry; visuals live in this `.u` instead.
3. **Resolution in H5:** `skillgrp.desc` (numeric) → class `l2_<desc>_skill`
   → its three phase arrays of `L2EffectEmitter` → each emitter’s
   `EffectClass` in `LineageEffect.u`. The native loader no longer needs a
   hardcoded table: the id *is* the key, in data.

Per-skill results for the IL empty-desc family (full rows in
`skill-effects-h5-map.csv`; `h5_source` = `Skillgrp.dat:desc=<n>->LineageSkillEffect.u:l2_<n>_skill`):

| IL id | H5 desc | cast | fly (Speed) | impact | FlyingTime |
|---|---|---|---|---|---|
| 6 Sonic Blaster | `6` | `at_fatal_strike_ca` | `at_sonic_blast_fl` (1000/3000) | `at_sonic_blast_ta` | 0.4 |
| 7 Sonic Storm | `7` | `at_fatal_strike_ca` | `at_sonic_blast_fl` (1000/3000) | `m_u006_d` + `at_sonic_blast_ta` | 0.4 |
| 35 Force Storm | `35` | `at_fatal_strike_ca` | `m_u000_c` (1000/3000) | `m_u006_d` + `m_u006_e` | 0.4 |
| 54 Force Blaster | `54` | `at_fatal_strike_ca` | `m_u006_c` (1000/3000) | `at_sonic_blast_ta` | 0.4 |
| 345 Sonic Rage (control, IL desc-bound) | `345` | `at_fatal_strike_ca` | `at_sonic_rage_fl` | `at_sonic_rage_ta` | 0.4 |

So §1.6’s open question is answered: 7/35/54 are **not** cast-only and do
**not** have dedicated `*_storm` classes — they reuse existing projectile
classes, each with its own `ShotAction`. Skill 6’s H5 tree is byte-for-byte
the IL `skill.py.4573` tree (same three effect classes, same `FlyingTime`),
which is the strongest evidence that the IL native fallback binds 6 →
`skill.py.4573` and that 7/35/54 follow the same native table in IL.

**Existence in IL.** Every effect class above exists in IL
`system/LineageEffect.u` (`packages/classes.tsv`, `file=lineageeffect.u`):
cast/impact super `Emitter`, fly super `NSkillProjectile` (all four fly
classes). Across the whole map, 519 of the 1,731 IL empty-desc ids receive
an H5 binding (375 with a `ShotAction`); 35 distinct bound effect names do
**not** exist in IL `LineageEffect.u` (“нет в IL”, flagged per-row in
`exists_in_il_*`); 1,210 ids keep empty `desc` even in H5 (genuinely
animation/sound-only or NPC rows with no authored visual); 2 ids point at a
visual id with no H5 class (4144 → `4614`, 4159 → `4159`). Only 61 bound rows
have cast+fly+impact all present in IL — the rest are partial (e.g. cast-only
buffs), which is expected: the CSV records what H5 binds, not what IL can
play unchanged.

**H5 skillgrp schema** (derived by byte-aligning the first records against
IL `skillgrp.ddf`; full parse: 65,788 rows = header count, 13 trailing bytes):

```
UINT skill_id; UINT skill_level; UINT oper_type;
UINT NEW_a; UINT NEW_b;              // NEW vs IL (mp_consume slot split in two)
INT cast_range; UINT cast_style; FLOAT hit_time; INT is_magic;
UNICODE ani_char; UNICODE desc; UNICODE icon_name; UNICODE icon2;  // icon2 NEW
UINT t1; UINT t2; UINT t3;           // 3 ints (IL had 4 incl. hp_consume)
ASCF as1; INT mid0; INT UNK_0; INT UNK_1; INT mid1; ASCF as2;       // as1/as2/mids NEW
```

`NEW_a`/`NEW_b` are not needed for the visual question and were not decoded
beyond alignment; `icon2` is empty except records like 631
(`icon.panel_2`). The load-bearing change is `desc`: empty/PATH in IL →
numeric visual id in H5.

**IL step 2 (own `skill.usk` row, empty desc) — census.** IL
`SkillVisualEffect` objects have **no `SkillID` property** (243 objects,
props are `Desc`/`CastingActions`/`ShotActions`/`ExplosionActions`/
`FlyingTime`/`ChannelingActions`); the object *name* is the numeric id.
Exactly **28** IL empty-desc ids have an own-name visual and resolve today
through `SkillVisualCatalog.Resolve` step 2 (`TrySingleUskSkill`, lines
138–146; fed by `skill-effect-placement.txt`, 238 ids / 522 rows):
81, 190, 254, 279, 1007, 1010, 1016, 1040, 1049, 1056, 1068, 1069, 1077,
1111, 1159, 1167, 1168, 1177, 1201, 1206, 1419, 2013, 2042, 4236, 4548,
5007, 5095, 5111 (0 ambiguous). `HasOfficialFlyingPart` (line 352) already
documents the 6-gap: “NPC skill 4573 is not player skill 6”. What the
catalog does **not** support is the H5-style numeric `desc` route for IL:
`IsDescPath` (line 975) requires a `skill.` prefix, so a numeric desc would
fall through to the own-row step — correct for IL today (no numeric descs),
but the H5 endpoint the implementation PR should mirror is: empty desc →
native-fallback table (this CSV filtered to `exists_in_il_*=yes`) → own-row
→ `None`.

## 2. Fineage today — why skill 6 shows no blade, and what does fly

Entry: `SkillVisualEffectDispatch.PlayIfKnown` (`SkillVisualEffectDispatch.cs:9`)
→ `SkillVisualCatalog.Resolve` (`SkillVisualCatalog.cs:69`) →
`SkillVisualPlayback.Play` (`SkillVisualPlayback.cs:20`). Resolution order in
`SkillVisualCatalog.Resolve` (lines 71–135):

1. no `skillgrp` row at all → try own `skill.usk` row by id
   (`TrySingleUskSkill`), else `Status.None`;
2. `desc` is a path (`IsDescPath`) → `TryMatchDesc` the `skill.*` visual,
   else numeric-desc follow (`FollowSkillDesc`, `:514`);
3. empty desc → falls through with `Status.None` (“ani + sound only”).

* **Skill 6 (and 7/35/54):** empty `desc` + no `skill.usk` row ⇒ `Status.None`
  ⇒ `SkillVisualPlayback.Play` returns at `SkillVisualPlayback.cs:20-21`. The
  catalog even documents the gap: `SkillVisualCatalog.cs:352` “NPC skill 4573
  is not player skill 6” (`HasOfficialFlyingPart`, `:354`), and
  `SkillVisualRuntime.ReportOfficialFlightGap` (`SkillVisualRuntime.cs:46-63`)
  deliberately stays quiet when `HasOfficialFlyingPart(6)==false`. **Root cause
  for #2253: Fineage implements only the data-file channels (1)–(3); the
  retail client’s fourth channel — the native empty-desc fallback — is
  missing.** The blade asset **is** imported —
  `Assets/Resources/Data/Effects/viz_6/at_sonic_blast_fl/at_sonic_blast_fl.prefab`
  + runtime index `effect-prefabs.txt:24` — but it is only reachable through
  skill 4573/5043's visual. Duplicates also exist under `m_u006_d_v7/`.
  **Where we lose it, precisely:** `Resolve` step (3) — empty desc short-circuits
  to `None` instead of consulting a native-fallback table
  (`skill_id → visual_key`, e.g. `6 → skill.py.4573`).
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
effect through data files, 45 play it, 2 (4204, 4088) drop it on `FlyingTime=0`.
Plus the native-fallback channel: **skill 6** → `skill.py.4573` (proven,
§1.6) — **48 ids**; skills 7/35/54 are same-family candidates pending retail
capture (they would make 51).

Full machine-readable tables:

* `skill-fly-effects.csv` — 17 own-visual projectile rows + player rows for
  6 (native-fallback → `skill.py.4573`) and 54 (candidate, unconfirmed).
  Columns: `skill_id | name | visual_key | effect_class | effect_super |
  flying_time_s | speed_uu | acc_speed_uu | attach_on | b_spawn_on_target |
  skillgrp_desc_lv1 | skillgrp_ani_char | hit_time_s_skillgrp | asset_imported |
  asset_path | catalog_reads | catalog_plays | note`.
* `skill-fly-effects-desc-follow.csv` — the 30 desc-routed ids.
* Native-fallback rows (6, and candidates 7/35/54 once captured) belong in
  the implementation PR’s runtime table, sourced from the fallback table in
  §5 — not invented here beyond the proven 6 row in the main CSV.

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
| 6 | Sonic Blaster (player) | `at_sonic_blast_fl` via `skill.py.4573` | 0.4 | yes (via 4573) | **no — native fallback missing** | **no (catalog gap)** |
| 54 | Force Blaster | candidate (same family, §1.6) | — | — | no | no — needs retail capture |
| 7 | Sonic Storm | candidate (same family, §1.6) | — | — | no | no — needs retail capture |
| 35 | Force Storm | candidate (same family, §1.6) | — | — | no | no — needs retail capture |

Desc-routed fly ids (30): 1176 Tempest, 1289 Inferno, 1290 Blizzard,
1291 Demon Wind, 3165/3173/3180 Item Prominence, 3168/3175/3182 Item Hurricane,
3631 Void Flow, 4001 NPC Windstrike, 4088 Bleed (**dropped**, via 4204),
4100 NPC Prominence, 4151 NPC Windstrike-Magic, 4191 BOSS Windstrike,
4247 NPC Windstrike-Slow, 4472 NPC Strike Golem, 4560/4561 NPC Fire Burn,
4630 NPC MR-Twister, 4654/4655 NPC Death Link, 4998 Lidia-Twister,
5003 Giselle-Tempest, **5043 NPC Super Sonic Blaster** (plays `at_sonic_blast_fl`),
5056 Castle DD Wind, 5073 Quest Trap-Power Shot, 5185 Production Magic Guard,
7033 Test Flame Strike.

**Count delta vs first revision:** +1 proven row (skill 6, native fallback).
Candidates 7/35/54 are **not** counted as rows until captured — the census
definition stays data-driven; the fallback table is a separate, retail-verified
input (§5).

## 4. Gap report

1. **Empty-desc skills have a fourth resolution channel in retail that Fineage
   lacks.** For skill 6 the missing channel is proven (retail captures +
   community primary source + exhaustive negative data search, §1.6). For
   7/35/54 the same-family signature (`cast_style=10`, empty desc, ranged
   `EnergyAttack`, `Mix06`/`Mix07`) marks them as candidates, but their
   visuals — if any — must be assigned from retail captures in the
   implementation PR, never guessed. There are no `*_storm`/`force_blaster`
   effect classes to point at (§1.3), so a capture must identify *which
   existing tree* each reuses (or cast-only).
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
   `Effects/viz_6/` (viz named after player skill 6) while its only data-file
   catalog route is 4573/5043. After the §5 fix, `viz_6` becomes accurate (it
   *is* skill 6’s blade, via `skill.py.4573`). Renaming is cosmetic either way.
6. **The fallback table is not statically extractable.** `Engine.dll` is
   Themida-packed (§1.6); the table must be built from retail captures +
   community evidence and loaded as reference data with provenance per row.
   Any row without a capture stays out of the table (loud `None`), per the
   no-silent-fallback rule.

## 5. Proposed architecture (proposal only, no implementation)

One shared path `skill → fly effect`, no per-id hardcode in code:

1. **Data (lossless):** add `effect_super` (and keep `FlyingTime`, `Speed`,
   `AccSpeed`) to the placement runtime table from `packages/classes.tsv`;
   regenerate via the existing `build_skill_effect_placement.py` flow. Add a
   separate **native-fallback table** (`skill_id → visual_key`, provenance:
   `retail-capture` / `community` / `dat`) as its own generated artifact —
   today with the single proven row `6 → skill.py.4573`.
2. **Catalog:** classify projectile iff `phase==shot && effect_super=="NSkillProjectile" && !bSpawnOnTarget`, replacing the suffix
   proxy. Keep the `_fl` check only as a consistency assert that logs on
   mismatch. Resolution order gains step (0): empty desc → native-fallback
   table lookup → existing `TryMatchDesc` machinery on the mapped visual. If
   `FlyingTime<=0` on a projectile row, keep today's loud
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
   thrown/logged data error so CI/import audits catch it. A fallback-table row
   pointing at a missing visual/asset is the same class of error: name the
   skill id and the expected visual key. Skills with **no**
   projectile row and no fallback row (54 until captured) must stay quiet
   `Status.None` — “no row” is data, “row but no asset” is an error.
5. **Import:** the effect importer already imports every placement effect
   class used by `skill.usk` (100% of the 17). Add an audit step to the
   existing missing-assets report: every `NSkillProjectile` shot row must have
   a prefab on disk, else the import job fails with the path. No new importer
   path is needed.
6. **Tests (for the implementation PR, red-proof):** catalog-level — (a) every
   `NSkillProjectile` shot row in the runtime placement table resolves to
   `Kind==Projectile` or appears in `MissingAssets` with `FlyingTime` named;
   (b) skill 6 resolves through the fallback table to the same
   `at_sonic_blast_fl` projectile as 4573/5043, with cast part
   `at_fatal_strike_ca`; skills 7/35/54 stay `Status.None` **without** a
   missing-asset error until their fallback rows are captured;
   (c) 4573/5043 resolve the same `at_sonic_blast_fl` projectile. Plus the
   required original-vs-Fineage screenshot for any window/effect touched, and
   retail captures assigning (or ruling out) 7/35/54 visuals.

## Sources index

| claim | source |
|---|---|
| skillgrp shape, 29748 rows | `dats/skillgrp.tsv` header; `dats/summary.json` |
| skill 6 empty desc / Mix06 / range 600 / hit 1.9, all 97 levels | `dats/skillgrp.tsv:7285` (lv1); full-column scan of skill_id=6; raw-byte re-parse 0 mismatches (§1.1) |
| cast_style=10 empty-desc ranged family = {6,7,35,54} | full-column scan of `dats/skillgrp.tsv` lv1 rows (§1.6) |
| skill 4573 `desc=skill.py.4573` | `dats/skillgrp.tsv:25607` |
| no `6`/`54`/`7`/`35` SkillVisualEffect; 243 visuals, 522 LocateEffects | `packages/usk-dump/skill.usk.json` (class census; numeric names <100 listed §1.2) |
| 4573 phases + FlyingTime 0.4; 345 phases | `skill.usk.json` exports `4573`/`345` (corrected index−1 resolution, §1.2); `skills/skill-effect-placement.tsv` |
| `at_sonic_blast_fl` NSkillProjectile, Speed/AccSpeed/emitters; `at_fatal_strike_ca` emitters | `packages/classes.tsv:684`; `lineageeffect.u.part01.json` exports 42/44 + emitter census (§1.3) |
| no `*_storm`/`force_blaster` classes | name census over `lineageeffect.u.part01-03.json` exports (§1.3) |
| Fighter.ukx has 0 AnimNotify_Effect | `world/anims/Fighter.ukx.json.gz` class census (§1.4) |
| SkillVisualEffect/NMagicInfo/NProjectile contract | private `Engine.u/SkillVisualEffect.uc`, `SkillAction_LocateEffect.uc`, `NSkillProjectile.uc`, `NProjectile.uc`, `Actor.uc:197-373` (read-only dumps) |
| native chain symbols (GetMSData/SetMagicInfo/OnReceiveMagicSkillUse) | `Engine.dll` export table (`objdump -p`), ref client `system/Engine.dll` (§1.5) |
| Engine.dll Themida-packed, static disasm impossible | `objdump -h` section list (§1.6) |
| hardcoded fallback (community primary) | MaxCheaters thread 222644 “Skill animation” (2018-06-30) + thread 170369 (§1.6) |
| no separate fly packet; hitTime in MagicSkillUse | Mobius `MagicSkillUse.java:60-84`, `MagicSkillLaunched.java:60-72` (`ref/mobius-ct0-interlude/…/serverpackets/`) |
| Mobius skill 6 hitTime 1900 / castRange 600; 7/35/54 EnergyAttack | `dist/game/data/stats/skills/00000-00099.xml:158-178` + ids 7/35/54 blocks |
| SpAtk18 notifies, no AnimNotify_Effect | `Assets/StreamingAssets/Data/Meta/AnimNotifies/anim-sequence-notifies.tsv:1565-1571,1787-1790` |
| Fineage resolve/classify/play + 4573≠6 note | `SkillVisualCatalog.cs:69,253-257,296,352,380-389,411-415`; `SkillVisualPlayback.cs:20-21,50-55,117-127,244-255`; `SkillVisualRuntime.cs:46-63`; `SkillVisualEffectDispatch.cs:9` |
| asset present under viz_6 | `Assets/StreamingAssets/Data/Meta/SkillVisual/effect-prefabs.txt:24-25`; `Assets/Resources/Data/Effects/viz_6/at_sonic_blast_fl/` |
| prior Sonic Blaster note (now superseded in its conclusion) | `skills/gap-report.md` §“Sonic Blaster (skill 6)” |
| H5 `desc` numeric route; `l2_<id>_skill` classes; 6/7/35/54 trees; FlyingTime 0.4 | H5 `Skillgrp.dat` (Ver413, 65,788 rows) + `LineageSkillEffect.u` (Ver111): `l2_6_skill`/`l2_7_skill`/`l2_35_skill`/`l2_54_skill` defaults (`SkillID`, `CastingAction`/`ShotAction`/`ExplosionAction`, `FlyingTime`) → `L2EffectEmitter.EffectClass` |
| H5 projectile Speed/AccSpeed (1000/3000 for the four) | H5 `LineageEffect.u` class defaults: `at_sonic_blast_fl`, `m_u006_c`, `m_u000_c` (`Speed`, `AccSpeed`) |
| IL existence of the four fly classes (`NSkillProjectile`) | `packages/classes.tsv` (`file=lineageeffect.u`): `at_sonic_blast_fl`, `m_u006_c`, `m_u000_c` super `NSkillProjectile`; casts/impacts super `Emitter` |
| full IL empty-desc → H5 map (1731 rows) | `skill-effects-h5-map.csv` (this PR) |
| IL step-2 own-row census (28 ids) + `Resolve` own-row support | `packages/usk-dump/skill.usk.json` (243 visuals, no `SkillID` prop); `SkillVisualCatalog.cs:138-146,627-635,975`; `skill-effect-placement.txt` (238 ids) |
