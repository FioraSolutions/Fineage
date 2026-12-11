# Overhead quest mark ("!") — retail behaviour and Fineage port

Sources: Engine.dll (Interlude) RE in the private pack; addresses below are image VAs.

## Which NPC shows a mark — `IsShowQuestMark` 0x1062ae30
Walks the NPC's npcgrp quest list (`npcgrp.tsv` `unk1_cnt`/`unk1_tab`, generated into
`Assets/StreamingAssets/Data/Meta/NpcQuestList_interlude.txt` by `scripts/gen-npc-quest-list.py`, CI `--check`).
For each quest id, with q = its questname step-1 row, the quest passes when:

| check | questname column |
|---|---|
| `lvl_min ≤ level ≤ lvl_max` (`lvl_max` 0 = no cap) | 39 / 40 |
| `class_limit` empty or contains the class id | `cnt3` 52 + `req_class[]` 53.. |
| OneTimeQuest bit of the quest clear | — |
| quest not in the active journal | — |
| `cleared_quest` 0 or its OneTimeQuest bit set | `req_quest_complete` 129 |
| `have_item`: `or_and` 0 any listed item, 1 only the last listed item (retail quirk) | `cnt4` 122 + `req_item[]` 123..127, `UNK_3` 130 |

Result: no passing quest → no mark; every passing quest `mark_type` (`clan_pet_quest` 128) = 1 → skin `e_t00` (cyan);
otherwise `e_t01` (orange). OneTimeQuest bitmap: 128 bytes; fold 0x1060faf0 maps ids 10255..11023 to id−10000.
Port: `Fineage.Domain/Model/QuestMarkResolver.cs` (+ `QuestMarkResolverEditModeTests`), runtime cache `Game/Quest/QuestMarkService.cs`.

## How it is drawn
* `CreateOverHeadAlarm` 0x10625d70: mesh `LineageDecos.e_mark_m00`, skin 0 → `e_t01`, 1 → `e_t00`; alarm at pawn Location + 50 UU Z,
  rotation 0, hidden in the world.
* `DrawTargetName` → `UCanvas::DrawActor` 0x10548b40 at x = name left + width/2, y = name top − 34.
* `DrawActor`: `DrawScale = 900.1 (DAT_108ae5b0) / |viewport actor − alarm| + 0.87`; Location set to 0; viewport-actor
  `RendMap` = 0xe; camera (SizeX/2 − x, 0, y − SizeY/2), rotation 0, FOV 5 (ignored).
* `FActorSceneNode` 0x1064fee0 → `FCameraSceneNode` 0x1064fbd0 → UpdateMatrices 0x1064b8e0: RendMap 0xd/0xe/0xf are the
  ortho views; 0xe = XZ (screen right = X, up = Z, view along Y) with ortho scale 1.0 when viewport+0x1a8 ≠ 0
  → **1 UU = 1 px × DrawScale**. The mark never rotates; it only shrinks with distance (12.52 UU tall: ~67 px at 200 UU,
  ~33 px at 500 UU, ~22 px at 1000 UU).
* Unknown: the signs of viewport +0x9c/+0xa0 in the 0xe matrix (mirror / which face is front) and whether the mesh
  `RotOrigin` (Yaw 49152) applies before the ortho view. Fineage draws the glyph face-on with the dot down.

Mesh import: the one PSK path, `Assets/Editor/L2EffectGenerator/Blender/psk_to_fbx.py … ue_units`
(guard `scripts/check-single-psk-importer.py`) → `Resources/Data/StaticMeshes/LineageDecos/e_mark_m00.fbx`.

`qmark-preview.png`: offline projection of the original psk with both skins at 200/500/1000 UU (not an in-game shot).
