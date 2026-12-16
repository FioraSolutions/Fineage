# Fineage

Unity client for **Fineage**, an open-source reimplementation of a Lineage 2 **Interlude**-era client. The target content and behaviour reference is L2J **Mobius CT 0 Interlude**. The matching game server (C# / .NET Login + Zone) lives in a separate repository: [FioraSolutions/Fineage-Backend](https://github.com/FioraSolutions/Fineage-Backend).

The client started from the earlier Unity L2 line by [shnok](https://gitlab.com/shnok) (L2-Unity; last sync with that source was 25 September 2024). Since then Fineage reworked networking, rendering, animation, UI and the asset pipeline.

The only live client transport is **Fineage Net** (`PacketEnvelope` / `NetOpcode`, protocol 1.0). The older MessagePack Zone V2 transport is retired. The presentation layer is still Interlude-shaped (DTOs / DAT); the Net layer maps into that apply path.

`tools/login-stub` and `tools/zone-server` are historical / diagnostic helpers, **not** the play path. The product Login and Zone servers are Fineage-Backend.

Pull requests target the `dev` branch. Branch and worktree rules are in [AGENTS.md](AGENTS.md).

## Technologies

| Area | Technology |
| --- | --- |
| Engine | Unity **6000.3.27f1** (`l2-unity/ProjectSettings/ProjectVersion.txt`) |
| Rendering | Universal Render Pipeline **17.3.0**, Shader Graph 17.3.0, Visual Effect Graph 17.3.0, custom HLSL shaders ported from UE2 material chains |
| Input | Input System **1.20.1** |
| UI | UI Toolkit (`com.unity.ugui` 2.0.0 package line), window layouts from original Interlude window data |
| Dependency injection | VContainer **1.19.0** |
| Audio | FMOD (Unity integration in `l2-unity/Assets/Plugins/FMOD`, FMOD Studio project in `l2-unity-fmod/`) |
| Other Unity packages | ProBuilder 6.1.3, Timeline 1.8.10, UnityMeshSimplifier (pinned commit) |
| Tools and tests outside Unity | .NET **10** (`tools/Fineage.Tools.sln`), xUnit |
| Asset extraction / bake | Python and Java tooling under `tools/interlude`, `tools/interlude-extract`, `tools/interlude-dat`, `tools/ui-extract` |
| CI | GitHub Actions |

## Repository layout

| Path | Contents |
| --- | --- |
| `l2-unity/` | The Unity project (open this folder in Unity Hub) |
| `l2-unity/Assets/Scripts/` | Client code: `Fineage.Networking` (Fineage Net), `Fineage.Game`, `Fineage.UI`, `Animation`, `Combat`, `Audio`, `Terrain`, `Fineage.TerrainBsp`, `Di` (VContainer) |
| `l2-unity/Assets/Editor/` | Editor tools, tile bake menus, EditMode tests |
| `l2-unity/Assets/Tests/` | EditMode and PlayMode test assemblies |
| `l2-unity/docs/` | Client docs, including `interlude-ref/` (lossless reference dumps and derived tables) and `ui-original/` (original window layouts) |
| `l2-unity-fmod/` | FMOD Studio project |
| `tools/` | .NET tools and tests (`Fineage.Tools.sln`), extraction and conversion tools, legacy diag servers |
| `scripts/` | CI guards, Net contract sync, client packaging |
| `Docs/`, `docs/` | Project documentation |
| `.github/workflows/` | CI and client build workflows |

## What is done

Grouped summary of the current `dev` state. Details and sources are in the linked docs.

**Login and lobby**
- Login screen, character selection and character creation for the Interlude races, talking to Fineage-Backend over Fineage Net.
- The lobby (`l2_lobby` scene) is built as a normal Interlude world through the shared tile pipeline, with the original window layouts for the login/lobby windows.
- Remember-me is stored in PlayerPrefs; the OS credential vault is not used.

**World and tiles**
- Interlude map tiles are imported and baked by one shared tile pipeline (`L2InterludeTileBakePipeline`); 41 of the 153 original map squares are in the repo (`l2-unity/Assets/Resources/Data/Maps`, [Docs/INTERLUDE_TILE_MANIFEST.json](Docs/INTERLUDE_TILE_MANIFEST.json)).
- Terrain meshes with official layers, per-tile sun grids, original animated water, static mesh placement from one `.t3d` dump per tile, per-mesh static mesh sway and tree-crown wind.
- UE2 material properties (blend, alpha test, ZWrite, two-sided, cull) are applied through one material path, with CI guards against duplicate paths ([Docs/architecture/duplicate-paths.md](Docs/architecture/duplicate-paths.md)).
- BSP brush / CSG handling for tiles (`Fineage.TerrainBsp`).
- One definition of the Unreal-unit to Unity scale (`L2WorldUnits`) with a CI guard.

**Movement, combat and animation**
- Character, monster and NPC movement with server sync; one grounding path for the hero and remote pawns; unified sit/stand posture and social actions.
- One combat event pipeline for melee and bow (attack, die, revive to animation and sound cues), physical skills on the AnimNotify hit pipeline, magic skills presented as spells.
- Skill flow refactor: one `SkillExecutionPlan` per cast, one resolver for skill phase names, cast phase speeds derived from the server cast time, one animation track lease per run.
- Animation import through one shared rig-contract step; animation notifies drive step, attack and idle sounds.

**Skills and effects**
- Skill visual resolution through `SkillVisualCatalog`, including a per-skill visual table.
- As of 2026-12-16 the skill visual catalog partitions into 1032 skills with a visual, 1208 with no unique effect, and 390 explicitly `Unresolved` (asserted by `Catalog_partitions_1032_with_assets_1208_none_and_390_unresolved` in `l2-unity/Assets/Tests/EditMode/SkillVisualCatalogEditModeTests.cs`, #2305).
- A per-skill matrix of motion / VFX / sound for 622 skills ([l2-unity/docs/interlude-ref/skill-matrix.tsv](l2-unity/docs/interlude-ref/skill-matrix.tsv), added in #2143): 514 have motion, 331 have a retail effect source, 512 have sound.
- Effect emitters are driven by UE2 emitter data; missing data fails with the id and path instead of silently continuing.

**NPCs and quests**
- NPC and monster models resolved through the original npcgrp package layout; NPC and armor material coverage with CI guards.
- Quest journal as the original `QuestTreeWnd`, quest marks over NPCs, the overhead quest arrow, tutorial buttons, and server-driven newbie tutorial dialogs.

**UI**
- HUD windows built from original Interlude window layouts (`WindowLayouts.json`, 25 windows) and original textures: status, target, buff/abnormal trays, chat, party, trade, minimap, radar, pet and summon plates.
- Original cursors for targeting, ground, loot and UI.

**Audio**
- FMOD banks for music, ambient, monster, skill, item and step sounds; one world-sound policy (UE2 audibility, priority channels, ambient scale).

**Networking**
- Fineage Net client with a copy of the backend `Fineage.Net.Contract`, kept in sync by `scripts/sync-net-contract.py` and checked in CI.
- Two environments behind one switch: local backend on `127.0.0.1` or the shared remote server (`FineageBackendSelector`, Editor menus **Fineage → Play Local** / **Fineage → Play Remote**).

**Infrastructure and CI**
- `pr-sanity` (required check on `dev`), `build-and-test` (.NET tools), `unity-compile` (Unity batchmode compile, EditMode and PlayMode suites, scoped test selection on PRs).
- Many CI guards: `.meta` integrity, asset import policy, single shader/material/importer paths, frozen packet actions, Net contract sync.
- Automated client builds for Windows and macOS (`.github/workflows/release-clients.yml`).

## In progress / not done yet

Based on open issues (without listing every card):
- Skill animation coverage: the matrix over all 14 player bodies and their class skills still has unresolved SpAtk phases for some race / weapon combinations (#2289 and its follow-ups).
- Skill visuals: 390 skills are explicitly `Unresolved` as of 2026-12-16 (e.g. Triple Slash, Power Strike, skills bound through the H5 effect data), and some learnable skills still use placeholder effects.
- World rendering tails: terrain and foliage artifacts on some tiles, the Dark Elf start tile 20_18, sway coverage outside the starter zones, missing world-emitter prefabs, a few NPC meshes.
- Targeting and input: small pick boxes on some mobs, clicks hitting tree crowns.
- UI parity: radar/compass, Options Video/Audio tabs, status window text colour, chat chrome and scrollbar, panel borders, System Menu, minimap.
- Audio: full original music and zone mapping, remaining sound holes.
- Animation feel: idle jitter, return to idle after skills.

## Open and run the client

1. Install Unity **6000.3.27f1**.
2. In Unity Hub add the `l2-unity/` folder as the project. The first import resolves packages and can take a long time.
3. Open `Assets/Resources/Scenes/Menu.unity` and press Play to reach the login screen. The walkthrough is in [RUN.md](RUN.md).
4. Start a local Fineage-Backend first if you want to play locally (see the backend README). In the Editor, **Fineage → Play Local (127.0.0.1:9106)** points Play at a local backend (`127.0.0.1`, Login `9106`, Zone `9777`); **Fineage → Play Remote (playtest)** switches to the shared remote server. See [Docs/NET_PROTOCOL.md](Docs/NET_PROTOCOL.md).
5. Standalone players: **File → Build Settings** (Windows, macOS or Linux).

## Tests

.NET tools and tests:

```bash
dotnet test tools/Fineage.Tools.sln
```

Unity EditMode and PlayMode tests run from the Unity Test Runner (Window → General → Test Runner) or in CI (`.github/workflows/unity-compile.yml`).

Client guards (the same set CI runs):

```bash
scripts/ci-client-guards.sh
```

CI is described in [Docs/CI_AND_TESTING.md](Docs/CI_AND_TESTING.md).

## Documentation

| Path | Contents |
| --- | --- |
| [Docs/DOC_CANON.md](Docs/DOC_CANON.md) | What to trust vs historical docs |
| [Docs/NET_PROTOCOL.md](Docs/NET_PROTOCOL.md) | Client Fineage Net flow and environment switch |
| [Docs/ARCHITECTURE_NET.md](Docs/ARCHITECTURE_NET.md) | Target login, gateway and zone scale (design) |
| [Docs/CI_AND_TESTING.md](Docs/CI_AND_TESTING.md) | GitHub Actions and `dotnet test` |
| [Docs/INTERLUDE_TILE_BAKE.md](Docs/INTERLUDE_TILE_BAKE.md) | Tile import and bake pipeline |
| [Docs/architecture/duplicate-paths.md](Docs/architecture/duplicate-paths.md) | Duplicate-path audit |
| [Docs/SKILL_PHASE_NAME_MATRIX.md](Docs/SKILL_PHASE_NAME_MATRIX.md) | Skill phase name resolution |
| [RUN.md](RUN.md) | Local path from the editor to the login screen |
| [ROADMAP.md](ROADMAP.md) | Protocol and content phases |
| [AGENTS.md](AGENTS.md) | Contributor and agent branch rules |
| [Docs/Ui.md](Docs/Ui.md), [Docs/Ui_Interface.md](Docs/Ui_Interface.md) | Inventory and interface captures |
| [l2-unity/docs/CLIENT_ARCHITECTURE_REVIEW.md](l2-unity/docs/CLIENT_ARCHITECTURE_REVIEW.md) | Client architecture review |
| [l2-unity/docs/LOGGING.md](l2-unity/docs/LOGGING.md) | Client and helper logs |
| [l2-unity/docs/CONTENT_PREVIEW.md](l2-unity/docs/CONTENT_PREVIEW.md) | Offline character and NPC preview |

Backend wire source of truth: [Fineage-Backend `docs/net-protocol.md`](https://github.com/FioraSolutions/Fineage-Backend/blob/dev/docs/net-protocol.md).

## Focus (near term)

Finish and stabilize Interlude (Mobius CT0 parity, Net smoke, client architecture epic [#131](https://github.com/FioraSolutions/Fineage/issues/131)). Other chronicles are out of scope until Interlude is solid.

## License

Fineage is open source under the [Apache License 2.0](LICENSE).
