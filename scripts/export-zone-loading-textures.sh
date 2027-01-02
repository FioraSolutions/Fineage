#!/usr/bin/env bash
# Export Interlude LoadingWnd.BackTex textures from retail L2Font.utx into Unity Resources.
# Requires ref/l2-interlude-client/Lineage II/systextures/L2Font.utx (gitignored).
set -euo pipefail

repo_root="$(cd "$(dirname "$0")/.." && pwd)"
cd "$repo_root"

jar="${L2_TERRAIN_JAR:-$repo_root/tools/interlude/L2TerrainExtractor/build/libs/l2terrain-1.0.0-all.jar}"
utx="${L2FONT_UTX:-$repo_root/ref/l2-interlude-client/Lineage II/systextures/L2Font.utx}"
out="${ZONE_LOADING_TEX_OUT:-$repo_root/.work/zone-loading-extract}"

if [[ ! -f "$jar" ]]; then
  echo "ERROR: missing L2TerrainExtractor fat jar at $jar (run: gradle fatJar in tools/interlude/L2TerrainExtractor)" >&2
  exit 1
fi
if [[ ! -f "$utx" ]]; then
  echo "ERROR: missing retail package at $utx — rsync ref/l2-interlude-client per ref/README.md" >&2
  exit 1
fi

mkdir -p "$out/L2Font"
java -cp "$jar" "$repo_root/tools/interlude/ExportNamedTextures.java" \
  "$utx" "$out/L2Font" loading02-k,loading03-k,loading04-k

python3 "$repo_root/tools/interlude-extract/place_login_assets.py" textures --src "$out"
echo "Wrote zone loading textures under l2-unity/Assets/Resources/Data/UI/Loading/"