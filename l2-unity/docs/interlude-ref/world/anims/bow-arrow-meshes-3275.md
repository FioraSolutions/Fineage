# Interlude bow arrow equip meshes (#3275)

Retail source: `animations/LineageWeapons.ukx` (Interlude client).

## etcitemgrp mapping

| Item id | Grade   | Mesh stem                 | Texture stem              |
|--------:|---------|---------------------------|---------------------------|
| 17      | Wooden  | `wooden_arrow_m00_et`     | `wooden_arrow_t00_et`     |
| 1341    | Bone    | `wooden_arrow_m00_et`     | `bone_arrow_t00_et`       |
| 1342    | Fine steel | `fine_steel_arrow_m00_et` | `fine_steel_arrow_t00_et` |
| 1343    | Silver  | `fine_steel_arrow_m00_et` | `silver_arrow_t00_et`     |
| 1344    | Mithril | `fine_steel_arrow_m00_et` | `mithril_arrow_t00_et`    |
| 1345    | Shining | `shining_arrow_m00_et`    | `shining_arrow_t00_et`    |

## Mesh geometry (retail evidence)

From committed `LineageWeapons.ukx.json` export metadata and umodel PSK export (2026-01-02, `l2-ref/interlude`):

| Mesh stem                 | UKX `serial_size` | PSK SHA256 (retail) |
|---------------------------|-------------------|---------------------|
| `wooden_arrow_m00_et`     | 13595             | `6f7c1549…1ced24`   |
| `shining_arrow_m00_et`    | 13595             | `6f7c1549…1ced24` (identical to wooden) |
| `fine_steel_arrow_m00_et` | 18759             | `f2a317d3…027235` (distinct) |

**Conclusion:** Wooden and Shining S-grade arrows share the same skeletal mesh in the original package; C–A grade arrows use a separate `fine_steel_arrow_m00_et` mesh. Grade appearance is from `LineageWeaponsTex.*_arrow_t00_et` textures only (not invented mesh variants).