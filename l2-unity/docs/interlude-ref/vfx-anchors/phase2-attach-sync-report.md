# Phase 2 attach sync report (#3569)

Single mechanism: `skill-effects.tsv` is synced from `skill-effect-placement.tsv` by `build_vfx_anchor_catalog.py` (no runtime overlay, no duplicate StreamingAssets index).
Runtime skill playback reads full placement via `skill-effect-placement.txt` in SkillVisualCatalog.

## Attach_on TSV sync (generator resolved spawn attachment)

Prefab rebake required: **Yes for 19 row(s)** where resolved generator spawn attachment changes (mostly ShotAction `_fl` rows gaining explicit `attach_on=0` with `on_target=0`). **No for 57 row(s)** where only the TSV documents retail `attach_on` without changing resolved attachment.

| skill_id | phase | effect | launch attach before | launch attach after | generator anchor before | generator anchor after |
|---:|---|---|---:|---:|---|---|
| 81 | ShotAction | `el_flame_strike_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 92 | ShotAction | `at_shield_stun_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 116 | ShotAction | `ph_howl_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 190 | ShotAction | `at_fatal_strike_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 223 | ShotAction | `at_sting_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 260 | ShotAction | `at_stun_attack_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 263 | ShotAction | `at_fatal_strike_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 279 | ShotAction | `pm_lightening_strike_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 344 | ShotAction | `at_mortal_blow_cs` | <empty> | 0 | TargetCenter | CasterRoot |
| 345 | ShotAction | `at_sonic_rage_fl` | <empty> | 0 | TargetCenter | CasterRoot |
| 346 | ShotAction | `oa_force_rage_fl` | <empty> | 0 | TargetCenter | CasterRoot |
| 361 | ShotAction | `at_shock_blast_ra` | <empty> | 0 | TargetCenter | TargetCenter |
| 442 | ShotAction | `s_u804_a_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 454 | ShotAction | `s_u807_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 1159 | ShotAction | `el_flame_strike_fl` | <empty> | 0 | TargetCenter | CasterRoot |
| 1167 | ShotAction | `bl_poison_cloud_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 1171 | ShotAction | `el_flame_strike_ra` | <empty> | 0 | TargetCenter | CasterRoot |
| 1171 | ShotAction | `el_flame_strike_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 1175 | ExplosionAction | `el_aqua_swirl_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 1175 | ShotAction | `el_aqua_swirl_fl` | <empty> | 0 | TargetCenter | CasterRoot |
| 1177 | ShotAction | `el_wind_strike_fl` | <empty> | 0 | TargetCenter | CasterRoot |
| 1178 | ShotAction | `el_twister_fl` | <empty> | 0 | TargetCenter | CasterRoot |
| 1181 | ExplosionAction | `el_flame_strike_ra` | <empty> | 0 | TargetCenter | TargetCenter |
| 1181 | ShotAction | `el_flame_strike_fl` | <empty> | 0 | TargetCenter | CasterRoot |
| 1220 | ShotAction | `el_flame_strike_fl` | <empty> | 0 | TargetCenter | CasterRoot |
| 1230 | ShotAction | `el_prominence_fl` | <empty> | 0 | TargetCenter | CasterRoot |
| 1231 | ShotAction | `el_aura_flare_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 1237 | ExplosionAction | `el_ice_dagger_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 1237 | ShotAction | `el_ice_dagger_fl` | <empty> | 0 | TargetCenter | CasterRoot |
| 1239 | ShotAction | `el_hurricane_fl` | <empty> | 0 | TargetCenter | CasterRoot |
| 1288 | ShotAction | `el_aura_flare_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 1296 | ShotAction | `el_eruption_ra` | <empty> | 0 | TargetCenter | TargetCenter |
| 1296 | ShotAction | `el_eruption_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 1419 | ShotAction | `s_u807_fl` | <empty> | 0 | TargetCenter | CasterRoot |
| 2013 | ShotAction | `it_scroll_of_escape_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 2168 | CastingAction | `su_empower_ca` | <empty> | 0 | CasterRoot | CasterRoot |
| 3630 | ShotAction | `at_shock_blast_ra` | <empty> | 0 | TargetCenter | TargetCenter |
| 4101 | ShotAction | `at_fatal_strike_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 4101 | ShotAction | `at_fatal_strike_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 4172 | ShotAction | `s_u804_a_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 4204 | ExplosionAction | `el_ice_dagger_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 4236 | ShotAction | `el_hurricane_fl` | <empty> | 0 | TargetCenter | CasterRoot |
| 4289 | ExplosionAction | `el_flame_strike_ra` | <empty> | 0 | TargetCenter | TargetCenter |
| 4289 | ExplosionAction | `mu_wyvern_breath_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 4289 | ShotAction | `mu_wyvern_breath_fl` | <empty> | 0 | TargetCenter | CasterRoot |
| 4316 | ShotAction | `mu_lilim_drain_boss_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 4319 | CastingAction | `pm_lightening_strike_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 4358 | CastingAction | `su_guidance_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 4478 | ShotAction | `ra_ice_fairy_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 4482 | CastingAction | `ra_ice_fairy_ta` | <empty> | 0 | CasterRoot | CasterRoot |
| 4568 | ShotAction | `el_eruption_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 4568 | ShotAction | `el_flame_strike_ra` | <empty> | 0 | TargetCenter | TargetCenter |
| 4573 | ShotAction | `at_sonic_blast_fl` | <empty> | 0 | TargetCenter | CasterRoot |
| 4607 | ShotAction | `el_flame_strike_fl` | <empty> | 0 | TargetCenter | CasterRoot |
| 4685 | CastingAction | `mb_valakas_tail_ca` | <empty> | 0 | CasterRoot | CasterRoot |
| 4688 | CastingAction | `mb_valakas_lash_ca` | <empty> | 0 | CasterRoot | CasterRoot |
| 4737 | CastingAction | `at_shock_blast_ca` | <empty> | 0 | CasterRoot | CasterRoot |
| 4737 | ShotAction | `at_fatal_strike_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 4737 | ShotAction | `at_fatal_strike_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 5004 | CastingAction | `mb_frintessa_portal_a` | <empty> | 0 | CasterRoot | CasterRoot |
| 5004 | ShotAction | `mb_frintessa_portal_b` | <empty> | 0 | TargetCenter | CasterRoot |
| 5008 | CastingAction | `mo_vengence_ra` | <empty> | 0 | TargetCenter | TargetCenter |
| 5010 | ShotAction | `el_flame_strike_ra` | <empty> | 0 | TargetCenter | TargetCenter |
| 5016 | ShotAction | `mb_frintessa_trance_a_ra` | <empty> | 0 | TargetCenter | TargetCenter |
| 5081 | ShotAction | `p_u004_a` | <empty> | 0 | TargetCenter | TargetCenter |
| 5082 | ShotAction | `s_u804_a_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 5083 | ShotAction | `at_shield_stun_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 5086 | ShotAction | `bl_poison_cloud_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 5093 | ShotAction | `e_u828_conestone_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 5093 | ShotAction | `e_u828_conestone_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 5093 | ShotAction | `e_u828_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 5096 | CastingAction | `s_u804_c_ca` | <empty> | 0 | CasterRoot | CasterRoot |
| 5096 | ShotAction | `e_u829_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 5122 | ShotAction | `at_shield_stun_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 5131 | CastingAction | `s_u804_a_ta` | <empty> | 0 | TargetCenter | TargetCenter |
| 5143 | ShotAction | `s_u804_a_ta` | <empty> | 0 | TargetCenter | TargetCenter |

Total explicit attach sync rows: **76**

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

## Extra launch rows not in Interlude placement

- **1** rows documented as H5-only / manual append
- **179** other legacy launch rows (non–Interlude C6)

### H5 / manual documented rows (sample)

| skill_id | phase | effect_class |
|---:|---|---|
| 1395 | CastingAction | `e_u031_a` |

### Other extra launch rows (sample)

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

