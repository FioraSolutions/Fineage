# Phase 2 attach sync report (#3569)

Single mechanism: `skill-effects.tsv` is synced from `skill-effect-placement.tsv` by `build_vfx_anchor_catalog.py` (no runtime overlay, no duplicate StreamingAssets index).

**Baseline launch table:** git `429d6a1886516f5426b971fd4b0e60dd11823081` (`l2-unity/Assets/Editor/L2EffectGenerator/Data/skill-effects.tsv`). Pinned in `phase2-attach-sync-baseline.sha` so post-merge regenerations keep the same before/after table.

## Runtime vs generator prefab bake

**In-game skill casts:** `SkillVisualPlayback` builds `CompositePart` from `SkillVisualCatalog` (full `skill-effect-placement.txt`) and **overwrites** `part.spawnAttachmentPoint = action.Attachment` (see `SkillVisualPlayback.cs` — placement table only; prefab YAML `spawnAttachmentPoint` is not used).
Projectile start height / offsets come from placement (`offset_*`, `b_relative_to_cylinder`) via `TryResolveOffset`, not from `CasterRoot` feet on the baked prefab alone.

**L2EffectGenerator / baked prefabs:** `skill-effects.tsv` drives `L2EffectSkillLaunchTable.CreateV2Part` (Editor-only `#if UNITY_EDITOR`). Generator anchor changes matter for **prefab YAML** and Editor preview, not live cast attachment. Generator spawn anchor changed on **42** of **305** synced rows → Mac Unity rebake is a **follow-up** for prefab parity, not a gameplay blocker.

## Change summary (all synced launch rows vs baseline)

- Total launch rows with any column or resolved-anchor delta: **305** (matches `git diff 429d6a1886516f5426b971fd4b0e60dd11823081` → current `skill-effects.tsv` interlude-matched rows).
- Generator resolved anchor changed: **42**
- Catalog-resolved attach changed (SkillVisualCatalog rules on launch-row fields; live casts read `skill-effect-placement.txt` directly): **24**

### By category

- `on_target_column`: **207**
- `attach_documentation_only`: **56**
- `anchor_shift_on_target`: **22**
- `attach_column+on_target_column+on_target_effective+generator_anchor+catalog_attach`: **20**

### `attach_on=9` catalog attach shifts (baseline launch TSV → current)

| skill_id | phase | effect | catalog before (old launch row) | catalog after |
|---:|---|---|---|---|
| 69 | ShotAction | `at_fatal_strike_ta` | TargetCenter | CasterCenter |
| 342 | ShotAction | `at_shock_blast_ta` | TargetCenter | CasterCenter |
| 346 | ShotAction | `mo_battle_roar_ta` | TargetCenter | CasterCenter |

## Full before/after table

