#!/usr/bin/env bash
# Export every Texture from the original Engine.utx into
# l2-unity/Assets/Resources/Data/Textures/Engine/ via ExportNamedTextures.java.
# Retail Interlude: Engine.utx lives under the client Textures/ folder (not System/Textures/).
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
CLIENT="${CRUMA_CLIENT:-$HOME/Projects/l2-ref/interlude/Lineage II}"
REF_CLIENT="${FINEAGE_REF_CLIENT:-$ROOT/ref/l2-interlude-client/Lineage II}"
ENGINE_UTX="${ENGINE_UTX:-}"

if [[ -z "$ENGINE_UTX" ]]; then
  for candidate in \
    "$CLIENT/textures/Engine.utx" \
    "$CLIENT/Textures/Engine.utx" \
    "$REF_CLIENT/textures/Engine.utx" \
    "$REF_CLIENT/Textures/Engine.utx" \
    "$HOME/Projects/l2-ref/interlude/Lineage II/textures/Engine.utx" \
    "$HOME/Projects/Fineage/ref/l2-interlude-client/Lineage II/textures/Engine.utx" \
    "$CLIENT/System/Textures/Engine.utx" \
    "$CLIENT/systextures/Engine.utx"; do
    if [[ -f "$candidate" ]]; then
      ENGINE_UTX="$candidate"
      break
    fi
  done
fi

if [[ -z "$ENGINE_UTX" || ! -f "$ENGINE_UTX" ]]; then
  echo "Engine.utx not found; set ENGINE_UTX to the retail package." >&2
  echo "Tried textures/Engine.utx under CRUMA_CLIENT and ref/l2-interlude-client." >&2
  echo "find ~/Projects/l2-ref/interlude -iname 'engine.utx':" >&2
  find "$HOME/Projects/l2-ref/interlude" -iname 'engine.utx' 2>/dev/null >&2 || true
  if [[ -d "$HOME/Projects/Fineage-deco" ]]; then
    echo "find ~/Projects/Fineage-deco -iname 'engine.utx':" >&2
    find "$HOME/Projects/Fineage-deco" -iname 'engine.utx' 2>/dev/null >&2 || true
  else
    echo "~/Projects/Fineage-deco: directory not present" >&2
  fi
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