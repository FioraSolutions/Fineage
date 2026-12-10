#!/usr/bin/env bash
# Rebake Interlude terrain sheet meshes (one Unity batchmode run per tile).
#
# One tile per process on purpose: a batch run over many tiles was observed to stop
# mid-way when the editor did a domain reload, so per-tile processes make a failure
# visible and retryable instead of silently skipping the rest of the list.
#
# Usage:
#   scripts/rebake-interlude-terrain-meshes.sh                 # every tile with Maps/<id>/
#   scripts/rebake-interlude-terrain-meshes.sh 16_24 17_25     # only these
#
# The script refuses to start while another Unity holds the project: a second instance
# exits within a second, right after licensing, and the log looks like a build failure.
set -uo pipefail

REPO="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
PROJECT="$REPO/l2-unity"
UNITY="${UNITY:-/Applications/Unity/Hub/Editor/6000.3.27f1/Unity.app/Contents/MacOS/Unity}"
LOCK="$PROJECT/Temp/UnityLockfile"
LOGDIR="$REPO/.work"

if [[ ! -x "$UNITY" ]]; then
  echo "error: Unity editor not found at $UNITY (set UNITY=/path/to/Unity)" >&2
  exit 1
fi

# A stale lockfile after a crash also blocks a fresh run, so report who holds it and stop.
if [[ -e "$LOCK" ]]; then
  holder="$(pgrep -fl "Unity.app/Contents/MacOS/Unity" | head -n 1 || true)"
  if [[ -n "$holder" ]]; then
    echo "error: another Unity instance holds $PROJECT:" >&2
    echo "  $holder" >&2
    echo "  wait for it to finish; two instances race for the project lock." >&2
    exit 1
  fi
  echo "error: $LOCK exists but no Unity process is running (stale lock from a crash)." >&2
  echo "  Remove it only when you are sure no editor is open: rm '$LOCK'" >&2
  exit 1
fi

if [[ $# -gt 0 ]]; then
  tiles=("$@")
else
  mapfile -t tiles < <(find "$PROJECT/Assets/Resources/Data/Maps" -maxdepth 1 -type d \
    -name '[0-9][0-9]_[0-9][0-9]' -exec basename {} \; | sort)
fi

if [[ ${#tiles[@]} -eq 0 ]]; then
  echo "error: no tile folders under $PROJECT/Assets/Resources/Data/Maps" >&2
  exit 1
fi

mkdir -p "$LOGDIR"
failed=()
for tile in "${tiles[@]}"; do
  log="$LOGDIR/mesh-$tile.log"
  echo "--- $tile"
  FINEAGE_INTERLUDE_TILES="$tile" "$UNITY" -batchmode -quit \
    -projectPath "$PROJECT" \
    -executeMethod L2TerrainMeshCli.RunCli \
    -logFile "$log" > /dev/null 2>&1
  status=$?
  if [[ $status -ne 0 ]]; then
    failed+=("$tile")
    echo "FAIL $tile (exit $status); last log line:" >&2
    tail -n 1 "$log" >&2
    continue
  fi
  # A missing "Start importing .../<tile>_Mesh.asset" means the tile was not written even
  # though the editor exited cleanly -- report it rather than counting it as baked.
  if ! grep -q "Start importing Assets/Resources/Data/Maps/$tile/${tile}_Mesh.asset" "$log"; then
    failed+=("$tile")
    echo "FAIL $tile: no mesh import in the log; last log line:" >&2
    tail -n 1 "$log" >&2
  fi
done

if [[ ${#failed[@]} -gt 0 ]]; then
  echo "failed tiles (${#failed[@]}): ${failed[*]}" >&2
  exit 1
fi

echo "rebaked ${#tiles[@]} tiles"
