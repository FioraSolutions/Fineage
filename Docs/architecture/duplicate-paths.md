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
| **Done (2)** | The 406 `.mat` that lived only in `Shader/` (50 packages; no twin, so no props/values to reconcile) were moved to `Textures/<pkg>/Materials/` together with their `.meta` (pure renames, content and guid unchanged; the 2 GUID-referenced water materials `WaterShader01`, `ssq_water_01sh` keep resolving by guid). `L2InterludeWaterVolumes.LoadUeMaterial` resolves only through `TextureUtils.GetMaterialPath` (+ the old name search as last resort) |
| **Remaining** | 46 `.mat` in group sub-folders `<pkg>/<Group>/Materials/` (FX_E_T/WaterSurfaceSet 22, T_sland 12, entrance_LOD_t 1 8, L2_ETC_Textures 3, T_texture 1); `L2TileFaceAudit.AuditPackageMaterials` still lists the empty `Textures/<pkg>/Shader` dir (file is in agent2 PR #2087) |
| **Guard** | `scripts/check-ue2-material-single-path.py`: fails on any `.mat` directly in a `Textures/<pkg>/<Class>/` folder (Shader/, TexPanner/, ...) and on Editor C# that builds a `/Shader/....mat` path |
| **Status** | `resolved` for `<pkg>/Shader/`; group sub-folder `.mat` open |

## 2. Material property writes (cull / blend / zwrite / cutoff)

| | |
|---|---|
| **What** | Code that writes render state into a material |
| **Path A** | `L2Ue2MaterialApply` — the single apply point for UE2 materials (`_Cull`, `_SrcBlend`, `_ZWrite`, `_AlphaClip`) |
| **Path B** | `L2MaterialBuilder.Save.Core/Helpers` — the terrain/brush builder writes `_Cull`, `_AlphaClip`, `_AlphaClipThreshold` itself |
| **Path C** | `L2SkyBackdropMaterial`, `L2WaterMaterial`, `EntityStunStars`, `L2ActorFade`, `ItemDropMaterialService`, `WeaponAttachMirrorMaterials` — each writes a subset directly |
| **Who calls** | Runtime and bake, no shared entry |
| **Keep** | `L2Ue2MaterialApply` as the only writer of props-derived state; the ad-hoc writers may set *their own* presentation state but must not re-derive original props |
| **Plan** | Route each of the B/C sites through `ApplyToMaterial`; where a site genuinely needs an override (UI arrow, stun stars), give it an explicit `Apply` overload so the exception is visible |
| **Guard** | a `ci-client-guards` rule that a `SetFloat("_Cull"|"_ZWrite"|"_SrcBlend"|"_Cutoff")` outside `L2Ue2MaterialApply` fails unless the file is on a short, commented allowlist |
| **Done (partial)** | Guard `scripts/check-render-state-writers.py` (in `ci-client-guards.sh`): every C# file that writes `_Cull/_ZWrite/_SrcBlend/_DstBlend/_Surface/_AlphaClip/_Cutoff/_AlphaThreshold/_AlphaClipThreshold/_BlendOp/_ZTest` is on a commented allowlist with a max count. 16 files are `OWN_STATE` (sky, water, cloud, stun stars, quest arrow, fade, drop tint, glow, mirror, nameplates, terrain layer stack: presentation state of their own material). 10 files are `TO_ROUTE` (known second path, ratchet: counts may only go down). A new writer or a higher count fails CI |
| **Remaining** | Routing the `TO_ROUTE` files through `L2Ue2MaterialApply`: `L2InterludeMaterialBinder` (17 writes, incl. an `alphaRef > 0 ? … : 0.5f` default), `L2MaterialBuilder.Save.*` (8), `L2ActorMaterialSetup.Editor` (8, blend/ZWrite), `L2WeaponPrefabBuilder` (5), orc builders (4), modulate menus (4), `L2ActorRaceMaterials` (1). Needs a Unity bake to verify per-material equivalence, so not done blind |
| **Blend rule (login fern)** | The alpha-blend decision lives only in `L2Ue2MaterialChain.ApplyBlend`: an `Opacity` slot on an OB_Normal Shader blends SrcAlpha/InvSrcAlpha, whatever AlphaTest and ZWrite say (UDN Shader "Opacity"). It used to be keyed on AlphaTest or ZWrite=false, so `Primitive_INDecotree_02_1` (ZWrite true, no AlphaTest) drew as opaque rectangles. EditMode test `Every_self_contained_opacity_shader_in_the_corpus_is_alpha_blended_unless_masked` walks all ~490 committed Opacity shaders. Still a second decision: `L2InterludeMaterialBinder.FixSpeedTreeOpaque` and `L2Ue2ShaderProps.Analyze` treat "AlphaTest=false + ZWrite=true" as a solid surface (editor-baked URP Lit opaque) and `grass05_1` / `O_chain_L01` sit on `L2StaticMeshModulate2X`, which hardcodes `Blend One Zero` (cutout only, no blend). Both need a Unity bake to route |
| **Status** | guard `resolved`; routing `open` |

## 3. Two-sided / alpha-test decisions

| | |
|---|---|
| **What** | Deciding whether a surface is two-sided and whether it alpha-clips |
| **Path A** | `L2TwoSidedMaterials` + `L2Ue2ShaderProps` (`CullFor`, props eval) |
| **Path B (removed)** | Inline `GetFloat("_AlphaClip")` + `IsKeywordEnabled("_ALPHATEST_ON")` in `L2ActorMaterialSetup`, `L2InterludeMaterialBinder`, `L2ActorLightCapture` |
| **Path C (removed)** | `LoginForestPresenter` once probed materials inline; lobby now drives cutout only through `L2Ue2MaterialRuntime.RebuildAll` |
| **Who calls** | Runtime setup, world bake, lobby |
| **Keep** | Props chain: `L2TwoSidedMaterials` / `L2Ue2ShaderProps.Analyze`. **Committed** Unity material cutout: `L2Ue2MaterialApply.MaterialHasCommittedAlphaTest` (toggle + keyword written together in `Apply`) |
| **Guard** | `scripts/check-alpha-clip-probes.py` (in `ci-client-guards.sh`): `GetFloat("_AlphaClip")` outside `L2Ue2MaterialApply` and EditMode tests fails. `DuplicatePaths2042EditModeTests` pins the helper |
| **Status** | `resolved` for committed-material probes; props two-sided routing was already single-path via `L2TwoSidedMaterials` |

## 4. Item icons

| | |
|---|---|
| **What** | Turning an icon name into a texture |
| **Path A** | `ItemIconIndex` (under `Fineage.Game/Item/`) — `Data/SysTextures/Icon` + `_icon-index` manifest, `TryGetResourcePath` / `TryLoadTexture`, returns a reason on miss |
| **Path B (removed)** | `ItemDropMaterialService.Load.Helpers` built `Data/SysTextures/Icon/<bareName>` and loaded without the manifest |
| **Path C (removed)** | `InterludeActionIcons` probed `Data/SysTextures/Icon/<stem>` beside the ActionWnd `button_img` folder |
| **Who calls** | UI slots (`ItemIconResolver` / `IconManager`), drop visuals, action bar (`InterludeActionIcons` still uses its catalog for stems; sys-icon hits go through `ItemIconIndex`) |
| **Keep** | `ItemIconIndex` is the only place that spells the folder constant and the only `Resources.Load` entry for icons. Action icons remain a separate catalog (`icon.actionNNN` stems); they are not item tables |
| **Guard** | `scripts/check-icon-folder-single-path.py` (in `ci-client-guards.sh`). `ItemIconResolverEditModeTests` + `DuplicatePaths2042EditModeTests` |
| **Open** | UXML/USS `resource('Data/SysTextures/Icon/…')` in static layout (not runtime C# probes). Trailing ` N` duplicate PNGs (§5) |
| **Status** | `resolved` for C# runtime resolution |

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
| **Plan** | Done: item grp/name tables use `*_interlude` only (#2043); string/msg/skill/npc tables dropped `*_Classic*` for Interlude C6 authority (#3140, PRs #3150–#3176). See `l2-unity/docs/interlude-ref/dats/classic-runtime-audit-3140.md`. |
| **Guard** | `InterludeItemTablesSelfSufficientEditModeTests` (#2043); per-table `scripts/check_*_c6_parity.py` plus `scripts/check_classic_runtime_tables_3140.py` and `ClassicRuntimeTables3140EditModeTests` (#3140). |
| **Status** | `done` for issue-scope Classic runtime text tables; re-extract on Mac only when extending interlude-ref. |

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

## 10. Terrain assets: `TerrainData/` vs `UnityTerrain/`

| | |
|---|---|
| **What** | Where a tile keeps its `TerrainData` (`<tile>.asset`), its terrain prefab and its per-layer `TerrainLayer` assets |
| **Path A** | `Data/Maps/<tile>/UnityTerrain/<tile>.prefab` + `<tile>.asset` + `<tile>_layer_N_*.asset` |
| **Path B** | `Data/Maps/<tile>/TerrainData/<tile>.asset` + `<tile>_layer_N_*.asset` — the terrain prefab still sat in `UnityTerrain/` |
| **Count** | 670 files moved (38 tiles with a split, `17_24` entirely in `TerrainData/`, `l2_lobby` a duplicate prefab) |
| **Who calls** | `L2InterludeMapPaths.TerrainAssetFolder` (the only resolver), `L2TerrainGeneratorTool.InstantiateTerrain` (writes), `TerrainConverter.ConvertTerrainToMeshForMap` (reads) |
| **Keep** | `UnityTerrain/` — one folder per tile |
| **Plan** | Done: every file moved with its `.meta` (GUIDs preserved) in one commit; `TerrainData/` folders deleted; the old `ResolveTerrainPrefabAssetFolder` fallback deleted. A missing prefab or a `TerrainData` still at size `(0, 0, 0)` now throws naming the tile and the expected path instead of failing later as `has size (0,0,0); SampleHeight would return NaN` |
| **Guard** | `scripts/check-terrain-data-layout.py` (in `ci-client-guards.sh`): a `TerrainData/` folder, a terrain prefab at the tile root, or a terrain asset outside `UnityTerrain/` fails the build |
| **Status** | `done` |

---

## 11. Writers of `Meta/TerrainInfo0.txt` and `Meta/<tile>.t3d`

| | |
|---|---|
| **What** | Which tool owns which part of a tile's terrain metadata. Both files are line-oriented UE2 text: `TerrainInfo0.txt` is read when there is no `.t3d`, the `.t3d` `TerrainInfo0` actor otherwise (`L2T3DInfoParser.LoadMetadata`) |
| **Symptom that started this** | A full Phase A re-import of a healthy tile (`17_21`) rewrote **33 lines**: every `Layers(n)` and `DecoLayers(n)` line plus six `QuadVisibilityBitmap(n)` words. The generator was writing a whole Phase A baseline over files three other tools had since corrected |
| **Root cause** | `prepare_interlude_tile.py` regenerated the *whole* file from the L2TerrainExtractor dump. `Layers`, `DecoLayers` and the hole bitmap were later rebuilt from the #1670 map dump by other tools (#1685/#1686/#1687), so a re-import silently reverted them to the coarser Phase A values |
| **Second root cause** | `L2T3DInfoParser` (`.t3d`, the preferred source) read `Location=` but never set `hasLocation` and never validated it. A `.t3d` without `Location` therefore built the terrain at the Unity origin with no error at all |

Writers, one owner per section:

| Section of the file | Owner | Read by |
|---|---|---|
| `TerrainMap=`, `TerrainScale=`, `Location=`, `DrawScale=` | `tools/interlude/prepare_interlude_tile.py` | both parsers |
| `Layers(n)=` | `tools/interlude-extract/rebuild_terrain_layers.py` | both parsers |
| `DecoLayers(n)=` | `tools/interlude-extract/rebuild_deco_layers.py` | both parsers |
| `QuadVisibilityBitmap(n)=` (2048 words) | `tools/interlude-extract/apply_quad_visibility.py` | both parsers |
| `Meta/watervolumes.json` (separate file) | `tools/interlude-extract/rebuild_water_volumes.py` | `L2InterludeWaterVolumes` |
| `Meta/StaticMeshActorIndividuals.txt` | `tools/interlude/prepare_interlude_tile.py` | `L2TileFaceAudit`, bake tools |

`StaticMeshActorIndividuals.txt` is written as `sorted(set(individuals))` — plain ASCII order, one canonical
form. Two committed tiles (`16_24`, `17_25`) still carry the order the original Unreal dump happened to walk
(uppercase packages first, then lowercase). That is not a second canon to preserve: the file is a set of
individual names, order carries no meaning, and the C# readers (`L2TileFaceAudit`, the bake tools) consume it
as a set. Rebuilding those two files under the writer is a one-off, not a writer change.

| | |
|---|---|
| **Plan** | `prepare_interlude_tile.py` now patches only its five own fields in place (`patch_owned_fields`) and leaves every other line byte-for-byte; it writes nothing at all to `watervolumes.json`. The Phase A `WaterVolumeDump` call was removed from `run_mac_tile_bake.sh` for the same reason — `rebuild_water_volumes.py` is the only producer, and the second coarser dump broke the 17_25 water (#2050). Placement is validated once, in `L2TerrainPlacement.RequireLocation` (`Fineage.Domain`), for both metadata sources |
| **Guard** | `L2TerrainPlacementEditModeTests` — a metadata file without `Location` throws with the tile id and path, and a `Location` off-grid throws; `scripts/check-terrain-data-layout.py` for the folder layout. A zero-diff re-import CI guard is the follow-up below |
| **Status** | `partial` — placement + single-writer split done; the zero-diff `prepare_interlude_tile.py` re-import guard is still to come (needs the `#1670` dump, `.work/tex-export`, `.work/deco-export`, which do not exist on CI) |

---

## 12. Tile heightmap: the `.raw` dump source and the committed `.bmp`

| | |
|---|---|
| **What** | `Textures/<tileTexPkg>/Height.<tile>.bmp` — the 16-bit 256×256 heightmap every terrain read uses. `TerrainInfo0.txt` names it as a UE2 texture ref (`TerrainMap=Texture'T_16_25_Classic.Height.16_25'`), so **the package name is part of the path**: most tiles live in `T_<tile>/`, the shoreline tiles in `T_<tile>_Classic/` |
| **Single path (verified)** | `tools/interlude/prepare_interlude_tile.py` is the only writer: it reads `.work/interlude-extract/<tile>/<tile>_heightmap.raw` and writes the `.bmp`. Readers resolve the same file through `TextureUtils.GetHeightMapPath` → `L2MetaDataUtils.GetFolderAndFileFromInfo`, which takes the package folder from `TerrainMap=` and the file name from the texture name. There is **no second source** and no fallback |
| **Why it looked like a duplicate** | The four shoreline tiles (`16_26`, `17_26`, `18_25`, `18_26`, imported in `#1673` / `e6a4e8f8`) have a committed `.bmp` but their `.work/interlude-extract/<tile>/` folder has only `_metadata.txt` + `staticmeshes.json` — no `_heightmap.raw`. A re-import therefore stops with "missing `<tile>_heightmap.raw`". The `.bmp` is the real heightmap, but it is a **hand-carried artifact**: the derive-from-raw step cannot be replayed |
| **Consequence** | `prepare_interlude_tile.py` must not run on these four tiles until the raw is re-extracted. The `.bmp` is load-bearing, not derived, so it is committed and must not be deleted or regenerated from anything else. Everything else on these tiles (bake, mesh rebuild) reads the `.bmp` directly and is unaffected |
| **Plan** | Re-extract `_heightmap.raw` for the four tiles from the original client (the same L2TerrainExtractor step the other 40 tiles went through, `#1673` follow-up) so the `.bmp` becomes derived again. Tracked as its own task, deliberately not part of the terrain-grid PR |
| **Guard** | `scripts/check-terrain-data-layout.py` covers the folder layout; the zero-diff re-import guard above will also cover this, because it fails loudly instead of guessing a heightmap |

---

## 13. Terrain sheet mesh saving: one writer, no optimize, no delete

| | |
|---|---|
| **What** | `Maps/<tile>/<tile>_Mesh.asset` and `Safenet_Mesh.asset` for every tile, plus `Maps/l2_lobby/l2_lobby_Mesh.asset` — 84 sheets in total |
| **Symptom that started this** | A rebake left `<tile>_Mesh.asset` with **65,321 vertices instead of 65,536**, and one rebake of `16_24` left the mesh **deleted and not re-created**. Both are silent: the first breaks the "one heightmap pixel = one vertex" law, the second drops every prefab/scene reference |
| **Root cause (vertices)** | `mesh.Optimize()` / `MeshUtility.Optimize` weld and reorder vertices and drop the ones only referenced by quads hidden in `QuadVisibilityBitmap`. A full 256x256 sheet therefore came out short, and vertex order no longer matched heightmap pixel order, which also breaks seam matching between neighbours |
| **Root cause (GUID)** | The save path deleted the asset and created it again (`DeleteAsset` + `CreateAsset`). A re-created asset gets a **new `.meta` and a new GUID**, so prefabs and scenes that referenced the mesh silently lose it |
| **Plan** | `MeshSaverEditor.SaveTerrainSheetMesh(path)` is the single writer for a sheet, and it never optimizes: the vertex buffer is complete by definition. An existing asset is overwritten in place with `EditorUtility.CopySerialized`, so the `.meta` and GUID survive. A failed save throws with the path instead of deleting, so the old asset is still there. Hole quads stay in the index buffer only, which the grid already emits |
| **Guard** | `scripts/check-terrain-mesh-grid.py` (all 84 sheets, exact index format by vertex count) and `L2TerrainMeshGridEditModeTests`. GUID preservation is checked by `git status` on `*.asset.meta` after a rebake: no modified `.meta` means no new GUID |
| **Domain reload** | A batch run over many tiles stops mid-list: the editor begins a script recompile during the run and the remaining tiles are dropped. Baking one tile per Unity process avoids it. This is a workaround, not a fix; the recompile trigger is still unidentified |

---

## 14. Meta placement dump: `Meta/<tile>.t3d` vs `Meta/StaticMeshActor.json`

| | |
|---|---|
| **What** | Which file says where a tile's static mesh actors are |
| **Path A** | `Meta/<tile>.t3d` — the full level dump the shared bake parses (`L2T3DInfoParser`, brushes, the `TerrainInfo` actor) |
| **Path B** | `Meta/StaticMeshActor.json` — the Phase A sidecar (`16_24`, `16_25`, `17_25`): tile-relative positions, no `DrawScale3D`, `yaw/pitch/roll` in degrees |
| **Who called which** | `L2JSONStaticMeshActorImporter` / `L2MapStaticMeshBuilder` and `staticmesh_sway_actors.py` read the JSON; `L2InterludeTileBakePipeline`, `L2TileFaceAudit`, `L2InterludeMaterialBinder` and `build_render_parity.py` read the t3d. The sway index, `world-export-report` and the Unity bake could therefore describe three different levels of one tile |
| **Symptom that started this** | `17_25`: 984 JSON rows against 981 t3d actors. The JSON also carried the 3 editor-deleted actors (`bDeleteMe`) the t3d correctly dropped, plus 2 actors whose meshes are not in that map (`Statues_S.statue_MagicGirl_A`, `Giran_Village_S.Giran_Platform01`) and one actor renumbered (`495` written as `551`); both files were missing the four live `SI_CH_ALL` torch actors |
| **Keep** | The `.t3d`, only. `L2MetaDumpResolver` (C#, `Fineage.Domain`) and `scripts/lib/meta_dump_resolver.py` answer "which dump does this tile carry" for every consumer; no other code builds a path to a tile dump. The sidecars are deleted from all tiles |
| **Repair** | `tools/interlude-extract/reconcile_sma_actors.py` owns the t3d actor set against the official `*.unr.json.gz` dump (missing-from-t3d / foreign / deleted-in-dump / renamed, with `--write`); it reported `17_25` clean after the four inserts, two drops and one rename |
| **Guard** | `scripts/check-meta-dump-resolver-usage.py` (in `ci-client-guards.sh`): a committed sidecar, a hand-built `Meta/<tile>.t3d` path outside the resolvers, or an ad-hoc `Begin Actor Class=StaticMeshActor` parser fails. `scripts/staticmesh_sway_actors.py` also fails when an actor references a mesh with no bake-table row instead of logging and exiting 0. A tile that still carries a sidecar makes the resolver throw with the tile, both paths and the actor diff (`L2MetaDumpResolverTests` / `test_meta_dump_resolver.py` pin it) |
| **Status** | `resolved` — one dump per tile; `world-export-report`, the sway TSV and the render-parity tables regenerated from it |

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
| **Status** | `done` for users (hero + remote). NPC/monster `SettleFeet` removed: they stand with the root on the walk mesh found by the shared probe, like users. Open: `GravityNpc` for two NPCs; movement/stop snaps (`GroundSnapHelper.SnapToGroundOrKeep`) still keep the height silently on a miss |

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
| **Status** | `#2067` merged. Deleted in the follow-up: `RotateData`, `AddRotate` / `CancelRotate` (interface + impl), `_rotateDict` / `_removeListRotate` / `RemoveFinishKeyRotate`, `StepRotatesBurst` with its burst buffers, `PawnRotateStepBurstJob` / `PawnRotateStepResult`, the `Fineage.Move.BurstRotate` profiler marker and the burst test; nothing ever called `AddRotate`, so the dict was always empty. The guard bans these names. Dialog (#2109): the server owns the talk turn. Zone `FaceTalkersToEachOther` -> `ApplyHeadingTurn` sets player and NPC heading toward each other and broadcasts StopRotation (PositionCorrection with heading); the client applies it in `EntityWorldApply.SnapTransform`. Removed the two client-only dialog turns: `NetSession.FaceNpcToTalker` (BeginFollow of the NPC on NpcHtml; it never turned the player, and being a follow it kept the NPC glued to the player) and the `NpcWorldApply.OnNpcHtml` `LookRotation` snap (legacy path, no caller). `EndFollow` on `NetNpcWindows.Close` is now a no-op for dialogs. Remaining: server-heading turns snap in one frame, while tracker turns rotate at RotationRate.Yaw; routing SnapTransform heading through the yaw drive would make both smooth |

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

---

## Lobby xdat buttons (two faces per button)

| | |
|---|---|
| **What** | Face texture of NCLobbyStartWnd.btnStart and NCLobbyFunctionWnd.btnCreate/btnDelete/btnReLogin |
| **Was** | `InterludeWindowLayout` stamped BigButton/BigButton2 (+ `_down`) on the Button at its CharacterSelect.json rect, and CharSelectWindow.uxml also had a `ButtonBg` child painted by L2StyleSheet.uss (`.l2-button-bg`: min-height 32, 9-slice 15, bigbutton2 128x32 stretched into 116x31, invented `bigbutton_over` hover). The `.l2-button` 9-slice 15 also cut the stamped 23 px face |
| **Keep** | Only the xdat path: `InterludeWindowLayout` rect + stamp + pushed swap; `Stamp` clears stylesheet 9-slice (an xdat texture is one quad) |
| **Guard** | `LobbyButtonsXdatOnlyEditModeTests` (no ButtonBg / UXML margin on these buttons, no USS face rule) |
| **Status** | `resolved` (agent 1); visual check pending, no original-vs-Fineage screenshot rendered from the box |

---

## Lobby / login scene (found while fixing the teal band, agent 1, 2026-12-09)

| | |
|---|---|
| **What** | Second, hand-made paths for Lobby.unr content next to the baked tile |
| **Resolved** | Hand-placed harbor `Water` / `Water (1)` planes in `Scenes/l2_lobby.unity` (`lobby_ocean.mat` + `L2LobbyHarborWater.shader`, PR #519) — not a Lobby.unr actor; removed. The original water is BSP `Brush14` (`FX_E_T.WaterSurfaceShaderSet.WaterShader01`) and goes through the brush builder. Dead `LoginJungleFillPass` + `Hidden/L2/LoginJungleFill` (second draw of Jungle03 next to `lobby_back`) removed |
| **Guard** | `LobbySceneBakedOnlyEditModeTests`: no enabled renderer authored directly in `l2_lobby.unity` |
| **Open: Jungle03 material twice** | `Data/StaticMeshes/L2_Lobby/Materials/Jungle03.mat` and `Data/Textures/L2_Lobby_T/Materials/Jungle03.mat` — one texture, two materials |
| **Open: two terrains** | `Maps/l2_lobby/l2_lobby.prefab` (mesh + `L2TerrainSplatModulate2X`) and `Maps/l2_lobby/UnityTerrain/l2_lobby.prefab` (Unity Terrain, `m_MaterialTemplate` guid `594ea882…` resolves to nothing). Both are in the scene; each layer index also exists twice (`l2_lobby_layer_N_.asset` with no diffuse, `l2_lobby_layer_N_<TEX>.asset` with it) |
| **Open: L2LobbySkyCard** | `Shaders/Lobby/L2LobbySkyCard.shader` + `Effects/l2_lobby_sky/*.mat` from #519 next to the baked SkyZone shell (`SkyBackdrop.prefab`) |
| **Open: Temp login overrides** | `L2LoginVista`: fog forced off, sky shell renderers hidden, HeightFog/HazeRing off, black clear — all added while chasing the teal band; revert to the Lobby.unr ZoneInfo0/SkyZoneInfo0 values after a visual check |
| **Status** | `in flight` |
