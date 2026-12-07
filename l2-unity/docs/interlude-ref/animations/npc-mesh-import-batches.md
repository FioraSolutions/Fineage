# NPC mesh import — batch: LineageNpcsEV

One batch = one original animation package. This file lists, per batch, what changed and what
the original Interlude client cannot serve. Regenerate the numbers with
`tools/interlude-extract/check_npc_mesh_gap.py`.

## Batch 1 — `lineagenpcsev.ukx` (props / event objects)

**Was → now:** 1 of 41 referenced `LineageNpcsEV` meshes resolved → **21 of 41**.

| | before | after |
|---|---|---|
| meshes referenced by `npcgrp` | 41 | 41 |
| resolved to a committed FBX | 1 (`rune_holything_m00`) | 21 |
| exported in this batch | — | 20 |
| textures added to `LineageNpcsTexEV` | 4 | 52 |

### Exported (20)

All exported with umodel (linux/amd64 in Docker) → `.psk`, converted with the existing
`Assets/Editor/L2EffectGenerator/Blender/psk_psa_to_fbx.py` (`mesh` mode, `bScaleDown=True`).
Placed at `Animations/LineageNpcsEV/<mesh>/Model/<mesh>.fbx`, the layout
`rune_holything_m00` already uses. Each is a static prop: one anchor bone, meter scale.

| mesh | npc ids | materials |
|---|---|---|
| `Holy_grail_m00` | 32028 | `Holy_grail_t00` |
| `azit_contest_pile_a_m00` | 35607 | `azit_contest_pile_t00/t01/t02_a` |
| `azit_contest_pile_b_m00` | 35608 | `azit_contest_pile_t00/t01/t02_b` |
| `azit_contest_pile_c_m00` | 35609 | `azit_contest_pile_t00/t01/t02_c` |
| `azit_contest_pile_d_m00` | 35610 | `azit_contest_pile_t00/t01/t02_d` |
| `azit_contest_pile_e_m00` | 35611 | `azit_contest_pile_t00/t01/t02_e` |
| `azit_contest_pile_winner_m00` | 35606 | `azit_contest_pile_t00/t01/t02_twinner` |
| `dinosaur_nest_m00` | 18344, 32118 | `dinosaur_nest_t00/t01` |
| `farm_hedge_m00` | 35643 | `farm_hedge_t00/t01` |
| `grail_brazier_b_m00` | 32027 | `grail_brazier_t00/t01/t03` |
| `heretical_sanctuary_gatekeeper_a_m00` | 32034 | `heretical_sanctuary_gatekeeper_a_t00…t03` |
| `heretical_sanctuary_gatekeeper_b_m00` | 32036 | `heretical_sanctuary_gatekeeper_b_t00…t02` |
| `heretical_sanctuary_openner_a_m00` | 32035, 32037, 32039, 32040 | `heretical_sanctuary_openner_a_t00…t02` |
| `ice_sculpture_b_m00` | 32022, 32031 | `ice_sculpture_b_t00…t02` |
| `ice_sculpture_c_m00` | 32021, 32030, 32077…32079 | `ice_sculpture_c_t00/t01`, `ice_sculpture_b_t02` |
| `ice_shelf_m00` | 32023 | `ice_shelf_t00…t03` |
| `pavel_weather_controller_m00` | 18017, 32042, 32043 | `pavel_weather_controller_t00…t03` |
| `primeval_raid_teleporter_m00` | 32109 | `primeval_raid_teleporter_t00/t01` |
| `strange_mechanical_instrument_m00` | 32032 | `strange_mechanical_instrument_t00…t03` |
| `trioll_altar_a_m00` | 32051, 32058…32068 | `trioll_altar_t00…t02` |

Two textures are shader aliases of one albedo: `pavel_weather_controller_t00_sh` and
`trioll_altar_t02_sh` store the same image as the `t00` / `t02` texture they name, because the
material references the `_sh` key. `ice_sculpture_c_m00` reuses `ice_sculpture_b_t02`; the
original package has no `ice_sculpture_c_t01/t02`.

### Not in the original — belongs to #2032 (Classic base)

22 meshes these `npcgrp` rows name do not exist in `lineagenpcsev.ukx` at all. They arrive
only because the Classic table is loaded as the base dictionary (issue #2032). Nothing is
generated for them: when #2032 makes the Interlude tables the only base, these references
disappear by themselves.

`npc id` → mesh:

```
9023 camp_fire_m00              18003 oak_candle_m00            24065,24069,24075,24076,24077 herb_pot_m00
13551 wood_b_m00                18002 puppet_m00               27483 fire_flower_m00
13552 wood_a_m00                18868 rosehip_fragrant_m00      30021 e_smith_master_MDwarf_A_stuff
19135 ballista_m01              18684,18687,18690,19378 star_stone_m00
19545 collision_dummy           18685,18688,18691 star_stone_m01
30203 elobrate_machine_m00      18686,18689,18692 star_stone_m02
34016 teleport_device_m00       34036 monastery_treasurebox_m00
34088,34278 x_mas_bigtree_m00   34216 Advance_quarters_m00
34274,34276 e_smith_master_MDwarf_B_stuff
36742,36749 native_thing_of_territory_m01
18001,9008…9012,15941,15942,18005,18006,18008–18014,18018,18019,18055,18919,29110,30402,34024–34027,39017 n_event_stakato_egg_m00
```

### Server-spawned but unsupported — a real gap, not a Classic artifact

`n_event_stakato_egg_m00` (npc id **18001**) is spawned by
`data/spawns/aden_the_forbidden_gateway.json` and `data/spawns/giran_dragon_valley_monsters.json`,
and the original Interlude client has no such mesh in `lineagenpcsev.ukx`. Since nothing may be
substituted, an entity with id 18001 gets the missing-mesh error naming the id, the package and
the expected path; the spawn itself is still correct. Track with #2032 — the id must be
resolved from original data or the spawn corrected, not by inventing a mesh.
