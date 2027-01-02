# Infinity hero weapons — retail blade frame (#3021)

Grip ≈ mesh vertex nearest weapon root `(0,0,0)`. **Length +X** = normalized `Sword_Tip − Sword_Base` in root-local space (retail FBX sockets, not min-X).

| itemId | mesh | type | minX..maxX | minY..maxY | minZ..maxZ | retail Sword_Tip X | retail Sword_Base X | length +X |
|---:|---|---|---:|---:|---:|---:|---:|---|
| 6611 | `the_sword_of_hero_m00_wp` | sword | −0.187 … 0.613 | ±0.111 | ±0.011 | **−0.187** (tip) | **+0.613** (pommel) | **−1, 0, 0** |
| 6612 | `the_two_handed_sword_of_hero_m00_wp` | two-handed sword | −0.293 … 0.662 | ±0.124 | ±0.029 | −0.293 | +0.662 | −1, 0, 0 |
| 6613 | `the_axe_of_hero_m00_wp` | axe | −0.122 … 0.479 | ±0.158 | ±0.027 | **+0.479** (head) | −0.122 | **+1, 0, 0** |
| 6614 | `the_mace_of_hero_m00_wp` | mace | −0.231 … 0.501 | ±0.138 | ±0.023 | +0.501 | −0.231 | +1, 0, 0 |
| 6615 | `the_hammer_of_hero_m00_wp` | hammer | −0.264 … 0.585 | ±0.184 | ±0.082 | +0.585 | −0.264 | +1, 0, 0 |
| 6616 | `the_staff_of_hero_m00_wp` | staff | −0.373 … 0.793 | ±0.110 | ±0.019 | +0.793 | −0.373 | +1, 0, 0 |
| 6617 | `the_dagger_of_hero_m00_wp` | dagger | −0.159 … 0.391 | ±0.076 | ±0.011 | +0.391 | −0.159 | +1, 0, 0 |
| 6618 | `the_fist_of_hero_m00_wp` | fist (Y-dominant) | ±0.083 | −0.116 … 0.073 | ±0.080 | Y +0.073 | Y −0.116 | 0, +1, 0 |
| 6619 | `the_bow_of_hero_m00_wp` | bow | −0.546 … 0.503 | ±0.096 | ±0.096 | +0.503 (limb) | −0.546 | +1, 0, 0 |
| 6620 | `the_dualsword_of_hero_m00_wp` | dual sword | −0.191 … 0.620 | ±0.094 | ±0.017 | +0.620 | −0.191 | +1, 0, 0 |
| 6621 | `the_pole_of_hero_m00_wp` | pole | −0.353 … 0.801 | ±0.097 | ±0.064 | +0.801 | −0.353 | +1, 0, 0 |

**Review note:** Sword / 2H sword tip is at **min X**, not max X — a blanket “min X = tip” rule would flip them. Axe/bow/most other heroes have **Sword_Tip at +X**; full span is `socket_span_m` (~0.6–1.15 m), not `|tip|` from origin.