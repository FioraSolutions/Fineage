#!/usr/bin/env bash
# Export LineageAccessory.ukx + LineageAccessoryTex.utx from the Interlude client via umodel (Docker).
set -euo pipefail

REPO="$(cd "$(dirname "$0")/../.." && pwd)"
CLIENT="${L2_INTERLUDE_CLIENT_ROOT:-/Users/nikitarakitin/Projects/l2-ref/interlude/Lineage II}"
UMODEL="${L2_UMODEL_BIN:-/Users/nikitarakitin/Projects/Fineage/l2-unity/External/UEViewer/umodel}"
OUT="${L2_ACCESSORY_EXPORT_DIR:-$REPO/.work/accessory-export-2705}"
INVOKE="$REPO/tools/interlude-extract/umodel_invoke.py"
BLENDER="${BLENDER_BIN:-/Applications/Blender.app/Contents/MacOS/Blender}"

if [[ ! -x "$BLENDER" ]]; then
  echo "Missing Blender at $BLENDER (set BLENDER_BIN)" >&2
  exit 1
fi
if [[ ! -f "$UMODEL" ]]; then
  echo "Missing umodel at $UMODEL (set L2_UMODEL_BIN)" >&2
  exit 1
fi
if [[ ! -d "$CLIENT" ]]; then
  echo "Missing Interlude client at $CLIENT (set L2_INTERLUDE_CLIENT_ROOT)" >&2
  exit 1
fi

mkdir -p "$OUT"
echo "== umodel export LineageAccessory + LineageAccessoryTex -> $OUT"

MESH_SCRIPT="$(python3 "$INVOKE" --package animations/LineageAccessory.ukx --apt --out /export)"
TEX_SCRIPT="$(python3 "$INVOKE" --package systextures/LineageAccessoryTex.utx --apt --out /export)"

docker run --rm \
  -v "$CLIENT:/client:ro" \
  -v "$OUT:/export" \
  -v "$UMODEL:/umodel:ro" \
  ubuntu:22.04 /bin/bash -lc "$MESH_SCRIPT"

docker run --rm \
  -v "$CLIENT:/client:ro" \
  -v "$OUT:/export" \
  -v "$UMODEL:/umodel:ro" \
  ubuntu:22.04 /bin/bash -lc "$TEX_SCRIPT"

echo "== Blender: pskx -> fbx"
"$BLENDER" -b -P "$REPO/tools/interlude/pskx_to_fbx_batch.py" -- "$OUT"

echo "Export root: $OUT"