# Interlude quest marks over NPCs and the quest arrow: reversed from the retail engine

Issues #2099 (NPC marks), #2078 (quest arrow), #2079 (mark meshes); epic #2069. Doc only: no binaries, no dumps in git.

## How the evidence was obtained

- `system/engine.dll` of the retail Interlude client (md5 `56c0d36c9e1e1f45f0a3511d0e271c1c`, 2007-02-28) is packed with Themida (code section encrypted on disk).
  It was unpacked by loading it under Wine (`LoadLibrary`, the Themida stub decrypts the code in `DllMain`) and dumping the mapped image;
  the export table (10061 names) stays valid and Core.dll imports were resolved from the same process. Image base `0x10300000`.
- Decompiled with Ghidra 12.2 headless and disassembled with capstone. Addresses below are VAs of the function bodies
  (the exported names are `jmp` thunks to these bodies).
- Private copies (not in git): `/workspace/interlude-ref-private/quests-2069/{sys,ghidra}` on the bot box: unpacked image, label map, decompiled C.
- Cross-checked with the Interlude `.uc` scripts (`l2-unity/docs/interlude-ref/scripts`, `Interface.u`, `nwindow.u`), `questname-e.dat`, `npcgrp.dat`,
  `l2.ini` (decrypted, Lineage2Ver413) and L2J Mobius CT0 Interlude.

Confidence: **high** = read directly from code; **medium** = code plus one inferred step; **low** = hypothesis.

## 1. Quest marks over NPCs

### Pipeline

| Step | Where | What |
|---|---|---|
| NPC list of quests | `UGameEngine::OnNpcInfo` `0x1048dc30`, loop at `0x1048e761-0x1048e7ca` | Only when `GIsL22DQuestMark == 0` and the `User` is an NPC (`User+8`, set to 1 by the NpcInfo handler `0x104393f0`, 0 by UserInfo). Copies the npcgrp quest list of that NPC (`FL2NpcData+0xb8` array, count `+0xbc`) into `APawn.NQuestList` (`Pawn.uc:615`, pawn `+0x18bc/+0x18c0`). **high** |
| npcgrp column | `npcgrp.dat` field that our TSV calls `unk1_cnt / unk1_tab` | Darin 30048 = `[1]` (Letters of Love), Roien 30008 = `[101]` (Sword of Solidarity), Newbie Helper 30009 = `[0]`, Gremlin 20001 = `[0]`. 280 NPCs have a non-zero list. Community note for Freya (MaxCheaters topic 146195) describes the same npcgrp list. **high** |
| Refresh trigger | `UNetworkHandler::NotifyQuestMark` `0x10432580` → `APawn::RefreshQuestMark` `0x1062cbd0` for every known pawn | Called from: UserInfo handler `0x10433270` (own level/class changes), QuestList handler `0x10437ba0`, NpcInfo handler `0x104393f0` (new NPC). **high** |
| Decision | `APawn::IsShowQuestMark` `0x1062ae30` | See below. Returns -1 (no mark), 0 or 1. **high** |
| Spawn / delete | `RefreshQuestMark`: result >= 0 → `APawn::CreateOverHeadAlarm(result)` `0x10625d70`, else destroy `Pawn.OverHeadAlarm` (`+0x1680`) | **high** |
| Draw | `UCanvas::DrawTargetName` `0x10548f40`, block `0x10549fa0-0x10549ff9` | The alarm actor is drawn by `UCanvas::DrawActor` `0x10548b40` as part of the NPC name plate. **high** |

`FL2NpcData::HasProperQuest(int,int)` (`0x103574b0`) is an empty stub returning false in Interlude: it is not used. **high**

### `IsShowQuestMark` rules (for the local player)

For every quest id in the NPC's `NQuestList`, with `q = FL2GameData::GetQuestData(id, 1)` (questname row of step 1):

1. Level: `q_level` min <= player level <= max (max 0 means no upper bound; min 0 and max 0 means any). Fields `+0x5c/+0x60`. **high**
2. Class: if `class_limit` (`+0xa0`, count `+0xa4`) is not empty it must contain the player's class id. **high**
3. Not completed: bit `id` (ids 10255..11024 use `id-10000`) of the **OneTimeQuest** bitmap must be clear (`0x1060faf0`). **high**
4. Not active: the quest is not in the player's current QuestList (`0x1062aa90`, 12-byte entries `{?, id, state}`). **high**
5. Prerequisite: if `cleared_quest` (`+0xbc`) > 0, that quest's bit in the OneTimeQuest bitmap must be set. **high**
6. Items: if `have_item` (`+0xac`, count `+0xb0`) is not empty: `or_and` (`+0xc0`) = 0 → any one item in the inventory; 1 → the loop keeps only the result of the last item (retail code quirk). **high**
7. Every quest that passes is counted. The result is 1 if **all** passing quests have `mark_type` (`+0xb8`) = 1, else 0. No passing quest → -1. **high**

So the mark means only "this NPC can **start** a quest for you now". There is no "in progress" or "come back / report" mark in Interlude. **high**

