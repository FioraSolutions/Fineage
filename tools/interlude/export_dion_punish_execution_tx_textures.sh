#!/usr/bin/env bash
# Export diffuse textures for dion_punish_t Shader *_mask / *_side materials (Execution Grounds).
set -euo pipefail
REPO="$(cd "$(dirname "$0")/../.." && pwd)"
CLIENT="${L2_INTERLUDE_CLIENT_ROOT:-$HOME/Downloads/L2_Interlude_Client/Lineage II}"
JAR="${L2_TERRAIN_EXTRACTOR_JAR:-}"
JAVA="${JAVA_BIN:-java}"
NAMES="hope_gray01,hope_gray08,hope_gray09,hope_gray10,hope_gray11,hope_gray12,hope_gray13,hope_gray14,cut_gray01,coffin_gray10,tree_gray06"
OUT="${1:-$REPO/.work/dion-punish-execution-tx-png}"

if [[ -z "$JAR" ]]; then
  JAR="$REPO/tools/interlude/L2TerrainExtractor/build/libs/L2TerrainExtractor-all.jar"
fi
UTX="$CLIENT/textures/dion_punish_t.utx"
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
  --package dion_punish_t \
  --png-dir "$OUT"

python3 "$REPO/tools/interlude-extract/build_ue2_material_gap.py"
python3 "$REPO/scripts/rebake-world-shader-material-albedo.py"
echo "== Done. Run scripts/check-shader-mask-side-albedo.py and Unity material binder if needed."