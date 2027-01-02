# Infinity hero weapon glow axis (#3021)

Runtime **`WeaponHeroEffect.Placement.cs` matches `dev`**: trust `Sword_Tip` / `Sword_Base` when span is within **1%** of mesh dominant-axis span; otherwise mesh-bound fallback (no `mesh.vertices` read).

| itemId | prefab stem | baked tip direction | notes |
|--------|-------------|---------------------|-------|
| 6611 | `the_sword_of_hero_m00_wp` | +X | rebake: bounds farther-from-origin |
| 6612 | `the_two_handed_sword_of_hero_m00_wp` | +X | |
| 6613 | `the_axe_of_hero_m00_wp` | +X | narrow-end taper; head at +X |
| 6614 | `the_mace_of_hero_m00_wp` | +X | |
| 6615 | `the_hammer_of_hero_m00_wp` | +X | |
| 6616 | `the_staff_of_hero_m00_wp` | +X | |
| 6617 | `the_dagger_of_hero_m00_wp` | +X | |
| 6618 | `the_fist_of_hero_m00_wp` | **+Y** | Y sockets; verify in playtest |
| 6619 | `the_bow_of_hero_m00_wp` | +X (explicit) | not mesh longest axis (often Z) |
| 6620 | `the_dualsword_of_hero_m00_wp` | +X | |
| 6621 | `the_pole_of_hero_m00_wp` | +X | |

Rebake: `python3 scripts/rebake-hero-weapon-prefab-markers.py`. CI: `scripts/check-hero-weapon-markers.py`, `scripts/check-weapon-prefab-marker-baseline.py`.