# SpAtk phase name: one resolver, measured blast radius

Follow-up to #2148 (Sonic Focus, the reported symptom). Card for the shared fix: #2150.

## What was claimed, what is measured

Claim under test: *"the two resolvers disagree, so all 65 tag-`X` skills break."*

The divergence is real. The "all 65 break" part is not exact, because a skill only breaks
on a path that **waits** for the phase finish event:

| execution path | where it starts | waits for finish? |
|---|---|---|
| magic `ExecuteSkillOverride` | `NewMagicSkillsState.Helpers.cs:73` / `:101` | **no** — awaits `CastMid` / `CastEnd` / `MagicShot` (`ResolveOverrideCompletionEventName`), never an SpAtk name |
| physical self `APPLY_SELF_SKILL` | `NewPhysicalSkillsState.Helpers.cs:48` → `PlayMixCast` | **yes** — `SkillExecutor.ExecuteSkill` → `SkillAnimationRunner.StartRun` → `AsyncPlayAnimationTrigger(spatk)` |
| physical target `READY_TO_ACT` | `NewPhysicalSkillsState.Helpers.cs:21` → `PlayMixCast` | **yes** — same runner |

## The mechanism

Two independent resolvers produce the name of the same animator phase:

1. **Play.** `SkillAnimationResolver.ResolvePlayableCombatState` (since removed; the play side now reads `ResolveCombatPhase(...).StateName`) rewrites `SpAtk06_*` → `SpAtk06_hand`
   (`SkillAnimationResolver.cs:143-148`), called from `AnimationManager.Helpers.cs:96`;
   `CastClipPlayable.Play.SpAtkCombat.cs:23` stores it as `_finishName`, and the SMB reports it back.
2. **Await.** `AnimationManager.ResolveAwaitFinishName` (`AnimationManager.Helpers.cs:160-187`) does not.
   Its early return fires first (`:172-175`) because `SkillAnimationDatabase.GetSpAtkCombatClip("SpAtk06_dual", …)`
   is non-null — `LineageWarriorAnimAlias.tsv` maps every weapon token of `SpAtk06` onto the
   `SpAtk06_Hand_<Race>` take, so the raw name looks playable and is stored as the expected name.

`AnimationManager.AwaitFinish.Helpers.cs:35-42` compares the two names with `string.Equals`, finds
`SpAtk06_hand` ≠ `SpAtk06_dual`, returns `false`, and the completion event is dropped. The runner
never advances (`SkillAnimationRunner.cs:43-49`), `OnAllAnimationFinished` never fires, and the cast
channel that `MagicSkillPresentation.EnterCast` opened at `MagicSkillPresentation.Helpers.cs:38` is only
released on state exit (`AbstractAttackEvents.Helpers.cs:9-10`).

## Numbers

Measured (pre-fix) with an offline Python replica of the resolver, since removed (582 792 runs: every `skillgrp`
row with an `AnimationCombo_Interlude` tag × its phases × 6 weapon tokens × 14 body tokens).

| item | value |
|---|---|
| matrix runs | 582 792 |
| skills with SpAtk phases / skill-levels | 176 / 5 320 |
| divergent names (play ≠ await) | 57 330 runs, 819 skill-levels, 65 skills |
| **broken** (divergence on a path that waits) | 47 040 runs, 672 skill-levels, **63 skills** |
| broken and reachable in `skillgrp` classes | **56 skills**, 644 skill-levels, 6 345 runs |
| reachability unknown (no class row) | 7 skills: 395, 396, 3134, 3137, 3159, 3632, 3633 |
| broken paths | self `APPLY_SELF_SKILL` 45 150, target `READY_TO_ACT` 1 890 |
| reachable broken paths | self 6 295, target 50 |
| not broken | magic `ExecuteSkillOverride` — 147 skill-levels, incl. 69 Sacrifice and 1299 Servitor Empowerment |
| weapons that diverge | `1HS`, `2HS`, `pole`, `dual`, `bow` — **`hand` never diverges** |
| phase involved | `SpAtk06` only (tag `X`) |

Cross-check: `Docs/skill-visual-audit/audit-table.tsv` independently marks `SpAtk06` as
`playable_clip` for `hand` and `missing_clip` for the other five tokens, e.g. skill 8 / MFighter.

## Table: one row per affected skill (63)

`levels` = how many `skillgrp` levels of that skill carry the tag; every one of them diverges on
each of the 5 non-hand weapon tokens. `play name` / `await name` are what
`ResolvePlayableCombatState` and `ResolveAwaitFinishName` (both since removed) returned for the same input.

