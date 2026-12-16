#!/usr/bin/env bash
# Export every Texture from the original Engine.utx into
# l2-unity/Assets/Resources/Data/Textures/Engine/ via ExportNamedTextures.java.
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
CLIENT="${CRUMA_CLIENT:-$HOME/Projects/l2-ref/interlude/Lineage II}"
ENGINE_UTX="${ENGINE_UTX:-}"

if [[ -z "$ENGINE_UTX" ]]; then
  for candidate in \
    "$HOME/Projects/l2-ref/interlude/System/Textures/Engine.utx" \
    "$HOME/Projects/l2-ref/interlude/Lineage II/System/Textures/Engine.utx" \
    "$CLIENT/System/Textures/Engine.utx" \
    "$CLIENT/textures/Engine.utx" \
    "$CLIENT/Textures/Engine.utx"; do
    if [[ -f "$candidate" ]]; then
      ENGINE_UTX="$candidate"
      break
    fi
  done
fi

if [[ -z "$ENGINE_UTX" || ! -f "$ENGINE_UTX" ]]; then
  echo "Engine.utx not found; set ENGINE_UTX or install Interlude System/Textures/Engine.utx" >&2
  exit 2
fi

JAR="${EXTRACTOR_JAR:-$ROOT/tools/interlude/L2TerrainExtractor/build/libs/l2terrain-1.0.0-all.jar}"
if [[ ! -f "$JAR" ]]; then
  echo "missing $JAR; run: (cd tools/interlude/L2TerrainExtractor && gradle fatJar)" >&2
  exit 2
fi

OUT="$ROOT/l2-unity/Assets/Resources/Data/Textures/Engine"
mkdir -p "$OUT"
java -cp "$JAR" "$ROOT/tools/interlude/ExportNamedTextures.java" "$ENGINE_UTX" "$OUT" '*'
echo "exported Engine.utx textures to $OUT"