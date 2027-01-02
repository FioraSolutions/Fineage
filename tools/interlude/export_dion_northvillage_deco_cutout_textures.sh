#!/usr/bin/env bash
# Dion church spire finial (Dion_NV_CH slots di_deco04_2sm / di_deco06_2sm): import diffuse PNGs,
# refresh ue2-texture-index.tsv, rebake committed materials, sync StaticMeshes forks.
set -euo pipefail
REPO="$(cd "$(dirname "$0")/../.." && pwd)"
CLIENT="${L2_INTERLUDE_CLIENT_ROOT:-$HOME/Downloads/L2_Interlude_Client/Lineage II}"
JAR="${L2_TERRAIN_EXTRACTOR_JAR:-}"
JAVA="${JAVA_BIN:-java}"
NAMES="di_deco04,di_deco06"
OUT="${1:-$REPO/.work/dion-northvillage-deco-cutout-png}"

if [[ -z "$JAR" ]]; then
  JAR="$REPO/tools/interlude/L2TerrainExtractor/build/libs/L2TerrainExtractor-all.jar"
fi
UTX="$CLIENT/textures/dion_northvillage_t.utx"
if [[ ! -f "$UTX" ]]; then
  echo "ERROR: missing $UTX (set L2_INTERLUDE_CLIENT_ROOT)" >&2
  exit 1
fi
if [[ ! -f "$JAR" ]]; then
  echo "ERROR: build L2TerrainExtractor-all.jar first (see tools/interlude/L2TerrainExtractor/README-FINEAGE.md)" >&2
  exit 1
fi

mkdir -p "$OUT"
"$JAVA" -cp "$JAR" "$REPO/tools/interlude/ExportNamedTextures.java" "$UTX" "$OUT" "$NAMES"

python3 "$REPO/tools/interlude/import_world_shader_diffuse_textures.py" \
  --package dion_northvillage_t \
  --png-dir "$OUT"

python3 "$REPO/tools/interlude-extract/build_ue2_material_gap.py"
python3 "$REPO/scripts/rebake-world-shader-material-albedo.py"
python3 "$REPO/scripts/sync-staticmesh-package-forks.py" dion_northvillage_t Dion_NorthVillage_S
echo "== Done. Run scripts/check-shader-mask-side-albedo.py and DionChurchSpireFinial2727 EditMode tests."