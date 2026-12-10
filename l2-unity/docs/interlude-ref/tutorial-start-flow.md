# Interlude newbie start flow (tutorial, Newbie Helper, Newbie Guide)

Research note for #2099 / #2076. This is a description only. No script, HTML or binary is copied.
References use the file and line numbers of L2J Mobius CT_0_Interlude `master` @ `7407147dfe9a` (2026-12-09):
- `dist/game/data/scripts/quests/Q00255_Tutorial/Q00255_Tutorial.java` (Q255)
- `.../quests/Q00999_T0Tutorial/Q00999_T0Tutorial.java` (Q999)
- `.../ai/others/NewbieHelper/NewbieHelper.java` (NH)

Retail client scripts are referenced by name from the private Interface.u decompile: `TutorialBtnWnd.uc`, `TutorialViewerWnd.uc`, `QuestBtnWnd.uc`, `QuestTreeWnd.uc` and `SystemMsgWnd.uc`. Window geometry comes from `interface.xdat`.

## 1. Who is who

| Role | NPC ids | Script | What it does |
|---|---|---|---|
| Tutorial driver (no NPC) | — | Q255, `super(-1, "Tutorial")` (Q255:169) | Event state machine. Voice, the question-mark button, tutorial HTML windows and radar targets. **Quest id −1: it never appears in the journal.** |
| Newbie Helper (per race village) | 30009, 30019, 30131, 30400, 30530, 30575 (+ 30011/12/56/18/20/21/401–404/574 aliases) | Q999 `npcType 1` | Asks for a Blue Gemstone (6353). Exchanges it for the race token (Recommendation 1067/1068, Leaf of Mother Tree 1069, Blood of Jundin 1070, Voucher of Flame 1496, License of Miner 1498) plus 200 beginner soulshots (5789) or 100 beginner spiritshots (5790) (Q999:303–350). |
| Grand Master of the start village | 30008 Roien, 30017 Gallint, 30370 Nerupa, 30129 Mitraell, 30528 Laferon, 30573 Vulkus | Q999 `npcType 0`, events `<npc>_02/_04` | Takes the token and gives 50 SP plus another batch of class shots. Sets a radar point. One time only (`onlyone`) (Q999:198–245). |
| Newbie Guide | 30598–30602 | NH | On first talk under level 18, and **only when Q255 `Ex == 4`** (NH:59), gives shots (200 SS, or 100 SpS for mages except Orc Mystic), 12 Newbie Travel Tokens (8542) and 2 Scroll: Recovery (8594) (NH:41, 51–75). Its page also offers the supplemental-magic buffs (`SupportMagic` bypass, levels 8..39 in CT0) and the travel-token teleports. |
| Gremlin | 18342, 20001 | Q999 `onKill` (Q999:391–418) | The first kill shows question mark 3. While `Ex == 2` and no gem is held, it drops the Blue Gemstone. |

Q999 `extends Script` (Q999:34). It is not a journal quest either. NH keeps its one-time flag in a script state, not a journal quest.

## 2. First login: what fires and when

**Creation.** Q255 state is created `STARTED` at character creation (`CharacterCreate.startTutorialQuest`, CharacterCreate.java:324/344).

**Enter world.** `EnterWorld.loadTutorial` fires event `UC` (EnterWorld.java:387, 753). In Q255:190, below level 6 and until `onlyone`, `ucMemo` decides the step:
- **0** (fresh character): timer `QT` at 10 s, `Ex = -2`.
- **1**: question mark 1 + voice 006 + `ItemSound.quest_tutorial`.
- **2**: question mark 3 if `Ex == 2`, or question mark 5 if a gem is held.
- **3**: question mark 12 + `TutorialEnableClientEvent(0)`.

**`QT` timer chain** (Q255:234):
- `Ex -2`: plays the race/class voice `tutorial_voice_001a..i` and opens the welcome page `tutorial_<race>_<class>001.htm` (table `QTEXMTWO`, Q255:36). Sets `Ex -3` and re-arms 30 s.
- `Ex -3`: voice 002, `Ex 0`.
- `Ex -4`: voice 008, `Ex -5`.

