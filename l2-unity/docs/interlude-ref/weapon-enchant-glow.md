# Interlude weapon enchant glow (weapongrp + rangesample + env)

## weapongrp (`weapongrp.ddf` / `Weapongrp_interlude.txt`)

After `effA` / `effB` hero flame effects (`LineageEffect.c_u*` + 5 floats each), dual-row weapons repeat per blade:

| Field | DDF | Meaning |
|-------|-----|---------|
| `rangeA` / `rangeB` | `UNICODE` | Enchant static mesh (`LineageWeapons.rangesample` retail). |
| `junk2A[0..2]` | `FLOAT` | DrawScale3D **X/Y/Z** on `rangesample` (X = length along blade). |
| `junk2A[3..5]` | `FLOAT` | **Location** offset **X/Y/Z** in UE weapon space (UU), from weapon root. |
| `junk2B[*]` | same | Left-hand / second mesh row when `wpn_mesh_cnt == 2`. |

Classic `Enchanted={{…}}` uses the same tuple order: `[mesh];{scale XYZ};{offset XYZ}`.

## rangesample (`LineageWeapons.ukx`)

- Single shared enchant hull; **128 UU** native length on **X** before `DrawScale3D`.
- Fineage import: FBX `globalScale ≈ 0.04928` so mesh extent = `128 × 0.01 m` (PR #2592).
- Pivot must be at the **hilt end** of the hull (min X). A center-pivoted mesh places half the glow behind the grip.

## Runtime color (client)

- Level table: `EnchantGlow.DefaultLevels` (weapon blue +4..+9, red/gold +10..+16+) — same hues as retail `env.int` `Enchant0..` steps cited on MaxCheaters/Zone-Game.
- Mesh aura texture: `LineageEffectsTextures.fx_m_t0063` (scrolling additive on `rangesample` UVs).
- Hero weapons: separate `effA` / `effB` → `LineageEffect.e_u092_*` (`ItemWeaponHeroGlowView`), not the +4..+16 rangesample path.
- Hero attach: `junk1A[0..2]` = Location **X/Y/Z** (UU, UE weapon space); `junk1A[3..4]` = DrawScale **X/Y** on the effect. Same axis convention as enchant offsets: **X along blade**, Y width, Z thickness. Runtime maps through `EnchantGlow.MapUeWeaponOffsetToLocal` + `Quaternion.FromToRotation(Vector3.right, lengthAxis)` (parity with `ItemEnchantGlowView`).

## Unity placement (`EnchantGlow` + `ItemEnchantGlowView`)

- Map weapongrp offset/scaling in UE weapon axes; align glow **+X** to weapon blade (longest mesh bound).
- Scale X: `weapongrp.scaleX × (128 UU → m) / measured_mesh_length`.
- Position: offset − `mesh.bounds.min.x × scaleX` on blade axis (hilt-pivoted hull).