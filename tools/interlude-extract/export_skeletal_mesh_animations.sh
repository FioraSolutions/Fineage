#!/usr/bin/env bash
# Extract SkeletalMesh -> MeshAnimation (DefaultAnim) map from Interlude .ukx packages.
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
CLIENT="${CRUMA_CLIENT:-$HOME/Projects/l2-ref/interlude/Lineage II}"
OUT="${EXPORT_OUT:-$ROOT/l2-unity/Assets/StreamingAssets/Data/Meta/InterludeSkeletalMeshAnimation.tsv}"

if [[ -n "${CRUMA_JAR:-}" ]]; then
  JAR="$CRUMA_JAR"
elif [[ -f "$HOME/Tools/Cruma/Cruma.app/Contents/app/cruma.jar" ]]; then
  JAR="$HOME/Tools/Cruma/Cruma.app/Contents/app/cruma.jar"
  JAVA="${CRUMA_JAVA:-$HOME/Tools/Cruma/Cruma.app/Contents/runtime/Contents/Home/bin/java}"
elif [[ -f "$HOME/Tools/Cruma/Cruma/lib/app/cruma.jar" ]]; then
  JAR="$HOME/Tools/Cruma/Cruma/lib/app/cruma.jar"
  JAVA="${CRUMA_JAVA:-$HOME/Tools/Cruma/Cruma/lib/runtime/bin/java}"
else
  echo "Set CRUMA_JAR to cruma.jar from a Cruma 1.2.0 (or later) install." >&2
  exit 2
fi

JAVA="${JAVA:-${CRUMA_JAVA:-java}}"
JAVAC="${JAVAC:-/opt/homebrew/opt/openjdk/bin/javac}"
if [[ ! -x "$JAVAC" ]]; then
  JAVAC="$(command -v javac)"
fi
TOOL_DIR="$(cd "$(dirname "$0")" && pwd)"
"$JAVAC" --release 26 -proc:none -cp "$JAR" -d "$TOOL_DIR" "$TOOL_DIR/ExportSkeletalMeshAnimations.java"

exec "$JAVA" --enable-native-access=ALL-UNNAMED -Xmx4g -cp "$TOOL_DIR:$JAR" ExportSkeletalMeshAnimations "$CLIENT" "$OUT" "$@"