**Tutorial window links `TE<n>`** (RequestTutorialLinkHtml → Q255:265). These walk the basic-controls pages:
- `TE2`: page 02 [Movement], then `EnableClientEvent(1)`.
- `CE1`: the client reports the player moved. Page 03 [Point of view] + `EnableClientEvent(2)` (Q255:379).
- `CE2`: camera rotated. Page 05 [Reset POV] + `EnableClientEvent(8)` (Q255:386).
- `CE8`: POV reset. Page `tutorial_<race>007.htm` [Talk to a Newbie Helper] + **`addRadar` to the race's Newbie Helper** (table `CEEa`, Q255:50/393) + voice 007. Sets `ucMemo 1`, `Ex -5`.
- `TE1`: closes the page, shows question mark 1 and re-arms `QT` (`Ex -4`).
- `TE0` and `TE12`: close.
- `TE7`/`TE8`/`TE10`: pages 100/101/103.
- `TE23..28`: 2nd-class-transfer pages.

**Client-event triggers that are not from the controls tour** (`CE<id>`, Q255:376–569):
- `CE30` on death below level 10: voice 016 + question mark 8 (PlayerStatus.java:312).
- `CE45` at HP ≤ 30% below level 10: voice 017 + question mark 10 + `EnableClientEvent(800000)` (PlayerStatus.java:328).
- `CE800000` on sit: voice 018 + page 21z.
- `CE57` first adena pickup: question mark 23.
- `CE6353` Blue Gemstone pickup: voice 013 + question mark 5.

  Both pickup events come from `Item.java:271`, which fires `CE<itemId>` on pickup.
- `CE40` on level-up (PlayerStat.java:239):
  - level 5 fighter (or Orc Mystic): question mark 9;
  - level 6 with no class change: question mark 24;
  - level 7 mage: question mark 11;
  - level 15: question mark 33;
  - level 19 base class: question mark 35 (1st transfer);
  - level 35 first class: question mark 34.

**Question mark clicks `QM<n>`** (RequestTutorialQuestionMark → Q255:572):
- QM1: Newbie Helper page + radar.
- QM3: page 09 [Picking up items] + `EnableClientEvent(1048576)`.
- QM5: page 11 "you found the Blue Gemstone, go back to the guide" + **radar back to the Newbie Helper**.
- QM7: page 15 [Map: the guide is the red flag].
- QM8: page 18.
- QM9/QM11: skill-learning page + **radar to the class trainer** (table `QMCa`, Q255:64).
- QM10: page 19.
- QM12: page 15.
- QM17/23/24/26/33/34/35: the newbie-level, buffs and class-transfer pages.

**Newbie Helper loop** (Q999):
1. The first talk sets `Ex 0` and starts `TimerEx_NewbieHelper` (30 s → voice 009a/b, `Ex 1`).
2. Kill Gremlins: question mark 3, `Ex 2`, gem drop.
3. Talk with the gem: the gem is taken, the token and shots are given, `Ex 3`, `ucMemo 3`. The timer gives voice 010a and `Ex 4`.
4. Grand Master: token → 50 SP + shots, `TimerEx_GrandMaster` (60 s → question mark 7 + voice 025).
5. Only now (`Ex == 4`) does the Newbie Guide gift unlock.

## 3. Client side (retail UI)

- **Question mark = `TutorialBtnWnd`.** It is not an overhead mark. It is a 32×32 `EffectButton` `btnTutorial` anchored at the bottom-left of `ChatWnd` (+5, −5); `SystemMsgWnd.uc` re-anchors it when the system-message window toggles. Textures are `L2UI_ch3.ConsoleBtn.TutorialBtn`, `_down`, `_light`, with glow `l2ui_ch3.etc.glowbtn1/2`.
  - Event 1510 with param `QuestionID` shows the window and starts the button glow (`TutorialBtnWnd.uc` OnEvent).
  - A click hides it. The engine then sends `RequestTutorialQuestionMark(QuestionID)`, which the script runs as `QM<n>`.
  - Next to it, at +42, sits `QuestBtnWnd` (event 1520, param `QuestID`, same glow behaviour). At +79 sits `MailBtnWnd`.
- **Tutorial pages = `TutorialViewerWnd`.** It is not the NPC dialog window. It is a 310-wide window anchored top-right, with backgrounds `l2ui_ch3.tutorialwnd.tutorial_back1/2/3` and an `HtmlTutorialViewer` HtmlCtrl. Event 2430 (`HtmlString`) loads the page and resizes the window to the HTML height; event 2440 hides it. Links inside call `RequestTutorialLinkHtml` (`TE<n>`).
- **`TutorialEnableClientEvent(n)`** arms one client-side detector. Per the page texts: 1 = moved, 2 = camera rotated, 8 = camera reset, 800000 = sat down, 1048576 = item pickup. When the detector fires, the client sends `RequestTutorialClientEvent(n)`.
- **Arrow / radar.** `addRadar` (`RadarControl`) puts the red flag on the map/minimap. The tutorial texts (007, 11) say "follow the direction of the arrow above your character". So the radar target also drives the overhead quest arrow `e_u088_a` described in `binaries/quest-marks-engine.md`. **The tutorial uses no NPC overhead mark (`e_mark_m00`).** Neither Q255 (id −1) nor Q999 has a questname row, so `APawn::IsShowQuestMark` never sees them.

