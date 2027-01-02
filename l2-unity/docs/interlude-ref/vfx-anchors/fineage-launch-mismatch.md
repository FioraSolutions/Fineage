# Fineage vs Interlude placement mismatch summary

Authoritative serialized source: `skills/skill-effect-placement.tsv` (lossless skill.usk dump; not offset math).
Compared target: `Assets/Editor/L2EffectGenerator/Data/skill-effects.tsv` (generator launch table).

## Counts

- Placement action rows (unique keys skill+phase+effect): **490**
- Launch table rows: **661**
- Placement keys missing from launch table: **9**
- Launch keys not in placement (H5/manual/legacy): **180**
- Attach enum mismatches: **0**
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

(none)

### Fields present in placement but absent from launch TSV

The launch table has no columns for `offset_*`, `b_relative_to_cylinder`, `flying_time`,
`draw_scale`, projectile `Speed`/`AccSpeed`, or actor rotation defaults — runtime must read
`skill-effect-placement.txt` / JSON for those.

