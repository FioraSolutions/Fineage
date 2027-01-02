#!/usr/bin/env bash
# Extract UE2 StaticMesh CollisionModel UModel geometry into .l2cm blobs.
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
CLIENT="${CRUMA_CLIENT:-$HOME/Projects/l2-ref/interlude/Lineage II}"
SM="${CLIENT}/StaticMeshes"
OUT="${ROOT}/l2-unity/Assets/StreamingAssets/Data/Meta/StaticMeshes/collision-models"
INDEX="${ROOT}/l2-unity/Assets/StreamingAssets/Data/Meta/StaticMeshes/ue2-staticmesh-collision-index.tsv"
JAR="${ROOT}/tools/interlude/L2TerrainExtractor/build/libs/l2terrain-1.0.0-all.jar"

if [[ ! -f "$JAR" ]]; then
  echo "Build L2TerrainExtractor fatJar first: tools/interlude/L2TerrainExtractor/build/libs/l2terrain-1.0.0-all.jar" >&2
  exit 2
fi

JAVA="${CRUMA_JAVA:-java}"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
TOOL_DIR="$(cd "$(dirname "$0")" && pwd)"
javac --release 25 -proc:none -cp "$JAR" -d "$work" "$TOOL_DIR/ExportStaticMeshCollisionModels.java"
"$JAVA" --enable-native-access=ALL-UNNAMED -cp "$work:$JAR" ExportStaticMeshCollisionModels "$SM" "$OUT" "$INDEX"