| skill_id | phase | effect | spawn_delay | attach before | attach after | on_target before | on_target after | generator before (old launch row) | generator after (current) | catalog before (old launch row) | catalog after (current) | change |
|---:|---|---|---:|---:|---:|---|---:|---|---:|---|---:|---|
| 4 | CastingAction | `mo_dash_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 8 | CastingAction | `mo_focus_sonic_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 28 | CastingAction | `ph_hate_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 69 | CastingAction | `mo_battle_roar_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 69 | ShotAction | `at_fatal_strike_ta` | 0 | 9 | 9 | <empty> | 0 | TargetCenter | CasterCenter | TargetCenter | CasterCenter | `anchor_shift_on_target` |
| 72 | CastingAction | `mo_iron_will_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 78 | CastingAction | `mo_war_cry_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 81 | CastingAction | `at_fatal_strike_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 81 | ShotAction | `el_flame_strike_ta` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 82 | CastingAction | `mo_majesty_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 86 | CastingAction | `mo_reflect_damage_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 92 | CastingAction | `at_shield_stun_ca` | 0 | 3 | 3 | <empty> | 0 | LeftWeaponSocket | LeftWeaponSocket | LeftWeaponSocket | LeftWeaponSocket | `on_target_column` |
| 92 | ShotAction | `at_shield_stun_cs` | 0 | 3 | 3 | <empty> | 0 | TargetCenter | LeftWeaponSocket | LeftWeaponSocket | LeftWeaponSocket | `anchor_shift_on_target` |
| 92 | ShotAction | `at_shield_stun_ta` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 99 | CastingAction | `mo_rapid_shot_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 100 | CastingAction | `at_stun_attack_ca` | 0 | 2 | 2 | <empty> | 0 | WeaponSocket | WeaponSocket | WeaponSocket | WeaponSocket | `on_target_column` |
| 100 | ShotAction | `at_shield_stun_cs` | 0 | 2 | 2 | <empty> | 0 | TargetCenter | WeaponSocket | WeaponSocket | WeaponSocket | `anchor_shift_on_target` |
| 102 | CastingAction | `sp_decay_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 105 | CastingAction | `at_fatal_strike_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 110 | CastingAction | `mo_ultimate_defence_cs` | 0 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 116 | CastingAction | `ph_howl_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 116 | ShotAction | `ph_howl_ta` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 121 | CastingAction | `mo_battle_roar_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 190 | CastingAction | `at_fatal_strike_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 190 | CastingAction | `at_fatal_strike_cs` | 0 | 2 | 2 | <empty> | 0 | WeaponSocket | WeaponSocket | WeaponSocket | WeaponSocket | `on_target_column` |
| 190 | ShotAction | `at_fatal_strike_ta` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 223 | CastingAction | `at_sting_ca` | 0 | 2 | 2 | <empty> | 0 | WeaponSocket | WeaponSocket | WeaponSocket | WeaponSocket | `on_target_column` |
| 223 | ShotAction | `at_sting_cs` | 0 | 2 | 2 | <empty> | 0 | TargetCenter | WeaponSocket | WeaponSocket | WeaponSocket | `anchor_shift_on_target` |
| 223 | ShotAction | `at_sting_ta` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 254 | CastingAction | `dw_spoil_ca` | 0 | 2 | 2 | <empty> | 0 | WeaponSocket | WeaponSocket | WeaponSocket | WeaponSocket | `on_target_column` |
| 260 | CastingAction | `at_fatal_strike_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 260 | CastingAction | `at_stun_attack_ca` | 0 | 2 | 2 | <empty> | 0 | WeaponSocket | WeaponSocket | WeaponSocket | WeaponSocket | `on_target_column` |
| 260 | ShotAction | `at_shield_stun_cs` | 0 | 2 | 2 | <empty> | 0 | TargetCenter | WeaponSocket | WeaponSocket | WeaponSocket | `anchor_shift_on_target` |
| 260 | ShotAction | `at_stun_attack_ta` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 263 | CastingAction | `at_fatal_strike_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 263 | CastingAction | `at_mortal_blow_ca` | 0 | 2 | 2 | <empty> | 0 | WeaponSocket | WeaponSocket | WeaponSocket | WeaponSocket | `on_target_column` |
| 263 | ShotAction | `at_fatal_strike_ta` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 263 | ShotAction | `at_mortal_blow_cs` | 0 | 9 | 9 | <empty> | 0 | TargetCenter | CasterTrail | CasterTrail | CasterTrail | `anchor_shift_on_target` |
| 279 | CastingAction | `at_fatal_strike_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 279 | ShotAction | `pm_lightening_strike_ta` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 323 | CastingAction | `su_summon_a_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 325 | CastingAction | `at_fatal_strike_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 327 | CastingAction | `su_empower_ta` | 0 | 8 | 8 | <empty> | 0 | NamedBone | NamedBone | CasterCenter | CasterCenter | `on_target_column` |
| 342 | CastingAction | `bl_berserker_spirit_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 342 | ShotAction | `at_shock_blast_ta` | 0 | 9 | 9 | <empty> | 0 | TargetCenter | CasterCenter | TargetCenter | CasterCenter | `anchor_shift_on_target` |
| 344 | CastingAction | `at_fatal_strike_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 344 | CastingAction | `at_fatal_strike_cs` | 0 | 2 | 2 | <empty> | 0 | WeaponSocket | WeaponSocket | WeaponSocket | WeaponSocket | `on_target_column` |
| 344 | ShotAction | `at_mortal_blow_cs` | 0 | <empty> | 0 | <empty> | 0 | TargetCenter | CasterRoot | TargetCenter | CasterRoot | `attach_column+on_target_column+on_target_effective+generator_anchor+catalog_attach` |
| 345 | CastingAction | `at_fatal_strike_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 345 | ShotAction | `at_sonic_rage_fl` | 0 | <empty> | 0 | <empty> | 0 | TargetCenter | CasterRoot | TargetCenter | CasterRoot | `attach_column+on_target_column+on_target_effective+generator_anchor+catalog_attach` |
| 346 | CastingAction | `oa_force_rage_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 346 | ShotAction | `mo_battle_roar_ta` | 0 | 9 | 9 | <empty> | 0 | TargetCenter | CasterCenter | TargetCenter | CasterCenter | `anchor_shift_on_target` |
| 346 | ShotAction | `oa_force_rage_fl` | 0 | <empty> | 0 | <empty> | 0 | TargetCenter | CasterRoot | TargetCenter | CasterRoot | `attach_column+on_target_column+on_target_effective+generator_anchor+catalog_attach` |
| 348 | CastingAction | `at_fatal_strike_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 348 | CastingAction | `at_fatal_strike_cs` | 0 | 2 | 2 | <empty> | 0 | WeaponSocket | WeaponSocket | WeaponSocket | WeaponSocket | `on_target_column` |
| 353 | CastingAction | `at_shield_slam_ca` | 0 | 3 | 3 | <empty> | 0 | LeftWeaponSocket | LeftWeaponSocket | LeftWeaponSocket | LeftWeaponSocket | `on_target_column` |
| 353 | ShotAction | `at_shield_stun_cs` | 0 | 3 | 3 | <empty> | 0 | TargetCenter | LeftWeaponSocket | LeftWeaponSocket | LeftWeaponSocket | `anchor_shift_on_target` |
| 358 | CastingAction | `at_bluff_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 358 | ShotAction | `at_bluff_cs` | 0 | 9 | 9 | <empty> | 0 | TargetCenter | CasterTrail | CasterTrail | CasterTrail | `anchor_shift_on_target` |
| 361 | CastingAction | `at_shock_blast_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 361 | ShotAction | `at_shock_blast_ra` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 363 | CastingAction | `ph_song_of_meditation_ta` | 1 | 9 | 9 | <empty> | 0 | CasterCenter | CasterCenter | CasterCenter | CasterCenter | `on_target_column` |
| 367 | CastingAction | `ph_dance_of_medusa_ta` | 1 | 9 | 9 | <empty> | 0 | CasterCenter | CasterCenter | CasterCenter | CasterCenter | `on_target_column` |
| 368 | CastingAction | `mo_vengence_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 368 | ShotAction | `mo_vengence_ra` | 0 | 9 | 9 | <empty> | 0 | TargetCenter | TargetTrail | TargetTrail | TargetTrail | `anchor_shift_on_target` |
| 395 | CastingAction | `su_empower_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 396 | CastingAction | `mo_dash_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 401 | CastingAction | `at_fatal_strike_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 401 | CastingAction | `at_sting_ca` | 0 | 2 | 2 | <empty> | 0 | WeaponSocket | WeaponSocket | WeaponSocket | WeaponSocket | `on_target_column` |
| 401 | CastingAction | `at_sting_cs` | 0 | 2 | 2 | <empty> | 0 | WeaponSocket | WeaponSocket | WeaponSocket | WeaponSocket | `on_target_column` |
| 426 | CastingAction | `s_u806_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 426 | CastingAction | `s_u806_cs` | 0 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 427 | CastingAction | `s_u806_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 427 | ChannelingAction | `s_u806_channeling_mesh` | 0 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 442 | CastingAction | `s_u804_a_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 442 | ShotAction | `s_u804_a_ta` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 443 | CastingAction | `s_u804_a_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 454 | CastingAction | `s_u807_fighter_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 454 | ShotAction | `s_u807_ta` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 831 | CastingAction | `e_u831_b` | 0 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 831 | CastingAction | `e_u831_b` | 0.1 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 831 | CastingAction | `e_u831_b` | 0.2 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 831 | CastingAction | `e_u831_b` | 0.3 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 831 | CastingAction | `e_u831_b` | 0.4 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 831 | CastingAction | `e_u831_b` | 0.6 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 832 | CastingAction | `e_u832` | 0 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 832 | CastingAction | `e_u832_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1007 | CastingAction | `sa_mass_frenzy_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1007 | ShotAction | `sa_mass_frenzy_cs` | 0 | 9 | 9 | <empty> | 0 | TargetCenter | CasterTrail | CasterTrail | CasterTrail | `anchor_shift_on_target` |
| 1010 | CastingAction | `sa_mass_frenzy_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1011 | CastingAction | `wh_heal_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1012 | CastingAction | `wh_heal_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1013 | CastingAction | `wh_sec_heal_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1016 | CastingAction | `wh_heal_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1018 | CastingAction | `wh_sec_heal_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1028 | CastingAction | `wh_sec_heal_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1031 | CastingAction | `wh_sec_heal_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1035 | CastingAction | `wh_heal_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1036 | CastingAction | `wh_heal_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1040 | CastingAction | `wh_heal_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1043 | CastingAction | `wh_heal_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1044 | CastingAction | `wh_heal_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1045 | CastingAction | `wh_heal_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1048 | CastingAction | `wh_heal_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1049 | CastingAction | `su_empower_third_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1056 | CastingAction | `su_empower_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1058 | CastingAction | `su_empower_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1059 | CastingAction | `su_empower_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1062 | CastingAction | `bl_berserker_spirit_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1068 | CastingAction | `su_empower_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1069 | CastingAction | `su_empower_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1077 | CastingAction | `su_empower_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1078 | CastingAction | `su_empower_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1085 | CastingAction | `su_empower_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1086 | CastingAction | `su_empower_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1087 | CastingAction | `sp_agility_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1111 | CastingAction | `su_summon_a_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1157 | CastingAction | `bl_body_to_mind_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1159 | CastingAction | `bl_berserker_spirit_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1159 | ShotAction | `el_flame_strike_fl` | 0 | <empty> | 0 | <empty> | 0 | TargetCenter | CasterRoot | TargetCenter | CasterRoot | `attach_column+on_target_column+on_target_effective+generator_anchor+catalog_attach` |
| 1167 | CastingAction | `bl_berserker_spirit_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1167 | ShotAction | `bl_poison_cloud_ta` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 1168 | CastingAction | `bl_berserker_spirit_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1171 | CastingAction | `el_flame_strike_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1171 | ShotAction | `el_flame_strike_ra` | 0 | <empty> | 0 | <empty> | 0 | TargetCenter | CasterRoot | TargetCenter | CasterRoot | `attach_column+on_target_column+on_target_effective+generator_anchor+catalog_attach` |
| 1171 | ShotAction | `el_flame_strike_ta` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 1172 | CastingAction | `el_aura_burn_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1175 | CastingAction | `el_aqua_swirl_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1175 | CastingAction | `el_aqua_swirl_pr` | 0 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 1175 | ExplosionAction | `el_aqua_swirl_ta` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 1175 | ShotAction | `el_aqua_swirl_fl` | 0 | <empty> | 0 | <empty> | 0 | TargetCenter | CasterRoot | TargetCenter | CasterRoot | `attach_column+on_target_column+on_target_effective+generator_anchor+catalog_attach` |
| 1175 | ShotAction | `el_aqua_swirl_pt` | 0 | 9 | 9 | <empty> | 0 | TargetCenter | TargetTrail | TargetTrail | TargetTrail | `anchor_shift_on_target` |
| 1177 | CastingAction | `el_wind_strike_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1177 | CastingAction | `el_wind_strike_pr` | 0 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 1177 | ShotAction | `el_wind_strike_fl` | 0 | <empty> | 0 | <empty> | 0 | TargetCenter | CasterRoot | TargetCenter | CasterRoot | `attach_column+on_target_column+on_target_effective+generator_anchor+catalog_attach` |
| 1178 | CastingAction | `el_twister_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1178 | CastingAction | `el_twister_pr` | 0 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 1178 | ShotAction | `el_twister_fl` | 0 | <empty> | 0 | <empty> | 0 | TargetCenter | CasterRoot | TargetCenter | CasterRoot | `attach_column+on_target_column+on_target_effective+generator_anchor+catalog_attach` |
| 1181 | CastingAction | `el_flame_strike_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1181 | CastingAction | `el_flame_strike_pr` | 0 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 1181 | ExplosionAction | `el_flame_strike_ra` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 1181 | ShotAction | `el_flame_strike_fl` | 0 | <empty> | 0 | <empty> | 0 | TargetCenter | CasterRoot | TargetCenter | CasterRoot | `attach_column+on_target_column+on_target_effective+generator_anchor+catalog_attach` |
| 1184 | CastingAction | `el_ice_bolt_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1201 | CastingAction | `sp_agility_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1206 | CastingAction | `m_u009_a` | 0 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 1217 | CastingAction | `wh_sec_heal_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1218 | CastingAction | `wh_sec_heal_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1220 | CastingAction | `el_flame_strike_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1220 | CastingAction | `el_flame_strike_pr` | 0 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 1220 | ShotAction | `el_flame_strike_fl` | 0 | <empty> | 0 | <empty> | 0 | TargetCenter | CasterRoot | TargetCenter | CasterRoot | `attach_column+on_target_column+on_target_effective+generator_anchor+catalog_attach` |
| 1230 | CastingAction | `el_prominence_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1230 | ShotAction | `el_prominence_cs` | 0 | 9 | 9 | <empty> | 0 | TargetCenter | CasterTrail | CasterTrail | CasterTrail | `anchor_shift_on_target` |
| 1230 | ShotAction | `el_prominence_fl` | 0 | <empty> | 0 | <empty> | 0 | TargetCenter | CasterRoot | TargetCenter | CasterRoot | `attach_column+on_target_column+on_target_effective+generator_anchor+catalog_attach` |
| 1231 | CastingAction | `el_aura_burn_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1231 | ShotAction | `el_aura_flare_ta` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 1233 | CastingAction | `sp_decay_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1235 | CastingAction | `el_hydro_blast_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1237 | CastingAction | `el_ice_dagger_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1237 | CastingAction | `el_ice_dagger_pr` | 0 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 1237 | ExplosionAction | `el_ice_dagger_ta` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 1237 | ShotAction | `el_ice_dagger_fl` | 0 | <empty> | 0 | <empty> | 0 | TargetCenter | CasterRoot | TargetCenter | CasterRoot | `attach_column+on_target_column+on_target_effective+generator_anchor+catalog_attach` |
| 1239 | CastingAction | `el_hurricane_pr` | 0 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 1239 | CastingAction | `el_twister_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1239 | ShotAction | `el_hurricane_fl` | 0 | <empty> | 0 | <empty> | 0 | TargetCenter | CasterRoot | TargetCenter | CasterRoot | `attach_column+on_target_column+on_target_effective+generator_anchor+catalog_attach` |
| 1240 | CastingAction | `su_empower_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1242 | CastingAction | `su_empower_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1264 | CastingAction | `el_aura_burn_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1286 | CastingAction | `el_aqua_swirl_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1288 | CastingAction | `el_aura_burn_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1288 | ShotAction | `el_aura_flare_ta` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 1296 | CastingAction | `el_flame_strike_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1296 | ShotAction | `el_eruption_cs` | 0 | 9 | 9 | <empty> | 0 | TargetCenter | CasterTrail | CasterTrail | CasterTrail | `anchor_shift_on_target` |
| 1296 | ShotAction | `el_eruption_ra` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 1296 | ShotAction | `el_eruption_ta` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 1335 | CastingAction | `wh_heal_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1356 | CastingAction | `sp_prophecy_of_fire_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1391 | CastingAction | `sa_mass_frenzy_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1391 | CastingAction | `sa_mass_frenzy_cs` | 0 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 1414 | CastingAction | `sa_mass_frenzy_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1419 | CastingAction | `s_u807_mage_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 1419 | ShotAction | `s_u807_fl` | 0 | <empty> | 0 | <empty> | 0 | TargetCenter | CasterRoot | TargetCenter | CasterRoot | `attach_column+on_target_column+on_target_effective+generator_anchor+catalog_attach` |
| 1425 | CastingAction | `s_u807_mage_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 2013 | CastingAction | `it_scroll_of_escape_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 2013 | ShotAction | `it_scroll_of_escape_ta` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 2168 | CastingAction | `su_empower_ca` | 0 | <empty> | 0 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `attach_documentation_only` |
| 3626 | CastingAction | `s_u805_ca_third` | 0 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 3626 | ChannelingAction | `s_u805_channeling_mesh` | 0 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 3630 | CastingAction | `at_shock_blast_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 3630 | ShotAction | `at_shock_blast_ra` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 3632 | CastingAction | `su_summon_a_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 4032 | CastingAction | `py_npc_strike_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 4101 | CastingAction | `at_fatal_strike_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 4101 | ShotAction | `at_fatal_strike_ta` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 4101 | ShotAction | `at_fatal_strike_ta` | 0.1 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 4143 | CastingAction | `el_flame_strike_ra` | 0.2 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 4143 | CastingAction | `el_flame_strike_ta` | 0.1 | 9 | 9 | <empty> | 0 | CasterCenter | CasterCenter | CasterCenter | CasterCenter | `on_target_column` |
| 4168 | CastingAction | `at_fatal_strike_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 4172 | CastingAction | `s_u804_a_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 4172 | ShotAction | `s_u804_a_ta` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 4204 | CastingAction | `el_ice_dagger_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 4204 | CastingAction | `el_ice_dagger_pr` | 0 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 4204 | ExplosionAction | `el_ice_dagger_ta` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 4204 | ShotAction | `el_ice_dagger_fl` | 0 | 9 | 9 | <empty> | 0 | TargetCenter | TargetTrail | TargetTrail | TargetTrail | `anchor_shift_on_target` |
| 4210 | CastingAction | `sa_mass_frenzy_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 4210 | ShotAction | `sa_mass_frenzy_cs` | 0 | 9 | 9 | <empty> | 0 | TargetCenter | CasterTrail | CasterTrail | CasterTrail | `anchor_shift_on_target` |
| 4236 | CastingAction | `el_hurricane_pr` | 0 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 4236 | CastingAction | `el_twister_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 4236 | ShotAction | `el_hurricane_fl` | 0 | <empty> | 0 | <empty> | 0 | TargetCenter | CasterRoot | TargetCenter | CasterRoot | `attach_column+on_target_column+on_target_effective+generator_anchor+catalog_attach` |
| 4289 | ExplosionAction | `el_flame_strike_ra` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 4289 | ExplosionAction | `mu_wyvern_breath_ta` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 4289 | ShotAction | `mu_wyvern_breath_fl` | 0 | <empty> | 0 | <empty> | 0 | TargetCenter | CasterRoot | TargetCenter | CasterRoot | `attach_column+on_target_column+on_target_effective+generator_anchor+catalog_attach` |
| 4316 | CastingAction | `mu_lilim_drain_boss_ca` | 0 | 3 | 3 | <empty> | 0 | LeftWeaponSocket | LeftWeaponSocket | LeftWeaponSocket | LeftWeaponSocket | `on_target_column` |
| 4316 | CastingAction | `mu_lilim_drain_boss_cs` | 0 | 2 | 2 | <empty> | 0 | WeaponSocket | WeaponSocket | WeaponSocket | WeaponSocket | `on_target_column` |
| 4316 | ShotAction | `mu_lilim_drain_boss_ta` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 4319 | CastingAction | `pm_lightening_strike_ta` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 4358 | CastingAction | `su_guidance_ta` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 4383 | CastingAction | `wh_recharge_ta` | 10 | 9 | 9 | <empty> | 0 | CasterCenter | CasterCenter | CasterCenter | CasterCenter | `on_target_column` |
| 4478 | CastingAction | `el_aqua_swirl_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 4478 | ShotAction | `ra_ice_fairy_ta` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 4482 | CastingAction | `ra_ice_fairy_ta` | 0 | <empty> | 0 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `attach_documentation_only` |
| 4515 | CastingAction | `bl_curse_poison_ta` | 0 | 9 | 9 | <empty> | 0 | CasterCenter | CasterCenter | CasterCenter | CasterCenter | `on_target_column` |
| 4549 | CastingAction | `bl_berserker_spirit_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 4562 | CastingAction | `el_flame_strike_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 4562 | ShotAction | `el_eruption_cs` | 0 | 9 | 9 | <empty> | 0 | TargetCenter | CasterTrail | CasterTrail | CasterTrail | `anchor_shift_on_target` |
| 4568 | CastingAction | `el_flame_strike_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 4568 | ShotAction | `el_eruption_cs` | 0 | 9 | 9 | <empty> | 0 | TargetCenter | CasterTrail | CasterTrail | CasterTrail | `anchor_shift_on_target` |
| 4568 | ShotAction | `el_eruption_ta` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 4568 | ShotAction | `el_flame_strike_ra` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 4573 | CastingAction | `at_fatal_strike_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 4573 | ShotAction | `at_sonic_blast_fl` | 0 | <empty> | 0 | <empty> | 0 | TargetCenter | CasterRoot | TargetCenter | CasterRoot | `attach_column+on_target_column+on_target_effective+generator_anchor+catalog_attach` |
| 4579 | CastingAction | `at_fatal_strike_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 4606 | CastingAction | `bl_berserker_spirit_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 4607 | CastingAction | `el_flame_strike_ca` | 0 | 7 | 7 | <empty> | 0 | NamedBone | NamedBone | CasterCenter | CasterCenter | `on_target_column` |
| 4607 | CastingAction | `el_flame_strike_pr` | 0 | 7 | 7 | <empty> | 0 | NamedBone | NamedBone | CasterCenter | CasterCenter | `on_target_column` |
| 4607 | ShotAction | `el_flame_strike_fl` | 0 | <empty> | 0 | <empty> | 0 | TargetCenter | CasterRoot | TargetCenter | CasterRoot | `attach_column+on_target_column+on_target_effective+generator_anchor+catalog_attach` |
| 4616 | CastingAction | `wh_recharge_ta` | 360 | 9 | 9 | <empty> | 0 | CasterCenter | CasterCenter | CasterCenter | CasterCenter | `on_target_column` |
| 4628 | CastingAction | `etc_strider_breath` | 0 | 7 | 7 | <empty> | 0 | NamedBone | NamedBone | CasterCenter | CasterCenter | `on_target_column` |
| 4628 | CastingAction | `wh_recharge_ta` | 0 | 9 | 9 | <empty> | 0 | CasterCenter | CasterCenter | CasterCenter | CasterCenter | `on_target_column` |
| 4641 | CastingAction | `at_shock_blast_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 4649 | CastingAction | `bl_poison_cloud_ta` | 0 | 9 | 9 | <empty> | 0 | CasterCenter | CasterCenter | CasterCenter | CasterCenter | `on_target_column` |
| 4683 | CastingAction | `mb_valakas_breath_low_fl` | 1.9 | 7 | 7 | <empty> | 0 | NamedBone | NamedBone | CasterCenter | CasterCenter | `on_target_column` |
| 4683 | CastingAction | `mb_valakas_breath_low_fo` | 2.1 | 7 | 7 | <empty> | 0 | NamedBone | NamedBone | CasterCenter | CasterCenter | `on_target_column` |
| 4684 | CastingAction | `mb_valakas_breath_high_fl` | 2 | 7 | 7 | <empty> | 0 | NamedBone | NamedBone | CasterCenter | CasterCenter | `on_target_column` |
| 4685 | CastingAction | `mb_valakas_tail_ca` | 2.7 | <empty> | 0 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `attach_documentation_only` |
| 4688 | CastingAction | `mb_valakas_lash_ca` | 3 | <empty> | 0 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `attach_documentation_only` |
| 4706 | CastingAction | `bl_berserker_spirit_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 4707 | CastingAction | `wh_heal_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 4708 | CastingAction | `at_shock_blast_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 4710 | CastingAction | `at_stun_attack_ca` | 0 | 8 | 8 | <empty> | 0 | NamedBone | NamedBone | CasterCenter | CasterCenter | `on_target_column` |
| 4710 | ShotAction | `at_shield_stun_cs` | 0 | 8 | 8 | <empty> | 0 | TargetCenter | NamedBone | TargetCenter | CasterCenter | `anchor_shift_on_target` |
| 4737 | CastingAction | `at_shock_blast_ca` | 0 | <empty> | 0 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `attach_documentation_only` |
| 4737 | ShotAction | `at_fatal_strike_ta` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 4737 | ShotAction | `at_fatal_strike_ta` | 0.1 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 5004 | CastingAction | `mb_frintessa_portal_a` | 0 | <empty> | 0 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `attach_documentation_only` |
| 5004 | ShotAction | `mb_frintessa_portal_b` | 0 | <empty> | 0 | <empty> | 0 | TargetCenter | CasterRoot | TargetCenter | CasterRoot | `attach_column+on_target_column+on_target_effective+generator_anchor+catalog_attach` |
| 5008 | CastingAction | `mo_vengence_ra` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 5009 | CastingAction | `mp_super_strike_a_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 5009 | CastingAction | `mp_super_strike_a_cs` | 0 | 7 | 7 | <empty> | 0 | NamedBone | NamedBone | CasterCenter | CasterCenter | `on_target_column` |
| 5010 | CastingAction | `mp_super_strike_a_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 5010 | ShotAction | `el_flame_strike_ra` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 5011 | CastingAction | `rm_self_blaster_ca` | 0 | 7 | 7 | <empty> | 0 | NamedBone | NamedBone | CasterCenter | CasterCenter | `on_target_column` |
| 5011 | ShotAction | `rm_self_blaster_ra` | 0 | 9 | 9 | <empty> | 0 | TargetCenter | TargetTrail | TargetTrail | TargetTrail | `anchor_shift_on_target` |
| 5012 | CastingAction | `mb_frintessa_ghost_drain` | 1 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 5016 | ShotAction | `mb_frintessa_trance_a_ra` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 5081 | CastingAction | `s_u804_c_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 5081 | ShotAction | `p_u004_a` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 5082 | CastingAction | `s_u804_c_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 5082 | ShotAction | `s_u804_a_ta` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 5083 | CastingAction | `s_u804_c_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 5083 | ShotAction | `at_shield_stun_ta` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 5086 | CastingAction | `bl_berserker_spirit_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 5086 | ShotAction | `bl_poison_cloud_ta` | 0 | <empty> | 0 | <empty> | 0 | TargetCenter | CasterRoot | TargetCenter | CasterRoot | `attach_column+on_target_column+on_target_effective+generator_anchor+catalog_attach` |
| 5093 | CastingAction | `e_u828_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 5093 | ShotAction | `e_u828_conestone_ta` | 0.2 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 5093 | ShotAction | `e_u828_conestone_ta` | 0.4 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 5093 | ShotAction | `e_u828_ta` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 5094 | CastingAction | `at_shock_blast_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 5094 | CastingAction | `e_u528_ta_bigsize_b` | 0 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 5095 | CastingAction | `e_u829_ca_a` | 0 | 7 | 7 | <empty> | 0 | NamedBone | NamedBone | CasterCenter | CasterCenter | `on_target_column` |
| 5096 | CastingAction | `s_u804_c_ca` | 0 | <empty> | 0 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `attach_documentation_only` |
| 5096 | ShotAction | `e_u829_ta` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 5097 | CastingAction | `at_shock_blast_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 5097 | CastingAction | `el_flame_strike_ta` | 0 | 9 | 9 | <empty> | 0 | CasterCenter | CasterCenter | CasterCenter | CasterCenter | `on_target_column` |
| 5097 | CastingAction | `rm_self_blaster_ra` | 0 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 5117 | CastingAction | `e_u832_new_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 5117 | ShotAction | `e_u832_ca` | 0 | 9 | 9 | <empty> | 0 | TargetCenter | TargetTrail | TargetTrail | TargetTrail | `anchor_shift_on_target` |
| 5118 | CastingAction | `e_u831_b` | 0 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 5118 | CastingAction | `e_u831_b` | 0.1 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 5118 | CastingAction | `e_u831_b` | 0.2 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 5118 | CastingAction | `e_u831_b` | 0.2 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 5118 | CastingAction | `e_u831_b` | 0.2 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 5118 | CastingAction | `e_u831_b` | 0.3 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 5118 | CastingAction | `e_u831_b` | 0.3 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 5118 | CastingAction | `e_u831_b` | 0.4 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 5118 | CastingAction | `e_u831_b` | 0.4 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 5118 | CastingAction | `e_u831_b` | 0.6 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 5118 | CastingAction | `e_u831_b` | 0.6 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 5118 | CastingAction | `e_u831_b` | 0.7 | 9 | 9 | <empty> | 0 | CasterTrail | CasterTrail | CasterTrail | CasterTrail | `on_target_column` |
| 5118 | CastingAction | `e_u832_new_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 5122 | CastingAction | `e_u832_new_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 5122 | ShotAction | `at_shield_stun_ta` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 5131 | CastingAction | `s_u804_a_ta` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |
| 5142 | CastingAction | `bl_berserker_spirit_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 5143 | CastingAction | `e_u832_new_ca` | 0 | 9 | 9 | <empty> | 0 | CasterRoot | CasterRoot | CasterRoot | CasterRoot | `on_target_column` |
| 5143 | ShotAction | `s_u804_a_ta` | 0 | <empty> | 0 | 1 | 1 | TargetCenter | TargetCenter | TargetCenter | TargetCenter | `attach_documentation_only` |

## Retail placement groups missing from launch table (7)

| skill_id | phase | effect_class |
|---:|---|---|
| 1012 | CastingAction | `wh_sec_heal_ca` |
| 4641 | CastingAction | `mp_super_strike_a_ca` |
| 4641 | CastingAction | `mp_super_strike_a_co` |
| 4641 | CastingAction | `mp_super_strike_a_cs` |
| 4641 | CastingAction | `mp_super_strike_b_ca` |
| 4641 | ShotAction | `mp_super_strike_a_ta` |
| 4641 | ShotAction | `mp_super_strike_b_ta` |

## Placement LocateEffect rows with empty `effect_class` (not launch keys)

These are the two skills that explain “9 missing” retail **actions** vs **7** missing launch **groups**:

| skill_id | launch phase | placement phase | action_index |
|---:|---|---|---:|
| 832 | CastingAction | casting | 2 |
| 4548 | CastingAction | casting | 0 |

## Multi-row launch groups (one triple, many placement actions)

Runtime reads every row from `skill-effect-placement.txt` (offsets/delays differ). Generator `skill-effects.tsv` keeps one launch row per placement row, zipped by `spawn_delay`.

| skill_id | phase | effect | launch_row_count |
|---:|---|---:|---:|
| 831 | CastingAction | `e_u831_b` | 6 |
| 1288 | ShotAction | `el_aura_flare_ta` | 2 |
| 2033 | CastingAction | `it_soul_shot_d_ca` | 2 |
| 4101 | ShotAction | `at_fatal_strike_ta` | 2 |
| 4548 | ShotAction | `wh_recharge_ta` | 3 |
| 4549 | ShotAction | `bl_poison_cloud_ta` | 3 |
| 4737 | ShotAction | `at_fatal_strike_ta` | 2 |
| 5093 | ShotAction | `e_u828_conestone_ta` | 2 |
| 5118 | CastingAction | `e_u831_b` | 12 |

## Extra launch groups not in placement TSV

- **1** H5-only / manual documented launch groups
- **179** Interlude server skill ids **without** a matching `skill.usk` placement row (still Interlude C6 skills; generator legacy launch data)

### H5 / manual documented groups

| skill_id | phase | effect_class |
|---:|---|---|
| 1395 | CastingAction | `e_u031_a` |

### Interlude skills without placement row (sample)

| skill_id | phase | effect_class |
|---:|---|---|
| 1 | CastingAction | `at_fatal_strike_ca` |
| 1 | CastingAction | `s_u010_b` |
| 2 | CastingAction | `m_u018_a` |
| 2 | ExplosionAction | `at_fatal_strike_ta` |
| 2 | ExplosionAction | `m_u018_b` |
| 2 | ShotAction | `m_u018_b` |
| 4 | CastingAction | `mo_dash_ta` |
| 5 | CastingAction | `at_fatal_strike_ca` |
| 5 | CastingAction | `s_u010_b` |
| 5 | ShotAction | `s_u015_b` |
| 7 | CastingAction | `at_fatal_strike_ca` |
| 7 | ExplosionAction | `at_sonic_blast_ta` |
| 7 | ExplosionAction | `m_u006_d` |
| 7 | ShotAction | `at_sonic_blast_fl` |
| 8 | CastingAction | `mo_focus_sonic_ta` |
| 9 | CastingAction | `s_u010_a` |
| 9 | ShotAction | `el_flame_strike_ra` |
| 9 | ShotAction | `el_flame_strike_ta` |
| 16 | CastingAction | `RibbonSet` |
| 16 | CastingAction | `s_u001_a` |
| 16 | ShotAction | `s_u001_b` |
| 19 | CastingAction | `at_fatal_strike_ca` |
| 19 | CastingAction | `s_u003_a` |
| 19 | ExplosionAction | `p_u004_a` |
| 19 | ShotAction | `s_u003_b` |
| 19 | ShotAction | `s_u003_d` |
| 24 | CastingAction | `s_u003_a` |
| 24 | ExplosionAction | `m_u006_d` |
| 24 | ExplosionAction | `m_u006_e` |
| 24 | ShotAction | `s_u003_b` |
| 24 | ShotAction | `s_u003_d` |
| 29 | CastingAction | `s_u006_a` |
| 29 | ShotAction | `s_u006_b` |
| 30 | CastingAction | `s_u010_a` |
| 30 | CastingAction | `s_u010_b` |
| 30 | ShotAction | `p_u004_a` |
| 35 | CastingAction | `at_fatal_strike_ca` |
| 35 | ExplosionAction | `m_u006_d` |
| 35 | ExplosionAction | `m_u006_e` |
| 35 | ShotAction | `m_u000_c` |
| … | | (139 more) |

