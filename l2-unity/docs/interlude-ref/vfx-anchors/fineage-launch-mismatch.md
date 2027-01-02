# Fineage vs Interlude placement mismatch summary

Authoritative serialized source: `skills/skill-effect-placement.tsv` (lossless skill.usk dump; not offset math).
Compared target: `Assets/Editor/L2EffectGenerator/Data/skill-effects.tsv` (generator launch table).

## Counts

- Placement groups (skill+phase+effect): **488**
- Launch table groups: **668**
- Placement keys missing from launch table: **0**
- Launch keys not in placement TSV (H5/manual + Interlude skills without skill.usk row): **180**
- Attach enum mismatches: **0**
- Bone mismatches: **0**
- on_target mismatches: **0**

## Categories

### Missing from launch table (skill.usk data not in generator TSV)

(none)

### Attach mismatches

(none)

### Fields present in placement but absent from launch TSV

The launch table has no columns for `offset_*`, `b_relative_to_cylinder`, `flying_time`,
`draw_scale`, projectile `Speed`/`AccSpeed`, or actor rotation defaults — runtime must read
`skill-effect-placement.txt` / JSON for those.

