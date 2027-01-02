#!/usr/bin/env bash
# Giran Castle Town BSP brush textures for 22_22 / 22_23 BuildBrushes (Refs #2713).
# Exports retail PNGs, imports under Data/Textures/, refreshes ue2-texture-index and .mat bake.
set -euo pipefail
REPO="$(cd "$(dirname "$0")/../.." && pwd)"
CLIENT="${L2_INTERLUDE_CLIENT_ROOT:-$HOME/Downloads/L2_Interlude_Client/Lineage II}"
JAR="${L2_TERRAIN_EXTRACTOR_JAR:-}"
JAVA="${JAVA_BIN:-java}"
OUT="${1:-$REPO/.work/giran-village-bsp-png}"

if [[ -z "$JAR" ]]; then
  JAR="$REPO/tools/interlude/L2TerrainExtractor/build/libs/L2TerrainExtractor-all.jar"
fi
if [[ ! -f "$JAR" ]]; then
  echo "ERROR: build L2TerrainExtractor-all.jar first (tools/interlude/L2TerrainExtractor/README-FINEAGE.md)" >&2
  exit 1
fi

VILLAGE_UTX="$CLIENT/textures/giran_village_t.utx"
VTX_UTX="$CLIENT/textures/giran_v_tx.utx"
if [[ ! -f "$VILLAGE_UTX" ]]; then
  echo "ERROR: missing $VILLAGE_UTX (set L2_INTERLUDE_CLIENT_ROOT)" >&2
  exit 1
fi
if [[ ! -f "$VTX_UTX" ]]; then
  echo "ERROR: missing $VTX_UTX (set L2_INTERLUDE_CLIENT_ROOT)" >&2
  exit 1
fi

VILLAGE_NAMES="Giran_floor03,Giran_tent,Giran_floor04b,Giran_wall13"
VTX_NAMES="Gi_floor,Gi_floor04,Gi_metal"

mkdir -p "$OUT"
"$JAVA" -cp "$JAR" "$REPO/tools/interlude/ExportNamedTextures.java" "$VILLAGE_UTX" "$OUT/giran_village_t" "$VILLAGE_NAMES"
"$JAVA" -cp "$JAR" "$REPO/tools/interlude/ExportNamedTextures.java" "$VTX_UTX" "$OUT/giran_v_tx" "$VTX_NAMES"

python3 "$REPO/tools/interlude/import_world_shader_diffuse_textures.py" \
  --package Giran_Village_t \
  --png-dir "$OUT/giran_village_t"
python3 "$REPO/tools/interlude/import_world_shader_diffuse_textures.py" \
  --package Giran_V_TX \
  --png-dir "$OUT/giran_v_tx"

python3 "$REPO/tools/interlude-extract/build_ue2_material_gap.py"
python3 "$REPO/scripts/rebake-world-shader-material-albedo.py"

echo "== Textures imported. Rebake BSP on Mac (GPU Unity):"
echo "   export FINEAGE_INTERLUDE_TILE=22_22"
echo "   ./tools/interlude/run_mac_tile_bake.sh unity   # includes BuildBrushes when baked=yes"
echo "   # or L2TileBakeCli with steps BuildBrushes for 22_22 and 22_23"
echo "== Then run: python3 scripts/check-town-tile-geometry.py --check"
echo "   and remove 22_22 / 22_23 from scripts/town-tile-geometry-baseline.txt"