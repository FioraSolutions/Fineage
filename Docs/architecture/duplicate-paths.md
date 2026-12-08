# Duplicate paths — audit (#2042)

Read-only inventory of places where the project does the same thing by more than one path. **No code
changed in this audit.** Each row is one cluster; the unification PRs are handed out separately and
must not layer a wrapper over the second path — one path stays, the others are deleted.

Columns: what the cluster does · path A · path B (and further) · who calls which · what to keep ·
migration plan · CI guard.

Status legend: `open` — nothing started; `in flight` — covered by a PR listed below.

---

## 1. UE2 shader props

| | |
|---|---|
| **What** | Where a `*.props.txt` shader/material record lives and who reads it |
| **Path A** | `Data/Textures/<pkg>/<Class>/<Name>.props.txt` (umodel class folders: `Shader/`, `TexPanner/`, `Combiner/`, `FinalBlend/`, …) — 1066 in `Shader/` |
| **Path B** | `Data/SysTextures/<pkg>/Materials/<Name>.props.txt` — 95 files, the actor skins (#2040) |
| **Path C** | `Data/StaticMeshes/<pkg>/…/*.props.txt` — 213 files, static meshes |
| **Who calls** | Runtime/bake: `L2ActorMaterialSetup.CollectPropsIndex`, `L2Ue2MaterialRuntime`, `L2TwoSidedMaterials`, `L2T3DStaticMeshImporter`; writer: `tools/interlude-extract/import_ue2_props.py`; checker: `check_props_corpus.py`; index: `build_ue2_props_index.py` → `Data/Meta/Materials/ue2-props-index.tsv` |
| **Keep** | One writer (`import_ue2_props.py`), one index, one reader. `Data/Textures` props stay in the umodel class folder (`Shader/` is the UE2 class name, not a second location). No props name exists under two folders of the same package (0 collisions) |
| **Guard** | `scripts/check-ue2-material-single-path.py` (in `ci-client-guards.sh`): props layout per root, plus the `.mat` twin check below |
| **Status** | `resolved` — the roots are distinct by asset kind (world texture-package props, actor skins, static-mesh props); nothing to move |

### 1a. `.mat` in `Textures/<pkg>/Shader/` vs `Textures/<pkg>/Materials/`

| | |
|---|---|
| **What** | Unity materials (`.mat`) of the same package and name stored in both folders (different content, different GUIDs) |
| **Done** | 120 Shader/ twins removed (+ their `.meta`). Each had 0 GUID references (only its own `.meta`) and 0 `Shader/<name>.mat` path references in code/data; scenes/prefabs use the `Materials/` GUID. Canonical: `Textures/<pkg>/Materials/` (`TextureUtils.GetMaterialPath`, brush/material builders write there) |
| **Remaining** | 406 `.mat` only in `Shader/` (no twin); 2 of them are GUID-referenced water materials (`FX_E_T/Shader/WaterShader01.mat`, `ssq_water_01sh.mat`). `L2InterludeWaterVolumes.LoadUeMaterial` still probes `Shader/` then `Materials/` |
| **Guard** | `scripts/check-ue2-material-single-path.py`: fails if the same `.mat` name exists in both `Textures/<pkg>/Shader/` and `Textures/<pkg>/Materials/` (case-insensitive) |
| **Status** | twins `resolved`; follow-up after the terrain PR: decide the 406 Shader/-only `.mat` and drop the `Shader/` probe from `LoadUeMaterial` |

## 2. Material property writes (cull / blend / zwrite / cutoff)

| | |
|---|---|
| **What** | Code that writes render state into a material |
| **Path A** | `L2Ue2MaterialApply` — the single apply point for UE2 materials (`_Cull`, `_SrcBlend`, `_ZWrite`, `_AlphaClip`) |
| **Path B** | `L2MaterialBuilder.Save.Core/Helpers` — the terrain/brush builder writes `_Cull`, `_AlphaClip`, `_AlphaClipThreshold` itself |
| **Path C** | `L2SkyBackdropMaterial`, `L2WaterMaterial`, `EntityStunStars`, `QuestOverheadDirectionArrow`, `L2ActorFade`, `ItemDropMaterialService`, `WeaponAttachMirrorMaterials` — each writes a subset directly |
| **Who calls** | Runtime and bake, no shared entry |
| **Keep** | `L2Ue2MaterialApply` as the only writer of props-derived state; the ad-hoc writers may set *their own* presentation state but must not re-derive original props |
| **Plan** | Route each of the B/C sites through `ApplyToMaterial`; where a site genuinely needs an override (UI arrow, stun stars), give it an explicit `Apply` overload so the exception is visible |
| **Guard** | a `ci-client-guards` rule that a `SetFloat("_Cull"|"_ZWrite"|"_SrcBlend"|"_Cutoff")` outside `L2Ue2MaterialApply` fails unless the file is on a short, commented allowlist |
| **Status** | `open` (allowlist exists in tests only) |

## 3. Two-sided / alpha-test decisions

| | |
|---|---|
| **What** | Deciding whether a surface is two-sided and whether it alpha-clips |
| **Path A** | `L2TwoSidedMaterials` + `L2Ue2ShaderProps` (`CullFor`, props eval) |
| **Path B** | `L2ActorMaterialSetup` inline checks (`IsKeywordEnabled("_ALPHATEST_ON")`, `GetFloat("_AlphaClip")`) |
| **Path C** | `LoginForestPresenter`, `L2ActorLightCapture` — their own `HasProperty("_AlphaClip")` probes |
| **Who calls** | Runtime setup, world bake, lobby |
| **Keep** | One `L2Ue2PropsEval` view (already the props struct) queried by all three |
| **Plan** | Replace the inline probes with the eval object; delete `L2ActorMaterialSetup`'s private keyword test |
| **Guard** | EditMode test that no `GetFloat("_AlphaClip")` exists outside the eval type |
| **Status** | `open` |

## 4. Item icons

| | |
|---|---|
| **What** | Turning an icon name into a texture |
| **Path A** | `ItemIconIndex` — `Data/SysTextures/Icon` + `_icon-index` manifest, returns a reason on miss |
| **Path B** | `ItemDropMaterialService.Load.Helpers` — `Data/SysTextures/Icon/<name>`, then the `"<name> 1"` variant |
| **Path C** | `InterludeActionIcons` — its own `Data/SysTextures/Icon/` prefix for action icons |
| **Path D** | `L2HtmlRenderer.ParseAttrs` — parses `icon.` names straight into a Resources path |
| **Who calls** | UI slots (A), drop visuals (B), action bar (C), HTML windows (D) |
| **Keep** | `ItemIconIndex` for items; action icons are a **different** original set (`icon.actionNNN`) and stay a separate declared table, not a second filesystem probe |
| **Plan** | B and D go through the index; C keeps its table but resolves through the same index layer so the `" 1"` fallback exists once, not per caller |
| **Guard** | test that `Data/SysTextures/Icon/` is only spelled in `ItemIconIndex` |
| **Status** | `open` |

## 5. Duplicated asset files by a trailing ` N` suffix

| | |
|---|---|
| **What** | A second physical copy of the same original asset (`foo.png` and `foo 1.png`) |
| **Path A** | `<pkg>/foo.png` |
| **Path B** | `<pkg>/foo 1.png` (and ` 2`, ` 3` …) |
| **Count** | 219 files: SysTextures 174, Textures 39, UI 5, StaticMeshes 1 — plus their `.meta` |
| **Who calls** | Nothing chooses between them on purpose; the `" 1"` copies are what the importer produced on a second run, and some call sites hardcode the suffix (`ItemDropMaterialService`) |
| **Keep** | The unsuffixed name |
| **Plan** | For each pair compare bytes; keep one, rewrite the hardcoded call sites, delete the rest together with their `.meta` |
| **Guard** | CI guard: an asset whose name ends in ` N` and whose unsuffixed sibling exists fails |
| **Status** | `open` — needs a byte comparison pass first, some pairs may genuinely differ |

## 6. NPC mesh / prefab resolution

| | |
|---|---|
| **What** | Turning an `npcgrp` mesh name into a prefab |
| **Path A** | `ModelTable` cache (`LoadNpc` → `LoadNpcFromFolder`, `GetOrLoadNpc`) — the table path |
| **Path B** | `EntitySpawnShared.FallbackCreate` — `TryLoadNpcBody`, village/race fallbacks built on top of `GetOrLoadNpc` |
| **Path C** | `ImportedMeshFolders` — the "is this package in the original client" test |
| **Who calls** | Spawn, table boot, fallback |
| **Keep** | A → B only; B must not build its own package strings |
| **Plan** | B keeps the *policy* (which fallback for which race) but asks A for every load; C stays the only package authority |
| **Guard** | existing `NpcMeshPrefabResolutionEditModeTests` (#2039) extended to the fallback path |
| **Status** | `open` — B already routes through `GetOrLoadNpc`, but the candidate name construction is duplicated |

## 7. Armour materials

| | |
|---|---|
| **What** | Loading `.mat` for an armour texture name |
| **Path A** | `AbstractGetCache.Armor.Helpers.LoadArmorMaterial` — canonical package + 5 candidate paths under `Data/SysTextures` |
| **Path B** | the ad-hoc variants in the same method (`{fold}/Materials/{asset}`, `{fold}.{asset}`, `{fold}/{asset}`) |
| **Who calls** | `AddArmorMaterials`, NPC cache |
| **Keep** | A |
| **Plan** | After §1 lands, the `.mat` and its props sit in one place, so the candidate list collapses to one path; delete the rest |
| **Guard** | `ArmorMaterialSlotsEditModeTests` (#2043) already names a missing slot; add a guard that only one candidate is probed |
| **Status** | `in flight` — #2043 made slots independent, still probing 5 paths |

## 8. Data tables read by more than one loader

| | |
|---|---|
| **What** | Several readers for one `Data/Meta` file |
| **Path A** | `*Table.Initialize()` (client boot) |
| **Path B** | direct `File.ReadAllLines` in tests and editor tools |
| **Path C** | `_Classic` and `_interlude` variants of the same table |
| **Who calls** | boot (A), tests/tools (B) |
| **Keep** | A; C collapses to the Interlude file only |
| **Plan** | C is done for armorgrp / etcitemgrp / weapongrp / itemname in #2043; `Npcgrp_Classic.txt`, `SkillName_Classic-eu.txt`, `SystemMsg_Classic-eu.txt` are still Classic-named and read as the only source — rename plus an audited re-extract each |
| **Guard** | `InterludeItemTablesSelfSufficientEditModeTests` (#2043) for the four done tables; same shape for the rest |
| **Status** | `in flight` — 4 of 7 tables done; 3 remain |

## 9. Bake/import duplicated between python and Unity

| | |
|---|---|
| **What** | The same import step implemented twice |
| **Path A** | `tools/interlude-extract/*.py` — extraction, props writing, index building |
| **Path B** | `Assets/Editor/*` and `Assets/Scripts/Tools/Terrain/*` — `L2T3DStaticMeshImporter`, `L2MaterialBuilder`, `L2NpcImportBatch` |
| **Who calls** | Offline vs menu/batchmode |
| **Keep** | Python owns extraction from the original client; Unity owns turning extracted data into assets. The overlap is the *props writing* (`import_ue2_props.py` vs `L2MaterialBuilder`) |
| **Plan** | Python is the only props writer; the Unity builder reads props and only writes `.mat` |
| **Guard** | a guard that no C# code writes `*.props.txt` |
| **Status** | `open` |

---

## 10. Brush / BSP texture projection and TexOscillator formula

| | |
|---|---|
| **What** | Turning an original FPoly (Base, TextureU, TextureV) into mesh UVs; evaluating a UE2 `TexOscillator` |
| **Path A** | `L2BrushBuilder.Helpers` (BSP): `dot / texture width`, Unity import width |
| **Path B** | `L2BrushBuilder.Sky`: `dot / eval.DiffuseUSize`, V unflipped |
| **Path C** | `L2InterludeWaterVolumes`: `dot` with **no** division (texel UVs, flat static sea) |
| **Oscillator** | CPU `L2Ue2MaterialChain.ApplyOsc` used `sin(rate*t + phase)`; GPU water had that copy plus a hard-coded `TexOscillator0` with `sin(2*pi*(phase + rate*t))` |
| **Keep** | `L2BrushTexCoords.ProjectUe/Project` for all three builders, divisor = original U/V size (`L2BrushTexCoords.TrySourceSize`, source PNG = mip 0). One oscillator formula: `ApplyOsc` (CPU) and `L2_Ue2OscAxis` (GPU), pinned to the live `ocean-s` capture |
| **Guard** | `L2WaterVolumeUvEditModeTests` (committed meshes == builder), `check-water-materials.py` (no texel UVs in `*_Water.asset`), `L2Ue2MaterialChainEditModeTests.Oscillator_pan_matches_the_live_ocean_s_capture` |
| **Status** | `in flight` — water PR (agent1/water-original). Open: Sky divisor still comes from props (`DiffuseUSize`), BSP from the source PNG; sky keeps unflipped V. `ocean-s`/`ocn_rot` and the 9 fps / 20-frame flipbook are constants in `L2WaterCommon.hlsl` because their props are not in the corpus (see `water.md`) |

---

## 11. Sit / stand posture (hero vs remote) and social id space

| | |
|---|---|
| **What** | Applying server `ChangeWaitType` and `SocialAction` to a pawn |
| **Path A** | Hero: `EntityActionMachine.ApplyLocalWaitType` → `InterludeChangeWaitTypeApply.ApplyLocalHero` (stand left Idle to the clip) |
| **Path B** | Remote: `EntityActionMachine.ChangeWaitType` → `Set(Idle)` on WT_STANDING (instant wait CrossFade, stand clip lost on observers) |
| **Social** | Client catalog keyed by *panel* RequestActionUse ids (34 Dance) while the wire carries `SocialAction` ids (12 Dance) |
| **Keep** | One `EntityActionMachine.ChangeWaitType` for every pawn; `PostureTracker` (logical posture + transition + generation) is the only seat-pose store; Idle only via `CompletePostureTransition` from the stand clip end (`PlayerStateStand`). Catalog keyed by wire `SocialActionId` (Mobius `RequestActionUse` 529–598) |
| **Guard** | `UnifiedPostureEditModeTests`, `PostureAndSocialCatalogEditModeTests`; backend `SocialActionAndSitLockTests` |
| **Status** | `done` — client #2060 + backend Fineage-Backend#1198 (merged together; sit/stand 2.5 s lock and wire ids) |

---

## 12. Where a user pawn's root is set (hero vs remote)

| | |
|---|---|
| **What** | Putting a hero or a remote player on the ground when it spawns, on CharInfo refresh and when its tile finishes loading |
| **Path A** | Hero: `EntitySpawnShared.Place` → `WorldPlacement.Resolve(WalkValidate)` (server Y on a miss, silently) |
| **Path B** | Remote: `Place` + `ReapplyGroundAfterActivate` → `SettleFeet` (lowest `SkinnedMeshRenderer.bounds.min.y`) **before** `UserGear.Initialize` / `EquipAllArmors`, + a `GravityNpc` entry that re-snapped the root every frame from the *first* spawn server Y |
| **Cause** | `User_*` rigs carry one `SkinnedMeshRenderer` with `m_Mesh: 0`; body, armor and hair meshes arrive in gear init. At the first settle the only bounds were face/hair at head height, so "feet" were read at ~1.5 m and the root was lowered by that much (guard: sink < -4.2 m only). Three writers (spawn resolve, feet settle, gravity) disagreed on the reference height |
| **Keep** | `PawnPlacement.Resolve` + `EntitySpawnShared.PlaceUserPawn` for hero and remote: root = server XZ at the walk mesh within `WorldGrounding.SnapToleranceMeters` (+ `PawnFeetProfile` per-race data offset, default 0); skeleton-only `PawnFeetProfile.VerifyOnce` after gear + animator init; no gravity for users; no ground = pending + one `LogError` naming tile / L2 coords / id after the tile load |
| **Guard** | `PawnPlacementEditModeTests`, `UserGroundingEditModeTests` (incl. every `User_*`/`Player_*` rig's foot clearance, and `GravityData` returns no controller for users); `TryApplyGroundSnap` logs an error if a user reaches the NPC settle |
| **Status** | `done` for users (hero + remote). Open: NPC/monster still use `SettleFeet` (their meshes are in the prefab, so the bounds are valid) and `GravityNpc` for two NPCs; movement/stop snaps (`GroundSnapHelper.SnapToGroundOrKeep`) still keep the height silently on a miss |

---

## 13. Turning a pawn toward a target

| | |
|---|---|
| **What** | Anything that writes a pawn's yaw toward another pawn as part of an action |
| **Path A** | `PawnFacingTracker` behind `CombatFacingService`: `TurnOnce` (melee / non-bow skill, ends when aligned), `BeginFollow` (bow / magic, ends with the action). Ends on action end, `MagicSkillCanceled`, `AutoAttackStop`, actor or target death / despawn, local hero running |
| **Path B (removed, #2067)** | `PlayerController._isRotateAttacker` + `RotateToAttacker` + `IsFacingAttacker`: set on every Attack packet, cleared only when a 3D angle to a position snapshot dropped below 3 degrees. The angle includes height, so against a mob standing even slightly above or below the hero it was never reached and the hero was turned toward that spot every time he stood still, mob dead or not |
| **Path C (removed, #2067)** | Direct `_pawnYaw.RequestLook` from `EntityActionAttack` / `EntityActionSkill` (no end, no death check); unused `PlayerController.StartRotateFollow` / `UpdateFinalAngleToLookAt`, `UserEntity.FaceTowards`, `MoveAllCharacters.TurnTowardsAttacker` |
| **Keep** | The tracker is the only writer for "face that pawn"; locomotion yaw (`StepLocalPawnYaw`, `MovementData.LookAlong`) stays its own path, it faces the walk direction, not a pawn. Heading itself is server-owned (Mobius `Creature.doAttack` / `doCast` / `moveToLocation` `setHeading`); the client never reports a heading back (`ValidatePosition` drops it) |
| **Guard** | `check-single-facing-path.py` (removed names, `BeginFollow` / `TurnOnce` only from action owners, target selection files never write rotation), `PawnFacingTrackerEditModeTests` |
| **Status** | `in flight` (#2067). Open: `RotateData` / `AddRotate` / `StepRotatesBurst` / `PawnRotateStepBurstJob` (a monster-only slerp) now have no caller; delete them with their profiler marker and burst test in a follow-up. `NpcWorldApply.OnNpcHtml` still snaps the dialog NPC toward the player with `LookRotation` (interaction, one frame) |

---

## Deliberate non-duplicates (record so they are not "unified" by mistake)

- `Data/Textures` (world) vs `Data/SysTextures` (actor skins) vs `Data/StaticMeshes` (mesh props) — three
  different original roots, not one path split in two.
- `L2HP`, `L2Grass`, `L2LeafLit` — different original shader families; only the *leaf* cluster was unified
  (#2040).
- Action icons (`icon.actionNNN`) vs item icons (`etc_*`, `armor_*`, …) — different original sets.

---

## UU scale (1 m = 52.5 UU)

| | |
|---|---|
| **What** | Converting L2/UE2 world units to Unity meters and back |
| **Was** | `VectorUtils.L2UuToUnity = 1f / 52.5f` existed, but 30+ C# files hard-coded `52.5f` (npcgrp, water volumes, static meshes, terrain generator, deco, effects, Yebis capture, ambient sound, nameplates, pet summon, RescaleMeshes, tests) |
| **Keep** | One definition: `L2WorldUnits.UuPerMeter = 52.5f` and `UuToUnity = 1f / UuPerMeter`, in `Fineage.Domain/World/L2DecoGenerator.cs` (engine-free, so `tools/client-domain.Tests` can link it; `VectorUtils` uses UnityEngine). `VectorUtils.L2UuToUnity` and the local aliases now reference it |
| **Guard** | `scripts/check-uu-scale-single-definition.py` in `ci-client-guards.sh`: fails on a bare `52.5` literal in any `.cs` code line outside that definition (lines starting with `//` ignored) |
| **Status** | `resolved` for C# (agent 1). Follow-up: HLSL/shader literals (`L2FxCoreGeometryTest.hlsl`, `L2FxBeamSegment.hlsl`, `L2WaterCommon.hlsl`, `L2StaticMeshModulate2X`, `L2TerrainLayerModulate2X`, `L2TerrainSplatModulate2X`) and python `tools/interlude-extract/build_login_vista.py` (`UU = 52.5`), `build_render_parity.py` (`UU_TO_M = 1.0 / 52.5`) |
