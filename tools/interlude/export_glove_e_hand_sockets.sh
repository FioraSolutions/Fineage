#!/usr/bin/env bash
# Export glove e_Hand / e_LHand AttachCoords from Interlude race .ukx into client JSON metadata.
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
CLIENT="${CRUMA_CLIENT:-$HOME/Downloads/L2_Interlude_Client/Lineage II}"
if [[ -d "$ROOT/ref/l2-interlude-client/Lineage II" ]]; then
  CLIENT="${CRUMA_CLIENT:-$ROOT/ref/l2-interlude-client/Lineage II}"
fi
OUT="${1:-$ROOT/l2-unity/Assets/Resources/Data/Animations/glove_e_hand_sockets.json}"

if [[ -n "${CRUMA_JAR:-}" ]]; then
  JAR="$CRUMA_JAR"
elif [[ -f "$HOME/Tools/Cruma/Cruma.app/Contents/app/cruma.jar" ]]; then
  JAR="$HOME/Tools/Cruma/Cruma.app/Contents/app/cruma.jar"
  JAVA="${CRUMA_JAVA:-$HOME/Tools/Cruma/Cruma.app/Contents/runtime/Contents/Home/bin/java}"
else
  echo "Set CRUMA_JAR to cruma.jar." >&2
  exit 2
fi
JAVA="${JAVA:-${CRUMA_JAVA:-java}}"
TOOL_DIR="$(cd "$(dirname "$0")/../interlude-extract" && pwd)"
JAVAC="${JAVAC:-$(command -v javac)}"
"$JAVAC" --release 25 -proc:none -cp "$JAR" -d "$TOOL_DIR" "$TOOL_DIR/ExportGloveEHandSockets.java"
exec "$JAVA" --enable-native-access=ALL-UNNAMED -cp "$TOOL_DIR:$JAR" ExportGloveEHandSockets "$CLIENT" "$OUT"