Open points:
- Which engine handler raises 1510, 1520 and 730 has not been pinned in engine.dll. The `push imm32` scan finds no 1510; 1520 and 730 only hit unrelated code.
- `ExShowQuestMark(questId)` could map to `QuestBtnWnd` 1520 (param `QuestID`) or to `QuestTreeWnd` 730 (param `QuestID`, expands the node). It needs one more RE pass before the client wires it.

## 4. Fineage today (backend `dev`, client `dev`, 2026-12-09)

| Area | State |
|---|---|
| Q255 driver (UC/QT/TE/CE/QM state machine, voices, question marks, tutorial pages, radar) | **Missing.** Backend `data/quests/00255_tutorial` is a port of **Q999** (Newbie Helper / Gremlin / Grand Master dialogs) under id 255. |
| Q999 | `data/quests/00999_newbie_tutorial` has dialogs **identical** to 00255 (83 dialogs, same NPCs). The same flow exists twice, which is a duplicate path. |
| Journal visibility | 255 and 999 are normal journal quests, so they go into QuestList and the journal. Retail shows neither (Q255 id −1, Q999 a Script). |
| `condClientFx` on 255/999 | Invented: question mark + voice 007/017 on cond 1/2. That is not the Mobius trigger set (§2). |
| Newbie Guide gift | `NewbieHelperGift`, Zone `TryNewbieHelperGift`: gives on first talk under 18 **without** the `Ex == 4` gate, and stores the flag as journal quest **256** (Completed). That id lands in the OneTimeQuest bitmap, but retail keeps it in a hidden script state. |
| Supplemental magic / travel tokens | Present (`newbie-buffs.json`, `NewbieBuffCatalog`: SupportMagic 8..39, refusals, tokens). |
| Inbound `RequestTutorialLinkHtml / PassCmd / QuestionMark / ClientEvent` | Listed as partial in wire-coverage. There is no Zone handler wired to a tutorial state machine. |
| Client question mark | `TutorialQuestOverlay`: a 48 px box at the screen centre using `LineageDecos/Q_t00`. It has no QuestionID, no glow and no click → `RequestTutorialQuestionMark`. Retail is `TutorialBtnWnd` (textures not imported). |
| Client tutorial pages | Shown in the NPC `HtmlWindow`. Retail is `TutorialViewerWnd` (top-right, own textures). |
| Client events | `QuestTutorialClientEvents` stores the enabled ids, but nothing detects move/rotate/reset/sit/pickup or sends `RequestTutorialClientEvent`. |
| Radar for the tutorial | Quest ops have no `add_radar`. The `QuestDirection` opcode (= Mobius `RadarControl`) is only used by RaidbossInfo. |

## 5. What a 1:1 port needs (for the follow-up issue, no code here)

1. Backend: one tutorial state machine ported from Q255. Make it journal-invisible, created at character creation, with the events UC/QT/TE/CE/QM and the triggers enter-world, death, HP ≤ 30%, level-up, item pickup and sit. Merge 255/999 into a single Q999 Newbie Helper script that is also journal-invisible. Delete the duplicate `00999_newbie_tutorial` data, the invented `condClientFx`, and journal quest 256 for the Newbie Guide flag; gate the gift on `Ex == 4`.
2. Backend: add a quest/script `add_radar` op that emits `QuestDirection` (RadarControl), and wire the four inbound tutorial requests.
3. Client:
   - `TutorialBtnWnd`: original textures, glow, `QuestionID`, click → `RequestTutorialQuestionMark`.
   - `TutorialViewerWnd`: original layout, links → `RequestTutorialLinkHtml`.
   - Client-event detectors for 1/2/8/800000/1048576 → `RequestTutorialClientEvent`.
   - Radar target → the shared quest-target service (minimap flag + `e_u088` arrow).
   - Delete `TutorialQuestOverlay`.