The bitmap: the QuestList handler (`0x10437ba0`) reads `h count`, `count × dd {questId, state}`, then **`b[128]` "OneTimeQuest"** (1024 bits) into `NetworkHandler+0x5030`.
Mobius CT0 does not send it (`QuestList.java`: `// packet.writeB(new byte[128]);`), so on L2J servers rules 3 and 5 see an empty bitmap. **high**

### `questname-e.dat` field names (from `FL2GameData::QuestDataLoad` `0x1046bfa0`, text loader)

`id, level, title, sub_name, desc, item_id[], item_num[], item_num_disp, target_loc(x,y,z), q_level(min,max), type, minimap_only, target_name,
journal_disp, start_npc_id, start_npc_loc(x,y,z), q_requirement, quest_intro, mark_type, cleared_quest, or_and, search_zoneid, class_limit[], have_item[]`

Mapping to our `Questname-e_interlude.txt` columns (binary order; **medium** for the 3 UNK columns, **high** for the rest):
`quest_x/y/z` = target_loc, `lvl_min/lvl_max` = q_level, `quest_type` = type, `entity_name` = target_name, `contact_npc_id` + `contact_npc_x/y/z` = start_npc_id/loc,
`restricions` = q_requirement, `short_description` = quest_intro, `req_class[]` = class_limit, `req_item[]` = have_item,
**`clan_pet_quest` = `mark_type`**, `req_quest_complete` = cleared_quest, **`UNK_3` = `or_and`**, `area_id` = search_zoneid;
`get_item_in_quest`, `UNK_1`, `UNK_2` are `item_num_disp`, `minimap_only`, `journal_disp` in some order (not pinned yet).
`mark_type = 1` only on 16 quests (pet, clan, Black Swan, Help the Uncle/Sister/Son, Repent Your Sins, ...).

### What is drawn

`CreateOverHeadAlarm(type)` (`0x10625d70`):
- Spawns `Engine.L2Alarm` (`L2Alarm.uc`: `DrawType=DT_Mesh`, `bFixedRotationDir`, collidable/clickable, no RotationRate) at pawn `Location + (0,0,50)`, rotation `(0,0,0)`, `SetCollisionSize(25, 14)`. **high**
- Mesh: always **`LineageDecos.e_mark_m00`** (the "!" glyph). `Q_mark_m00` ("?") is not referenced anywhere in engine.dll, nwindow.dll, Core.dll, Engine.u or Interface.u. **high**
- Skin: type 0 → **`LineageDecosTex.e_t01`** (orange-red), type 1 → **`LineageDecosTex.e_t00`** (cyan). Normal quests are orange "!", the 16 `mark_type=1` quests are cyan. **high**
- Sets bit `0x20` of the alarm's first Actor bool dword (`+0x64`); by `Actor.uc` bool order that is `bHidden`, so it is not rendered in the world. **medium**

Drawing (`DrawTargetName` → `UCanvas::DrawActor(x, y, alarm, 0.87)`):
- Only in 3D mode: `GIsL22DQuestMark` comes from `L2.ini [URL] IsL22DQuestMark` (`UEngine::Init` `0x1057426e`); the retail `l2.ini` has no such key → 0 → 3D mesh mode. The 2D mode (`Canvas.p2DQuestMarkTex`) is off by default. **high**
- Screen position: x = name text left + text width / 2, y = name text top − 32 − 2 px. It is drawn together with the NPC name plate, so it is visible exactly when that plate is. **high**
- `DrawActor` traces camera → actor first (no draw if blocked), sets `DrawScale = 900.1 / distance(camera, alarm) + 0.87`, renders the mesh in a 5° FOV
  scene at that screen point with rotation (0,0,0) relative to the camera. So the "!" faces the camera, shrinks a little with distance, and does **not** spin or bob. **high** (no spin: no RotationRate, no animation in `e_mark_m00`; **medium** that nothing else rotates it)

### Consequences for the starting hall (level 1 Human)

- Newbie Helper 30009, Gremlin 20001: quest list `[0]` → **never a mark**.
- Roien 30008: `[101]` Sword of Solidarity needs level 9-16 → **no mark at level 1**; orange "!" from level 9.
- Darin 30048 (Talking Island): `[1]` Letters of Love, level 2-5 → orange "!" at level 2-5 until taken or completed.

## 2. Tutorial "?" (not an NPC mark)