| skill | name | target | levels | path | waits for finish | play name | await name |
|---|---|---|---|---|---|---|---|
| 4 | Dash | SELF | 2 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 8 | Sonic Focus | SELF | 7 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 50 | Focused Force | SELF | 7 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 75 | Detect Insect Weakness | SELF | 1 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 76 | Bear Spirit Totem | SELF | 1 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 78 | War Cry | SELF | 2 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 80 | Detect Monster Weakness | SELF | 1 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 82 | Majesty | SELF | 3 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 83 | Wolf Spirit Totem | SELF | 1 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 87 | Detect Animal Weakness | SELF | 1 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 88 | Detect Dragon Weakness | SELF | 1 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 94 | Rage | SELF | 2 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 99 | Rapid Shot | SELF | 62 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 104 | Detect Plant Weakness | SELF | 1 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 109 | Ogre Spirit Totem | SELF | 1 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 110 | Ultimate Defense | SELF | 62 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 111 | Ultimate Evasion | SELF | 62 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 112 | Deflect Arrow | SELF | 64 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 121 | Battle Roar | SELF | 36 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 130 | Thrill Fight | SELF | 32 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 131 | Hawk Eye | SELF | 33 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 139 | Guts | SELF | 3 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 176 | Frenzy | SELF | 3 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 181 | Revival | SELF | 1 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 282 | Puma Spirit Totem | SELF | 1 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 287 | Lionheart | SELF | 3 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 292 | Bison Spirit Totem | SELF | 1 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 297 | Duelist Spirit | SELF | 2 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 298 | Rabbit Spirit Totem | SELF | 1 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 313 | Snipe | SELF | 68 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 341 | Touch of Life | ONE | 1 | target `READY_TO_ACT` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 342 | Touch of Death | ONE | 1 | target `READY_TO_ACT` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 355 | Focus Death | SELF | 1 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 356 | Focus Chance | SELF | 1 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 357 | Focus Power | SELF | 1 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 358 | Bluff | ONE | 1 | target `READY_TO_ACT` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 359 | Eye of Hunter | SELF | 1 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 360 | Eye of Slayer | SELF | 1 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 368 | Vengeance | AURA | 1 | target `READY_TO_ACT` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 395 | Heroic Miracle | SELF | 1 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 396 | Heroic Berserker | SELF | 1 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 406 | Angelic Icon | SELF | 3 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 410 | Mortal Strike | SELF | 63 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 411 | Stealth | SELF | 63 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 413 | Rapid Fire | SELF | 8 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 414 | Dead Eye | SELF | 8 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 415 | Spirit of Sagittarius | SELF | 3 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 416 | Blessing of Sagittarius | SELF | 3 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 417 | Pain of Sagittarius | SELF | 5 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 420 | Zealot | SELF | 3 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 423 | Infernal Form | SELF | 3 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 425 | Hawk Spirit Totem | SELF | 1 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 442 | Sonic Barrier | SELF | 1 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 443 | Force Barrier | SELF | 1 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 445 | Mirage | SELF | 1 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 446 | Dodge | SELF | 1 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 447 | Counterattack | SELF | 1 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 451 | Sonic Move | SELF | 2 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 3134 | Item Skill: Duel Might | UNKNOWN | 10 | target `READY_TO_ACT` (targetType unknown) | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 3137 | Item Skill: Duel Weakness | UNKNOWN | 10 | target `READY_TO_ACT` (targetType unknown) | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 3159 | Item Skill: Stealth | UNKNOWN | 3 | target `READY_TO_ACT` (targetType unknown) | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 3632 | Clan Gate | SELF | 1 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |
| 3633 | Residential Shock Immunity | SELF | 2 | self `APPLY_SELF_SKILL` | yes | `SpAtk06_hand` | `SpAtk06_<weapon>` |

`<weapon>` in the await column is the equipped token (`1HS`, `2HS`, `pole`, `dual`, `bow`); with
bare hands both sides already agree on `SpAtk06_hand`.

**Not broken** (divergence exists, but the path never waits for an SpAtk name — magic
`ExecuteSkillOverride`): 69 Sacrifice (ONE), 1299 Servitor Empowerment (SERVITOR). All other
tag-`X` skills are broken on every non-`hand` weapon for every body token.

## What the fix must do

One resolver returns `{ clip, finishName }`; play (`TryPlayCombatCrossFade`) and await
(`ResolveAwaitFinishName`) both read the name from it, and `ResolveAwaitFinishName` becomes a thin
delegate. The `_hand` substitution lives in exactly one place. Missing clip → `LogError` with
`skillId`, phase, body token and the expected clip name/path. Mix04/Mix05 without a Dual take is a
separate commit: explicit error, no playback, no substitution, no hang.

## Status after the fix

`SkillAnimationResolver.ResolveCombatPhase` is that one resolver. It returns a
`CombatPhaseResolution` carrying the state to play, the clip that carries it, the expected clip
path, and the resolution status; `StateName` is both what the play side cross-fades / plays and
what the await side stores as the expected finish name, so the two cannot diverge.
`ResolvePlayableCombatState` was a thin delegate to it (removed in step 7 PR A) and `ResolveAwaitFinishName` is gone —
`AnimationManager.ResolveCombatPhaseForObject` resolves once and passes the same object down
(`preparedCombatPhase`) to the play side.

The `SpAtk06_*` → `SpAtk06_hand` collapse is no longer keyed on the phase name:
`SkillAnimationDatabase.SpAtkWeaponTakeCollapsesToHand` compares the resolved Resources takes of
the weapon token and the bare-hand token, so every slot the original client authored that way
collapses automatically.

The regression is `SkillAnimationPhaseNameMatrixEditModeTests` (C#, EditMode): the full matrix
(skill × weapon × body) through the real production entry points, plus the Sonic Focus / Touch of
Death cases. It was RED before the fix (the 63 skills / 672 levels / 47 040 runs above) and is GREEN
after. The offline Python replica (`scripts/skill-visual-audit/resolve-matrix.py`) replicated the
removed await-side resolver and was deleted (#2152 Part 3): a second copy of the mapping would drift.

## Mix04/Mix05 without a Dual take

The second defect on the same runner: a Mix phase whose take the original client only authored for
`dual` (SpAtk07/12/21, SpAtk08/13/22). The resolver reports it as `CombatPhaseStatus.MissingClip` —
the state name is not rewritten and no clip is borrowed. `AsyncPlayAnimationTrigger` settles the phase at once for it: one `LogError` naming skill, phase,
race and expected clip path (the same error the resolver emits, deduplicated to one line per
skill/body/take), no playback, no substitution, no await registered at all, and the cast channel
this phase had open is released in the same call. The returned task is already complete, so the
runner advances through the remaining phases and calls `onComplete` instead of leaving the skill
state waiting. Nothing waits, so no timeout exists anywhere on this path
(`SkillAnimationUnplayablePhaseEditModeTests`).
