#!/usr/bin/env bash
# Export Shader props + chain diffuse PNGs for audit_world_tiles Shader-class material_texture gaps.
set -euo pipefail
REPO="$(cd "$(dirname "$0")/../.." && pwd)"
CLIENT="${L2_INTERLUDE_CLIENT_ROOT:-$HOME/Projects/l2-ref/interlude/Lineage II}"
JAR="${L2_TERRAIN_EXTRACTOR_JAR:-}"
JAVA="${JAVA_BIN:-java}"
DUMP_DIR="${1:-$REPO/.work/utx-dumps-shader-gaps}"
PNG_WORK="${2:-$REPO/.work/shader-gap-png}"

if [[ -z "$JAR" ]]; then
  JAR="$(ls "$REPO"/tools/interlude/L2TerrainExtractor/build/libs/*-all.jar 2>/dev/null | head -1 || true)"
fi
if [[ ! -f "$JAR" ]]; then
  echo "ERROR: build L2TerrainExtractor fat jar" >&2
  exit 1
fi

python3 "$REPO/tools/interlude/export_audit_shader_gaps.py" \
  --client "$CLIENT" \
  --jar "$JAR" \
  --java "$JAVA" \
  --dump-dir "$DUMP_DIR" \
  --png-work "$PNG_WORK" "$@"

# ue2-props-index.tsv
python3 "$REPO/tools/interlude-extract/build_ue2_props_index.py"
# staticmesh-material-shader-role.tsv + staticmesh-material-committed-mat.tsv
python3 "$REPO/tools/interlude-extract/build_staticmesh_material_shader_roles.py"
# ue2-texture-index.tsv + material-ops-gap.md
python3 "$REPO/tools/interlude-extract/build_ue2_material_gap.py"

echo "== Re-run: python3 scripts/audit_world_tiles.py --check (shrink baseline for fixed rows)"