- `TutorialShowQuestionMark` (Mobius 0xA1) → `UGameEngine::OnTutorialShowQuestionMark` `0x10486ff0` → console vtable `+0x14c` → `TutorialBtnWnd` (event 1510) flashing HUD button. **high** for the engine call; the UI side is the earlier `.uc` reading (#2099).
- `ExShowQuestMark` (Mobius 0xFE 0x1A, string `ExShowQuestMarkPacket`) → `UGameEngine::OnShowQuestMark` `0x10488540` → console vtable `+0x3bc` (the quest window "current quest" event; `QuestTreeWnd.uc` event 730 `HandleQuestSetCurrentID`). **medium** (vtable slot → event 730 not traced inside nwindow.dll).

## 3. Quest arrow over the hero

- Script side: `QuestTreeWnd.uc` `UpdateTargetInfo` (lines 295-391): if the "NPC position" check box `chkNpcPosBox` is on and the expanded step is not completed and has a `target_name`:
  `SetQuestTargetInfo(true, true, true, target_name, target_loc, questId)`; `minimap_only` steps pass `ShowArrow=false` (radar only). Called on event 730 (`HandleQuestSetCurrentID`)
  and when the player clicks a tree node. `QuestListWnd.uc:128-141` does the same with `start_npc_id/start_npc_loc`. **high**
- Engine: `UCanvas::DrawQuestArrow` `0x10544600`. When the player pawn has `bShowArrow` (`Pawn.uc:523`, `+0x1684` bit 0) (or console arrow mode with `GIsArrowMode`, default 1 in Core.dll):
  spawns emitter **`LineageEffect.e_u088_a`** once, and every frame places it at the player's location with `Z += 0.75 × CollisionHeight`, rotation = yaw towards `ArrowTarget`
  (`Pawn.uc:524`, `+0x1688`, pitch and roll zeroed) and renders it. **high**
  Fineage applies that yaw with the shared UE X-forward → Unity Z-forward conversion (`VectorUtils.UeXForwardYaw`, −90°),
  because `etc_questguide00/01/02` point along local **+X** — measured width profile: widest barbs at −X (≈0.81), thin tip at +X (≈0.02).
- Arrival: when `|ArrowTarget − player| <= 128` UU the engine clears `bShowArrow` and tells the console (vtable `+0x67c(0)`, `+0x15c(2, ...)`). On switching off it destroys `e_u088_a` and spawns **`LineageEffect.e_u088_b`** (the disappear burst). **high**
- `e_u088_a` (from the lossless `lineageeffect.u` dump): mesh emitters `etc_questguide00` (Ar00), `etc_questguide01` (Ar01), `etc_questguide02` (ArRing) plus `_I` intro copies,
  sprites `fx_m_t0143` (Core/CoreGl), `fx_m_t0005` (XtalGl), `fx_m_t0068` (Ini), `fx_m_t0061` (RingGl), `fx_m_t0085` (BeamRes), mesh `etc_spawn00` (Beam). `e_u088_b`: Ini, CoreGlow `fx_m_t0138`, RingGl, BeamRes. **high**
- The arrow is a **host-lifetime** emitter, not a cast: the engine spawns `e_u088_a` once and keeps it emitting until the 128 UU arrival/off clears `bShowArrow`. Its UC `LifetimeRange` (0.3-2s, `Ar00`/`Ar01`/`CoreGl`/`XtalGl` = 2s) is the **particle** life, not the emitter life, so a client that stops emission after `Duration` fades the arrow out while the player is still far from the target. Fineage binds exactly that
  (`BaseEffect.BindLifetimeToHost` → `IParticleEmitterV2.BindHostOwnedEmission`, emission window = +inf, `RespawnDeadParticles` stays authored). The one-shot streams (`Ini`, `RingGl`, `Beam`, `BeamRes`, `_I` copies) still play exactly once; only the looping ones recycle. **high**
- `LineageDecos.float_m00` is referenced only next to the monster race / fishing code (`0x104ba610`), never by `DrawQuestArrow`. **high**
- Correction to `docs/ui-original/quests.md` §2: the ring with the blue arrow is **not** `radar_back` + `radar_arrow`; it is the `e_u088_a` effect (questguide meshes). The radar parts are only the compass (#2080).

## 4. Fineage today vs the original

| Topic | Fineage (dev 4c749cd835 / backend 409c3aa7) | Original |
|---|---|---|
| Who gets a mark | Server `QuestMachine.NpcMarks.cs` marks every NPC id of every quest dialog key, including Kill/Attack/Event (monsters) | Client-only, NPCs whose npcgrp quest list has a quest startable now |
| Kinds | Available / InProgress / Return | One kind: "startable"; colour by `mark_type` |
| Mesh | flat IMGUI quad from `Q_t00`/`e_t00`, UV halves flipping (`NameplateQuestMarkDrawer`) | 3D `e_mark_m00`, `e_t01` orange or `e_t00` cyan, camera-facing, static |
| Anchor | nameplate anchor | 34 px above the name text, centred; scale 900.1/dist + 0.87 |
| Arrow source | server `QuestDirection` for the last started quest (`ZoneWorldQuests.Members.cs:133-162`) | client journal step (`target_loc`) when `chkNpcPosBox` is on, or `ExShowQuestMark` |
| Arrow visual | emitter `e_u088_a` (host lifetime), `e_u088_b` on arrival/off, arrival radius 128 UU measured from the pawn | emitter `e_u088_a`, `e_u088_b` on arrival/off, arrival radius 128 UU |
| Arrow emission | host-owned: emission window +inf until the target is cleared; `RespawnDeadParticles` stays authored, so the looping streams (`Ar00`, `Ar01`, `CoreGl`, `XtalGl`) keep running and the one-shots (`Ini`, `RingGl`, `Beam`, `BeamRes`, `_I`) play once | `e_u088_a` lives until `bShowArrow` clears — the UC `LifetimeRange` is per-particle, never the emitter life |
