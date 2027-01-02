#!/usr/bin/env bash
# Export retail diffuse PNGs for committed world Shader *_mask/*_side / OB_Masked static_mesh gaps,
# import under Data/Textures/<pkg>/, refresh ue2-texture-index and committed .mat albedo bindings.
set -euo pipefail
REPO="$(cd "$(dirname "$0")/../.." && pwd)"
CLIENT="${L2_INTERLUDE_CLIENT_ROOT:-$HOME/Projects/l2-ref/interlude/Lineage II}"
JAR="${L2_TERRAIN_EXTRACTOR_JAR:-}"
JAVA="${JAVA_BIN:-java}"
OUT="${1:-$REPO/.work/world-shader-missing-diffuse-png}"

if [[ -z "$JAR" ]]; then
  JAR="$(ls "$REPO"/tools/interlude/L2TerrainExtractor/build/libs/*-all.jar 2>/dev/null | head -1 || true)"
fi
if [[ -z "$JAR" || ! -f "$JAR" ]]; then
  echo "ERROR: build L2TerrainExtractor fat jar (gradle fatJar under tools/interlude/L2TerrainExtractor)" >&2
  exit 1
fi

TEX_DIR="$CLIENT/Textures"
if [[ ! -d "$TEX_DIR" ]]; then
  echo "ERROR: missing $TEX_DIR (set L2_INTERLUDE_CLIENT_ROOT)" >&2
  exit 1
fi

mkdir -p "$OUT"
python3 "$REPO/tools/interlude/export_world_shader_missing_diffuses.py" \
  --client "$CLIENT" \
  --jar "$JAR" \
  --java "$JAVA" \
  --out "$OUT"

for pkg_dir in "$OUT"/*/; do
  [[ -d "$pkg_dir" ]] || continue
  pkg="$(basename "$pkg_dir")"
  python3 "$REPO/tools/interlude/import_world_shader_diffuse_textures.py" \
    --package "$pkg" \
    --png-dir "$pkg_dir"
done

python3 "$REPO/tools/interlude-extract/build_ue2_material_gap.py"

for pkg_dir in "$OUT"/*/; do
  [[ -d "$pkg_dir" ]] || continue
  pkg="$(basename "$pkg_dir")"
  python3 "$REPO/scripts/rebake-world-shader-material-albedo.py" --package "$pkg"
done

python3 "$REPO/tools/interlude/import_world_shader_diffuse_textures.py" --check
python3 "$REPO/scripts/check-shader-mask-side-albedo.py"
echo "== Done."
