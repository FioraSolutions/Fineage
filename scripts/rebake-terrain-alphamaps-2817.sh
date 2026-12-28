#!/usr/bin/env bash
# Rebake #2817 _Alphamap.asset tiles in place (no _Layer or mesh).
set -euo pipefail
REPO="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
UNITY="${UNITY:-/Applications/Unity/Hub/Editor/6000.3.27f1/Unity.app/Contents/MacOS/Unity}"
PROJECT="$REPO/l2-unity"
LOG="$REPO/.work/fineage-2817-alphamap-rebake.log"
mkdir -p "$REPO/.work"
export FINEAGE_INTERLUDE_TILES="${FINEAGE_INTERLUDE_TILES:-}"

UNITY_ARGS=(
  -batchmode -quit
  -projectPath "$PROJECT"
  -executeMethod L2TerrainAlphamap2817Cli.RunRebakeCli
  -logFile "$LOG"
)

if [[ -n "${FINEAGE_UNITY_FLOCK_RUNNER:-}" ]]; then
  python3 "$FINEAGE_UNITY_FLOCK_RUNNER" "${UNITY_ARGS[@]}"
else
  if [[ ! -x "$UNITY" ]]; then
    echo "error: Unity editor not found at $UNITY (set UNITY=/path/to/Unity)" >&2
    exit 1
  fi
  "$UNITY" "${UNITY_ARGS[@]}"
fi
echo "log: $LOG"