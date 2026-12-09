#!/usr/bin/env bash
# Per-mesh UStaticMesh.bSwayObject / Frequency / MaxSwayAngle from the client's StaticMeshes/*.usx
# into l2-unity/Assets/StreamingAssets/Data/Meta/World/ue2-staticmesh-sway.tsv (text only,
# no original binaries). Fails (exit 3) if any mesh cannot be read; then refresh the actor
# index with scripts/staticmesh_sway_actors.py --write.
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
CLIENT="${CRUMA_CLIENT:-$HOME/Downloads/L2_Interlude_Client/Lineage II}"
OUT="${1:-$ROOT/l2-unity/Assets/StreamingAssets/Data/Meta/World/ue2-staticmesh-sway.tsv}"

if [[ -n "${CRUMA_JAR:-}" ]]; then
  JAR="$CRUMA_JAR"
elif [[ -f "$HOME/Tools/Cruma/Cruma.app/Contents/app/cruma.jar" ]]; then
  JAR="$HOME/Tools/Cruma/Cruma.app/Contents/app/cruma.jar"
  JAVA="${CRUMA_JAVA:-$HOME/Tools/Cruma/Cruma.app/Contents/runtime/Contents/Home/bin/java}"
else
  echo "Set CRUMA_JAR to cruma.jar from a Cruma 1.2.0 (or later) install." >&2
  exit 2
fi
JAVA="${JAVA:-${CRUMA_JAVA:-java}}"

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
TOOL_DIR="$(cd "$(dirname "$0")" && pwd)"
javac --release 25 -proc:none -cp "$JAR" -d "$work" "$TOOL_DIR/ExportStaticMeshSway.java"
"$JAVA" --enable-native-access=ALL-UNNAMED -cp "$work:$JAR" ExportStaticMeshSway "$CLIENT" "$OUT"
