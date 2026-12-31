# Quests: what the original has, what Fineage has, what is missing (epic #2069)

Reference pack for the quest system (journal tab, overhead arrow, NPC marks, compass/radar, quest items window, sounds).
Everything below is text only. No `.uc`, no decrypted `.dat`, no `.utx`/`.ukx` or raw dumps are committed by this document;
the sources are named so they can be re-read from the retail client.

How it was gathered (2026-12-08): UnrealScript of `Interface.u`/`nwindow.u`/`lineageeffect.u` (private pack on the box and the
already committed `docs/interlude-ref/scripts`), `interface.xdat` re-extracted with `tools/ui-extract/extract_interface_xdat.py`
(new layouts `QuestTreeWnd/QuestListWnd/QuestBtnWnd/InventoryWnd` are extracted by `tools/ui-extract` into the private pack `interlude-ref-private/quests-2069/ui-original-json`; they join this folder in #2076 together with their textures, because the `textures-map.json` guard requires every texture to be imported),
`L2UI_CH3.utx` textures exported with `tools/interlude/ExportNamedTextures.java`, the committed lossless package dumps in
`docs/interlude-ref/{packages,world/anims}`, the L2J Mobius packets, and the Fineage-Backend quest code.

Original screenshots of the journal tab, the quest arrow and the compass exist only in Nikita's chat (issue #2069 comment). They
are not in the repo, so every "looks like" statement here is from the data, not from a screenshot.

## 1. Journal tab (Quest window)

**Original source.** Interlude has no separate "journal tab" class: it is the **5th tab of MainWnd** and its body is
`QuestTreeWnd` (`Interface.u/QuestTreeWnd.uc`, layout `QuestTreeWnd.json` (private pack, see top)):

- Window 256x335 at (0,65), back texture `L2UI_CH3.QUESTWND.QuestWndBack` (256x512 source, draws the top-left 256x335).
- `MainTree` TreeCtrl at (7,27) 242x274; `txt324` title at (11,12) = sysstring 324 "Accepted Quest"; `txtQuestNum` at (190,12)
  shows `(n/25)` (const `QUESTTREEWND_MAX_COUNT = 25`); `QuestToolTip` texture 15x15 at (232,10) = `QuestWndToolTipBtn`;
  `chkNpcPosBox` CheckBox at (10,310) 80x12 (the Location / "show on radar" box); `btnClose` at (91,306) 77x23, label sysstring 385 "Abort",
  textures `Btn1_normal` / `Btn1_normalOn` (its handler is `HandleQuestCancel`, so it is abort, not close).
- Events: 700 QuestListStart, 710 QuestList (one per row), 720 QuestListEnd, 730 SetCurrentID, 1710, 2600, 2610 (item count updates).
- Tree layout built in `AddQuestInfo(parent, questId, level, completed)`:
  - Level node: quest title (`UIDATA_QUEST.GetQuestName`), plus/minus buttons `QuestWndPlusBtn/MinusBtn` (+ `_over`), two 11x11 icons
    (`QuestWndInfoIcon_4|3` = party|solo, then `_1|2` = repeatable|one time, from quest_type 0..3), `(Level: min~max)` in
    colour (176,155,121) using sysstring 922 "Level", 859 "+", 866 "None".
  - Step node: journal text (`GetQuestJournalName`), up/down buttons `QuestWndUpBtn/DownBtn` (+ `_over`), `QuestWndInfoIcon_5` when the step has a
    target NPC, sysstring 898 "Complete" in (176,155,121) when `Completed != 0` and the step is showable as completion.
  - `desc` child: description text colour (140,140,140), 211 px wide back; then one block per quest item: `L2UI_CH3.Etc.menu_outline` 34x34
    frame + 32x32 item icon + item name + `(count/need)`; `need == 0` prints sysstring 858 "Unlimited"; counts are refreshed from the inventory
    (`UpdateItemCount`, event 1710).
  - Selected row uses `L2UI_CH3.ListCtrl.TextSelect` / `TextSelect2`.
  - Tooltip (`InitQuestTooltip`): icons 1..5 with sysstrings 861 Repeatable, 862 One Time, 863 Solo, 864 Party, 865 Location Indicator Available.
  - `UpdateTargetInfo`: if `chkNpcPosBox` is checked and a step node is expanded, `QuestAPI.SetQuestTargetInfo(on, showInRadar, showArrow, targetName, targetPos, questId)`;
    `IsMinimapOnly` steps show the radar target but no arrow; otherwise it sends "off".
- Abort: `DialogShow(4, SystemMessage 182 "Do you want to quit the current quest?")`; with nothing selected `SystemMessage 1201 "Please select the quest you wish to abort."`.
  Confirm calls `QuestAPI.RequestDestroyQuest(questId)`.
- Alt list window (`QuestListWnd`, 600x326, `lstQuest` ListCtrl, `btnLoc`): events 2840 / 2850; per quest: name, requirement, level, type icon, start NPC, description. Not part of the 5th tab.
- `QuestBtnWnd` (32x32 at (42,-5)): flashing quest button, event 1520 (`QuestBtn`, `QuestBtn_down`, `QuestBtn_light`, `glowbtn1|2` effects).

**Status (#2076).** Done: the 5th tab body is `QuestTreeView` (QuestTreeWnd layout + `AddQuestInfo`/`UpdateTargetInfo`/`HandleQuestCancel` port,
rules in `Fineage.Domain/Model/QuestTreeJournal.cs`), Alt+U opens MainWnd on that tab. The non-original `QuestWindow` (tabs, DetailedInfo, reward table),
`QuestJournalTabModel`, `QuestWndTabFilter`, `QuestJournalRewardCatalog` and the Tracking-box target writer are deleted. `IsMinimapOnly` = questname
`get_item_in_quest` (nwindow.dll `execIsMinimapOnly` reads FL2QuestData+0x74, right after `entity_name`). Still unmapped: `IsShowableJournalQuest`
(FL2QuestData+0x24) and `IsShowableItemNumQuest` (+0x4c), so the sys898 "Complete" labels are not drawn yet.

**Packets (Mobius `QuestList`, opcode 0x80).** `short count`, then per active quest `int questId`, `int` (cond, or `__compltdStateFlags` when non-zero).
The client builds every row from its own `questname-e.dat` (title, step text, description, target name/location, level range, quest_type, items,
`get_item_in_quest`, `quest_x/y/z`, contact NPC). `RequestQuestList` = opcode 0x63, `RequestQuestAbort` = 0x64.
The Interlude client calls `QuestAPI.RequestQuestList()` on `OnShow`.

**What Fineage has.**
- Wire (our own Net contract, not the L2 wire): `QuestList` (0x0332) carries `Active[] {QuestId, Name, State, Cond, ProgressFlags, JournalWord, Repeatable}`,
  `CompletedMask`, `CompletedQuestIds`, `MaxActive`, `RewardSets`. Client and server codecs are identical (checked `NetCodec.Quest.cs`, `NetCodec.QuestFx.cs`).
  The server (`QuestMachine.List`, `ZoneWorldQuests.QueueList`) sends it on enter-world, on every quest change and on `RequestQuestList`.
- Client state: `QuestJournalState` (static mirror of the list, `Active`, `Completed`, tracked quest, direction, NPC marks), `QuestInstance`,
  `QuestJournalResolver` (maps a row onto `QuestNameTable`), `QuestWindow` (separate window with Single/Repeat/Epic/Transfer/Special/Completed tabs, not an original window),
  `CharacterInfoWindow` 5th main tab "Quest" (`QuestHost` / `QuestList` ScrollView of plain Labels, not a tree).
- Data: `QuestNameTable` (Interlude `questname-e`), `QuestWndTabFilter`, `QuestJournalRewardCatalog`.

**Gaps (journal).**
1. The 5th tab is filled only through `QuestWindow.AddData` -> `HudCorePacketServices.CharacterInfo.FillQuestPanel(quest.Journal())` and `OpenQuestTab` -> `quest.Journal()`.
   `QuestWindow.Journal()` is a second copy of `QuestJournalState.Active`, rebuilt only when `NetNpcWindows.ShowQuests` finds a bound `QuestWindow`; with no bound/built QuestWindow
   (or when `AddData` throws before the tab lists are filled) the tab stays empty and the only trace is a `LogWarning`. See issue "quest tab empty".
2. The tab is a flat Label list: no tree, no plus/minus, no type icons, no level range, no `(n/25)`, no item blocks, no Location check box, no Abort button, no tooltip.
3. Textures missing from the repo: `QuestWndBack`, `QuestWnd{Plus,Minus,Up,Down}Btn` (+ `_over`), `QuestWndInfoIcon_1..5`, `QuestWndToolTipBtn`, `questinfo_back`, `ListCtrl.TextSelect/TextSelect2`,
   `Etc.menu_outline`, `QuestBtn*`, `glowbtn1|2` (only `Data/UI/Assets/Quest/CheckBox*.png` exist).
4. Server `Name` is sent on the wire while the original takes titles/steps only from `questname-e`; both are used today (`QuestInstance.QuestName()` prefers the wire name).

## 2. Overhead quest arrow

**Original source.** Native engine feature (no `.uc`): triggered by `QuestAPI.SetQuestTargetInfo(..., ShowArrow, ...)` and by `RadarControl`.
From packages: `LineageDecos.ukx` contains `SkeletalMesh float_m00` (+ `MeshAnimation float_anim`, 2 bones, 8 sequences: `battle`, `battlewait01..06`, `Wait`, 30 fps) and
`LineageDecosTex.utx` has `float_t00` (128x256; it is a UV island sheet, not an arrow picture: the golden "conch"/ring body, the bright caps, the red/green stripes).
Nikita's description (#2069): a metal ring with spikes around the chest, a blue glowing arrow runs round the ring towards the target, target name above; appear and disappear animations when the
target is reached. The blue arrow is not in `LineageDecos`; the likely source is a `lineageeffect.u` emitter (not identified yet).

**Packets.** Mobius `RadarControl(showRadar, type, x, y, z)` (0 = show, 1 = delete; client-side arrow is also fed by `SetQuestTargetInfo` from the tree). Our wire: `QuestDirection {QuestId, Show, X, Y, Z}` (0x0344, `QuestDirectionNetMsg`); `QuestNpcMarks` is 0x0345, `PlaySound` 0x03AE.

**What Fineage has.** `QuestOverheadDirectionArrow` draws a single world-space quad with `float_t00`, flipping between the top and bottom half of the texture every 0.35 s, yaw-locked to the target;
`QuestDirectionSight` hides it inside 200 UU. The server pushes `QuestDirection` (`FanoutQuestClientFx`).

**Gaps.**
- Wrong content: `float_t00` is the texture of the 3D `float_m00` mesh, drawn here as a flat quad cut in two halves; that is the "strange texture that flips".
- No ring mesh, no moving blue arrow, no appear/disappear animation, no target name label.
- Extracted data needed: `float_m00` mesh + `float_anim` sequences (not in the repo), identification of the blue arrow effect.

### Extraction result (2026-12-09, private pack `/workspace/interlude-ref-private/quests-2069/lineagedecos-export/`, not in git)

- `LineageDecos.ukx` exported with `/workspace/umodel` **`-game=l2`** (without it umodel picks game 200000 and fails on L2 FlexTracks/LOD).
  All SkeletalMesh -> `.psk`, all MeshAnimation -> `.psa`. Quest-related: `Q_mark_m00`, `e_mark_m00`, `float_m00`, `radar_back`, `radar_arrow`, `radar_center`,
  `radar_n`, `radar_time`, `radar_dot_{enemy,party,target,tutorial1,tutorial2}`; `MeshAnimation/float_anim.psa` (2 bones, 8 sequences).
- Previews (mesh + its texture, software raster): `psk-preview/q_e_float_front_side.png`, `psk-preview/radar_back_arrow_top.png`.
- **`float_m00` is the fishing float (поплавок), not a quest ring.** Front/side preview: a golden spindle bobber with red/green stripes and a white tip.
  `float_anim` sequences are exactly the defaults of the Engine.u class `L2Float` (fishing float actor: `WaitAnimName="Wait"`, `BattleAnimName="battle"`, `BattleWaitAnimName[0..5]="battlewait01..06"`).
  So the earlier assumption "overhead arrow = float_m00 + float_t00" is **wrong**; `QuestOverheadDirectionArrow` uses a fishing-bobber texture, which explains the wrong picture.
- **Correction (2026-12-09):** the ring with the blue arrow is **not** `radar_back` + `radar_arrow`. The engine draws the emitter `LineageEffect.e_u088_a` (questguide meshes) and `e_u088_b` on switch-off; see `docs/interlude-ref/binaries/quest-marks-engine.md` §3. `radar_back`/`radar_arrow` are the compass parts only (#2080).

### How the blue arrow is rendered (native, no `.uc`)

- UI script side: `QuestTreeWnd.uc` / `QuestListWnd.uc` call native `class'NWindow.QuestAPI'.static.SetQuestTargetInfo(QuestOn, ShowTargetInRadar, ShowArrow, TargetName, TargetPos, QuestID)`
  (`nwindow.u`; `ShowArrow` is the switch for the overhead arrow, `ShowTargetInRadar` for the radar blip; `IsMinimapOnly` steps pass `ShowArrow=false`).
- Native side (strings in the retail `nwindow.dll` / `engine.dll` on the Mac, `~/Downloads/L2_Interlude_Client/Lineage II/system/`):
  `UQuestAPI::execSetQuestTargetInfo`; `NConsoleWnd::{SetShowArrow, IsShowArrow, Set3DArrowTargetPos, Get3DArrowTargetPos, ShowQuestMark}`;
  `UCanvas::DrawQuestArrow()` next to `UCanvas::{DrawRadarBack, DrawRadarTarget, DrawRadarEtc}`; `APawn::{IsShowQuestMark, RefreshQuestMark}`; `UGameEngine::OnShowQuestMark`.
- Conclusion: the arrow is a **native canvas/HUD draw** (`UCanvas::DrawQuestArrow`, with a 3D target position kept by `NConsoleWnd::Set3DArrowTargetPos`), not an UnrealScript emitter
  and not `float_m00`. Which mesh/texture `DrawQuestArrow` binds is inside native code and was not disassembled; the only ring+blue-arrow asset in the packages is `radar_arrow`/`radar_back`.
  `lineageeffect.u/Quest_NPC_001` (4 sprite emitters Flame/Core/Char/Blue, `bRotEmitter`) is an NPC glow, not the hero arrow.
- Open: exact placement (above head vs. on the ground around the hero), scale, rotation rule and the appear/disappear animation. Needs either a disassembly of `DrawQuestArrow`
  or frame-by-frame original screenshots/video from Nikita. **No visual PR until then.**

## 3. NPC quest marks

**Original source.** Also meshes, not sprites: `LineageDecos.ukx` has `SkeletalMesh Q_mark_m00` ("?") and `SkeletalMesh e_mark_m00` ("!"), textures `Q_t00` (yellow), `e_t00` (blue), `e_t01` (orange) in `LineageDecosTex.utx`.
The 128x256 textures are UV sheets (the "?" curve + dot + bars, the "!" body + dot + bars), so the glyph is a small 3D model. (Earlier note said it uses the shared `float_anim` rig: wrong, `float_anim` is the fishing float animation, see section 2.)
How the retail client decides which NPC gets a mark is native (not in `.uc`); not reverse-engineered here. Related effect class: `lineageeffect.u/Quest_NPC_001` (Emitter with `bRotEmitter`, `RotPerSecond Yaw=100000`, `DrawScale 0.001`, four SpriteEmitters Flame/Core/Char/Blue) is an older quest NPC glow, kept in the dump for reference.

**Packets.** Our wire: `QuestNpcMarks {Marks[] {NpcId, Mark}}` (Available / InProgress / Return, from `QuestMachine.CollectNpcMarks`). Mobius has no dedicated mark packet.

**What Fineage has.** `NameplateQuestMarkDrawer` draws the mark as a 18 px screen-space `GUI.DrawTextureWithTexCoords` over the nameplate, alternating top and bottom half of the sheet every 0.35 s, tinted blue/yellow;
`QuestNpcMarkTextureCatalog` maps Available and Return to the same `Q_t00`.

**Gaps.** Not a world object: no sink/rise, spin, depth or occlusion; the two "frames" are different UV islands, not an animation; `e_t01` (orange) is imported but unused; mesh `Q_mark_m00` / `e_mark_m00` and `float_anim` timing are not extracted.

**Extraction result (2026-12-09, private pack `quests-2069/lineagedecos-export/SkeletalMesh/`).** `Q_mark_m00.psk`: 86 vertices, 168 faces, one bone `Cylinder0155`,
bbox x -3.1..3.1, y -0.7..0.7, z -6.1..6.1 (a thin extruded "?" ~12 units tall). `e_mark_m00.psk`: 56 vertices, 104 faces, one bone `Cylinder01`, z -6.3..6.3.
Preview with `Q_t00` / `e_t00`: front view is a clean yellow "?" / blue "!"; side view is a flat slab (extrusion depth ~1.4). So the retail mark is a 3D glyph that reads from the front
and is edge-on from the side. **Neither mesh has its own MeshAnimation**; `float_anim` belongs to the fishing float (see section 2), so spin/bob of the marks is native code, not an animation asset.
Remaining: how the native client places, spins and bobs the mark (sink/rise), and the orange `e_t01` case; then FBX conversion through the existing
`Assets/Editor/L2EffectGenerator/Blender/psk_psa_to_fbx.py` (mesh mode) and import with `.meta`.
Note for the report that Nikita sees marks sinking and spinning: that is not in this code on dev (the mark is a flat GUI quad); it may come from his local build, to be checked with him.

## 4. Compass / radar (top right)

**Original source.** `RadarContainerWnd` (script `RadarContainerWnd.uc`, layout `ui-original/RadarMapWnd.json`) + `RadarWnd` (`RadarWnd.uc`, `ui-original/RadarWnd.json`) + native `UIAPI_RADAR`.
Events 1730 AddTarget, 1740 DeleteTarget, 1750 (clear), 110 zone change (`RadarWnd.OnEvent`: shows an icon per zone type 8..15 and a fading `movingtext` zone caption,
`SetRadarColor(color, 2s)`: Grey, Blue, Orange, Red, Green; sysstrings 1284..1290). The radar is rendered by the engine from 3D parts of `LineageDecos.ukx`:
`radar_back`, `radar_arrow`, `radar_n`, `radar_center`, `radar_time`, `radar_dot_enemy|party|target|tutorial1|tutorial2`, plus `L2UI_CH3.Radar.*` 2D textures
(`radar_back` 128x128, `radar_arrow` 128x128, `radar_n` 16, `radar_myself` 16, `radar_target|party|bloodhood|tutorial1|tutorial2` 8x8).

**Packets.** Mobius `RadarControl(0|1, type, x, y, z)` and `ShowRadar`; sent by quest scripts and the Tutorial. Our wire: `QuestDirection`.

**What Fineage has.** `QuestRadarHud` (UI Toolkit, inside the extracted 102x102 container): the `radar_back` disc, the fixed north mark, the rotating arrow and the target blip fed by `QuestDirectionSight`;
`radar_back/arrow/n/myself/target` PNGs and icon1..9 are in `Data/UI/Map/Radar`.

**Gaps.** Other targets (party `radar_party`, enemy, tutorial 1/2, bloodhood), `radar_time`, the `radar_dot_*` parts and `ln`, zone-change colour fade and the moving zone caption (event 110), and the 3D-rendered look are missing;
the target blip works only for the single tracked quest; no RadarControl add/delete semantic (list of targets).

**Extraction result (2026-12-09, private pack `quests-2069/lineagedecos-export/SkeletalMesh/`).** All radar parts exported as `.psk`; they are **flat quads in the XY plane** (4 vertices, 2 faces; `radar_time` 32 v):
`radar_back` 100x100 (texture `L2UI_CH3.Radar.radar_back`, metal compass rose with spikes), `radar_arrow` 100x100 (`radar_arrow`, light-blue ring + blue arrow), `radar_center` 15x15,
`radar_n` ~15x14, `radar_dot_*` 5x5. Preview `psk-preview/radar_back_arrow_top.png`. Native drawing: `UCanvas::{DrawRadarBack, DrawRadarTarget, DrawRadarEtc}` (engine.dll) and `NCRadarWnd::OnPaint`
(nwindow.dll); targets: `UIAPI_RADAR.{AddTarget, DeleteTarget, DeleteAllTarget}` + events 1730/1740/1750.
Remaining for #2080: layering/rotation rules of the parts, zone colour fade + moving caption, multiple targets; original screenshot of the radar for comparison.

### Part table, draw order and the backdrop fix (2026-12-10)

- The compass parts, their original quad sizes and the back-to-front draw order live in one place in the client,
  `Assets/Scripts/Fineage.Game/Rendering/UI/QuestRadarLayout.cs`; `QuestRadarHud` and `InterludeHudWindowCatalog.RadarWnd` both read it.

  | part | texture | quad in `RadarContainerWnd` (102x102) | layer |
  | --- | --- | --- | --- |
  | `radar_back` | 128x128 `L2UI_CH3.Radar.radar_back` | 100x100 centred at (1,1) | 0 (bottom) |
  | `radar_arrow` | 128x128 `L2UI_CH3.Radar.radar_arrow` | 100x100 centred at (1,1) | 1 (rotates) |
  | `radar_n` | 16x16 `L2UI_CH3.Radar.radar_n` | 16x16 on the rim, 40 px from the centre | 2 |
  | `radar_myself` | 16x16 `L2UI_CH3.Radar.radar_myself` | 16x16 at the centre | 3 |
  | `radar_target` | 8x8 `L2UI_CH3.Radar.radar_target` | 8x8, rim position of the tracked target | 4 (top) |

- **Fixed:** `radar_back` was absent from the `QuestRadarHud` part list, so the HUD drew the arrow, north mark, self and the
  quest blip straight onto the world — the "no radar backdrop, only the arrow on a lilac background" report. The disc is now
  loaded and added as the bottom layer; a missing texture still logs `[QuestRadar] missing texture path=...` and blocks the HUD.
  Blips moved 1 px inward because the rim is now derived from the 100 px disc quad (40) instead of the 102 px window (41).
- Still not drawn (declared in `QuestRadarLayout.UndrawnParts`, not silently skipped): `radar_time` (clock ring, 32 vertices,
  size not measured), `radar_dot_enemy`, `radar_dot_party`, `radar_dot_tutorial1`, `radar_dot_tutorial2` (5x5 quads), and the
  `ln` part (named by the original draw list; it is absent from the `LineageDecos.ukx` export index, so its geometry is not extracted).
- `radar_center` is a quad name, not a missing texture: the engine draws it with `radar_myself`, which the HUD already draws at the centre.
- Reference composite: `tools/ui-extract/compose_radar_reference.py` renders the committed original textures at that geometry into
  `shots/Radar-original-vs-fineage.png` (left = with `radar_back`, right = the pre-fix part list). It is **not** a retail-client
  screenshot — the Fineage side of the comparison has to be captured in playtest.

## 5. Quest items window

**Original source.** There is no separate window: quest items are the **`QuestItem` ItemWindow of `InventoryWnd`** (`InventoryWnd.json` (private pack): `QuestItem` at (9,188) 236x139, stacked on `InventoryItem`, switched by `InventoryTab` at (12,159) 189x23).
`InventoryWnd.IsQuestItem(Info)` = `Info.ItemType == 3`; items of type 3 go to `m_questItem` on add / update / delete (events for `InventoryWnd`), not to `m_invenItem`. Quest items cannot be used (sysmsg 148 "You cannot use quest items.").

**Packets.** Mobius `ItemList` / `InventoryUpdate` with the item's type; quest items are normal inventory rows with etc-item type quest.

**What Fineage has.** Quest rewards and the item count lines in the old `QuestWindow` (`QuestJournalResolver.CountInBag`); no quest-item tab in the Fineage inventory (to be checked in the inventory code).

**Drag (InventoryWnd.uc).** `QuestItem` accepts reorder only from another `QuestItem` (`OnDropItem` when `strTarget == "QuestItem"` and `DragSrcName == "QuestItem"`). Trash and ground drop go through the same dialogs/packets as regular bag items; the server accepts or refuses. There is no client-only shortcut/enchant special case in `InventoryWnd.uc` for quest rows.

**Gaps (Fineage).** Quest tab slot host (`QuestItem` page) and tab split — see #2081. Original tab texture states. Quest-item use shows **systemmsg 148** from the server after `RequestUseItem` (client does not hard-block use).

## 6. Sounds

**Original source.** Mobius `QuestSound` enum -> `PlaySound("ItemSound.quest_*")` (opcode 0x98): `quest_accept`, `quest_middle` (step done / collection complete), `quest_finish` (quest complete), `quest_itemget` (quest item gained),
`quest_giveup`, `quest_before_battle`, `quest_jackpot`, `quest_fanfare_1|2|middle`, `quest_tutorial`; class-transfer system messages carry `ItemSound.quest_fanfare_2` (1308) and `quest_fanfare_1` (1606);
"You caught something!" (1469) carries `quest_itemget`. Files exist as `Data/Sounds/ItemSound/quest_*.wav` in the repo (12 files).
`PlaySound` fields: `int 0`, `string file`, `int 0`, `int objectId`, `x`, `y`, `z`, `int 0`.

**What Fineage has.**
- Server: `QuestSounds` (Accept, Middle, Finish, ItemGet, GiveUp) added to the `QuestMachine` plan (`DropItemOp` / `GiveItem` -> ItemGet, cond change -> Middle, exit -> Finish) and fanned out as `PlaySound` to the quest owner only (`ZoneWorldQuests`).
- Client: `NetQuestFxApply.ApplyPlaySound` -> `QuestInterludeSound.Play`.

**Gaps (bug).** `QuestInterludeSound` builds `Data/Sounds/ItemSound/` + the whole wire token. The wire token is `ItemSound.quest_itemget`, so the path becomes `Data/Sounds/ItemSound/ItemSound.quest_itemget`, which does not exist: every quest sound ends in `[PlaySound] missing sound asset`.
There is already one token -> path pipeline (`InterludeSoundTokenPath.TryFromDatToken` + `ResourcesPathFromFmodEvent`); the quest player is a second, wrong, parallel path.
The server does not send `quest_fanfare_*`, `quest_jackpot`, `quest_before_battle` (Mobius sends them from a few scripts and class-transfer messages).

## Server support summary (Fineage-Backend dev)

Present: `QuestCatalog`/`QuestMachine` (Mobius-ported quest scripts, behavioural goldens #1168), journal persistence, `QuestList` (enter-world burst, change, request), `QuestNpcMarks`, `QuestDirection`, `PlaySound`, tutorial UI, reward rows.
Not present: `ShowRadar`/`RadarControl` list semantics (one tracked target only), quest-item flag in `ItemList` (needs a check), `RequestQuestAbort` is wired (`QuestPacketHandler.OnAbortAsync`).

## Order of work (matches the GitHub issues)

1. Journal tab empty (data wiring, single source of truth) -> 2. Journal tab as the original tree (needs the textures above) -> 3. Sounds (path bug) ->
4. Overhead arrow (needs `float_m00` + effect extraction) -> 5. NPC marks (needs `Q_mark_m00`/`e_mark_m00` meshes) -> 6. Compass/radar -> 7. Quest items in the inventory.
