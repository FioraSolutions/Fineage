# 22_23 QuadVisibilityBitmap (official Interlude)

| Field | Value |
|-------|-------|
| Source | `22_23.unr` / `TerrainInfo` via Cruma `DumpTerrainHoles.java` |
| Catalog words | `l2-unity/docs/interlude-ref/world/quadvisibility/22_23.quadvisibility.txt` (2048 signed ints) |
| Official hidden quads | **0** (`render-parity-holes.tsv` column `quad_hidden`) |
| Shipped Meta | `l2-unity/Assets/Resources/Data/Maps/22_23/Meta/TerrainInfo0.txt` (`QuadVisibilityBitmap(0..2047)`) |
| Verification | `GiranHuntersTownGeometry2713EditModeTests.Giran_22_23_TerrainInfo0_QuadVisibility_matches_retail_harbour_sheet` compares TerrainInfo0 to the catalog byte-for-word |

All 2048 words are `-1` (every quad visible). This is not the legacy 64-word “everything visible” stub; the full bitset matches the official typed Cruma read.