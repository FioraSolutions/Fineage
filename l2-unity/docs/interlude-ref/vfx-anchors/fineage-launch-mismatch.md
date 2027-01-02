# Fineage vs Interlude placement mismatch summary

Authoritative serialized source: `skills/skill-effect-placement.tsv` (lossless skill.usk dump; not offset math).
Compared target: `Assets/Editor/L2EffectGenerator/Data/skill-effects.tsv` (generator launch table).

## Counts

- Placement action rows (unique keys skill+phase+effect): **490**
- Launch table rows: **661**
- Placement keys missing from launch table: **9**
- Launch keys not in placement (H5/manual/legacy): **180**
- Attach enum mismatches: **72**
- Bone mismatches: **0**
- on_target mismatches: **0**

## Categories

### Missing from launch table (skill.usk data not in generator TSV)

| skill_id | phase | effect |
|---:|---|---|
| 832 | CastingAction | `` |
| 1012 | CastingAction | `wh_sec_heal_ca` |
| 4548 | CastingAction | `` |
| 4641 | CastingAction | `mp_super_strike_a_ca` |
| 4641 | CastingAction | `mp_super_strike_a_co` |
| 4641 | CastingAction | `mp_super_strike_a_cs` |
| 4641 | CastingAction | `mp_super_strike_b_ca` |
| 4641 | ShotAction | `mp_super_strike_a_ta` |
| 4641 | ShotAction | `mp_super_strike_b_ta` |

### Attach mismatches

| skill_id | phase | effect | placement attach_on_visual | launch attach_on |
|---:|---|---|---:|---:|
| 81 | ShotAction | `el_flame_strike_ta` | 0 |  |
| 92 | ShotAction | `at_shield_stun_ta` | 0 |  |
| 116 | ShotAction | `ph_howl_ta` | 0 |  |
| 190 | ShotAction | `at_fatal_strike_ta` | 0 |  |
| 223 | ShotAction | `at_sting_ta` | 0 |  |
| 260 | ShotAction | `at_stun_attack_ta` | 0 |  |
| 263 | ShotAction | `at_fatal_strike_ta` | 0 |  |
| 279 | ShotAction | `pm_lightening_strike_ta` | 0 |  |
| 344 | ShotAction | `at_mortal_blow_cs` | 0 |  |
| 345 | ShotAction | `at_sonic_rage_fl` | 0 |  |
| 346 | ShotAction | `oa_force_rage_fl` | 0 |  |
| 361 | ShotAction | `at_shock_blast_ra` | 0 |  |
| 442 | ShotAction | `s_u804_a_ta` | 0 |  |
| 454 | ShotAction | `s_u807_ta` | 0 |  |
| 1159 | ShotAction | `el_flame_strike_fl` | 0 |  |
| 1167 | ShotAction | `bl_poison_cloud_ta` | 0 |  |
| 1171 | ShotAction | `el_flame_strike_ra` | 0 |  |
| 1171 | ShotAction | `el_flame_strike_ta` | 0 |  |
| 1175 | ExplosionAction | `el_aqua_swirl_ta` | 0 |  |
| 1175 | ShotAction | `el_aqua_swirl_fl` | 0 |  |
| 1177 | ShotAction | `el_wind_strike_fl` | 0 |  |
| 1178 | ShotAction | `el_twister_fl` | 0 |  |
| 1181 | ExplosionAction | `el_flame_strike_ra` | 0 |  |
| 1181 | ShotAction | `el_flame_strike_fl` | 0 |  |
| 1220 | ShotAction | `el_flame_strike_fl` | 0 |  |
| 1230 | ShotAction | `el_prominence_fl` | 0 |  |
| 1231 | ShotAction | `el_aura_flare_ta` | 0 |  |
| 1237 | ExplosionAction | `el_ice_dagger_ta` | 0 |  |
| 1237 | ShotAction | `el_ice_dagger_fl` | 0 |  |
| 1239 | ShotAction | `el_hurricane_fl` | 0 |  |
| 1296 | ShotAction | `el_eruption_ra` | 0 |  |
| 1296 | ShotAction | `el_eruption_ta` | 0 |  |
| 1419 | ShotAction | `s_u807_fl` | 0 |  |
| 2013 | ShotAction | `it_scroll_of_escape_ta` | 0 |  |
| 2168 | CastingAction | `su_empower_ca` | 0 |  |
| 3630 | ShotAction | `at_shock_blast_ra` | 0 |  |
| 4101 | ShotAction | `at_fatal_strike_ta` | 0 |  |
| 4172 | ShotAction | `s_u804_a_ta` | 0 |  |
| 4204 | ExplosionAction | `el_ice_dagger_ta` | 0 |  |
| 4236 | ShotAction | `el_hurricane_fl` | 0 |  |
| 4289 | ExplosionAction | `el_flame_strike_ra` | 0 |  |
| 4289 | ExplosionAction | `mu_wyvern_breath_ta` | 0 |  |
| 4289 | ShotAction | `mu_wyvern_breath_fl` | 0 |  |
| 4316 | ShotAction | `mu_lilim_drain_boss_ta` | 0 |  |
| 4319 | CastingAction | `pm_lightening_strike_ta` | 0 |  |
| 4358 | CastingAction | `su_guidance_ta` | 0 |  |
| 4478 | ShotAction | `ra_ice_fairy_ta` | 0 |  |
| 4482 | CastingAction | `ra_ice_fairy_ta` | 0 |  |
| 4568 | ShotAction | `el_eruption_ta` | 0 |  |
| 4568 | ShotAction | `el_flame_strike_ra` | 0 |  |
| … | | | | (22 more) |

### Fields present in placement but absent from launch TSV

The launch table has no columns for `offset_*`, `b_relative_to_cylinder`, `flying_time`,
`draw_scale`, projectile `Speed`/`AccSpeed`, or actor rotation defaults — runtime must read
`skill-effect-placement.txt` / JSON for those.

