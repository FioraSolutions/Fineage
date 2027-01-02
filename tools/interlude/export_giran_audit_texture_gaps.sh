#!/usr/bin/env bash
# Giran Castle Town mesh slots use Texture-class Giran_Village_T.* refs (audit material_texture backlog).
set -euo pipefail
REPO="$(cd "$(dirname "$0")/../.." && pwd)"
CLIENT="${L2_INTERLUDE_CLIENT_ROOT:-$HOME/Projects/l2-ref/interlude/Lineage II}"
JAR="${L2_TERRAIN_EXTRACTOR_JAR:-$REPO/tools/interlude/L2TerrainExtractor/build/libs/l2terrain-1.0.0-all.jar}"
OUT="${1:-$REPO/.work/giran-audit-png}"
META_TEMPLATE="$REPO/l2-unity/Assets/Resources/Data/Textures/Giran_Village_t/Giran_wall01.png.meta"

if [[ ! -d "$CLIENT/Textures" ]]; then
  echo "ERROR: set L2_INTERLUDE_CLIENT_ROOT to a Lineage II client root (missing Textures/ under $CLIENT)" >&2
  exit 1
fi

python3 "$REPO/tools/interlude/export_audit_texture_gaps.py" \
  --client "$CLIENT" --jar "$JAR" --out "$OUT" --package Giran_Village_T
python3 "$REPO/tools/interlude/import_audit_texture_gaps.py" \
  --png-dir "$OUT" --package Giran_Village_T --meta-template "$META_TEMPLATE"
python3 "$REPO/tools/interlude-extract/build_ue2_material_gap.py"
echo "== Shrunk baseline lines: re-run audit + remove fixed material_texture rows from scripts/world-tile-import-audit-baseline.txt"