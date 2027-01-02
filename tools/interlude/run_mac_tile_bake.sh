#!/usr/bin/env bash
# Local Mac (or Linux + client) resumable per-tile Interlude bake (#3065 / #476).
# Does not commit client binaries; writes under repo Maps/ + .work export dirs owned by this checkout.
#
# Usage:
#   export L2_INTERLUDE_CLIENT_ROOT="/path/to/Lineage II"
#   export FINEAGE_INTERLUDE_TILE=22_23
#   ./tools/interlude/run_mac_tile_bake.sh phase-a
#   ./tools/interlude/run_mac_tile_bake.sh meshes
#   ./tools/interlude/run_mac_tile_bake.sh unity          # L2TileBakeCli.Run (GPU, no -nographics)
#   ./tools/interlude/run_mac_tile_bake.sh pipeline       # phase-a + meshes + unity for one tile
#   ./tools/interlude/run_mac_tile_bake.sh pipeline-all # all maps/*.unr, resumable
#
# Multi-tile:
#   FINEAGE_INTERLUDE_TILES=21_19,20_19,17_24 ./tools/interlude/run_mac_tile_bake.sh pipeline
#
# Optional:
#   FINEAGE_UMODEL_BINARY=/path/to/umodel  (default: worktree External, else read-only primary checkout)
#   FINEAGE_TILE_BAKE_FORCE=1              wipe export + ignore resume success for current tile(s)
set -euo pipefail

REPO="$(cd "$(dirname "$0")/../.." && pwd)"
TILE="${FINEAGE_INTERLUDE_TILE:-22_21}"
CLIENT="${L2_INTERLUDE_CLIENT_ROOT:-}"
EXTRACT="${L2_INTERLUDE_EXTRACT_DIR:-$REPO/.work/interlude-extract}"
EXPORT="${L2_UMODEL_EXPORT_DIR:-$REPO/.work/umodel-export-$TILE}"
EXTRACTOR="${L2_TERRAIN_EXTRACTOR:-$REPO/tools/interlude/L2TerrainExtractor}"
UNITY="${UNITY_EDITOR:-/Applications/Unity/Hub/Editor/6000.3.27f1/Unity.app/Contents/MacOS/Unity}"
STATE_FILE="${FINEAGE_TILE_BAKE_STATE:-$REPO/.work/tile-bake-state.tsv}"
WORK_LOG_DIR="${FINEAGE_TILE_BAKE_LOG_DIR:-$REPO/.work}"
PRIMARY_UMODEL_FALLBACK="${FINEAGE_UMODEL_FALLBACK:-/Users/nikitarakitin/Projects/Fineage/l2-unity/External/UEViewer/umodel}"

mkdir -p "$WORK_LOG_DIR"

stamp_path() { echo "$1/.fineage-export-stamp.json"; }

write_export_stamp() {
  local export_dir="$1" tile="$2"
  local phase_a_sig=""
  if [[ -f "$EXTRACT/$tile/${tile}_heightmap.raw" ]]; then
    phase_a_sig="$(stat -f '%m %z' "$EXTRACT/$tile/${tile}_heightmap.raw" 2>/dev/null || stat -c '%Y %s' "$EXTRACT/$tile/${tile}_heightmap.raw")"
  fi
  cat > "$(stamp_path "$export_dir")" <<EOF
{"repo":"$REPO","tile":"$tile","phase_a_sig":"$phase_a_sig","written":"$(date -u +%Y-%m-%dT%H:%M:%SZ)"}
EOF
}

export_stamp_ok() {
  local export_dir="$1" tile="$2"
  local stamp
  stamp="$(stamp_path "$export_dir")"
  [[ -f "$stamp" ]] || return 1
  python3 - "$stamp" "$REPO" "$tile" <<'PY' || return 1
import json, sys
stamp, repo, tile = sys.argv[1:4]
data = json.load(open(stamp))
if data.get("repo") != repo or data.get("tile") != tile:
    sys.exit(1)
PY
}

reject_stale_export() {
  local export_dir="$1" tile="$2"
  if [[ -d "$export_dir" ]] && ! export_stamp_ok "$export_dir" "$tile"; then
    echo "== Stale or foreign export dir; removing $export_dir"
    rm -rf "$export_dir"
  fi
}

ensure_umodel() {
  local dest="$REPO/l2-unity/External/UEViewer/umodel"
  if [[ -f "$dest" && -x "$dest" ]]; then
    export FINEAGE_UMODEL_BINARY="$dest"
    return 0
  fi
  # Worktree ships an empty umodel/ directory; Docker must bind-mount a file, not a folder.
  if [[ -e "$dest" ]]; then
    rm -rf "$dest"
  fi
  local src="${FINEAGE_UMODEL_BINARY:-}"
  if [[ -z "$src" && -f "$PRIMARY_UMODEL_FALLBACK" && -x "$PRIMARY_UMODEL_FALLBACK" ]]; then
    src="$PRIMARY_UMODEL_FALLBACK"
  fi
  if [[ -n "$src" && -f "$src" && -x "$src" ]]; then
    mkdir -p "$(dirname "$dest")"
    echo "== Installing umodel binary from read-only fallback: $src"
    install -m 755 "$src" "$dest"
    export FINEAGE_UMODEL_BINARY="$dest"
    return 0
  fi
  echo "ERROR: UEViewer umodel binary missing. Set FINEAGE_UMODEL_BINARY or build umodel into l2-unity/External/UEViewer/umodel" >&2
  exit 1
}

require_umodel_export() {
  local export_dir="$1" tile="$2"
  local sm_count props_count fbx_count
  sm_count="$(tile_static_mesh_count "$tile")"
  if [[ "$sm_count" == "0" ]]; then
    echo "== export validation skipped (no static meshes on tile)"
    return 0
  fi
  props_count="$(find "$export_dir" -name '*.props.txt' 2>/dev/null | wc -l | tr -d ' ')"
  fbx_count="$(find "$export_dir" -name '*.fbx' 2>/dev/null | wc -l | tr -d ' ')"
  if [[ "$props_count" -lt 1 ]]; then
    echo "ERROR: umodel export for $tile has no .props.txt under $export_dir (docker export likely failed)" >&2
    exit 1
  fi
  if [[ "$fbx_count" -lt 1 ]]; then
    echo "ERROR: umodel export for $tile has no .fbx under $export_dir (run blender pskx_to_fbx_batch)" >&2
    exit 1
  fi
  echo "== export ok: $props_count props, $fbx_count fbx"
}

state_mark() {
  local tile="$1" status="$2" note="${3:-}"
  touch "$STATE_FILE"
  if [[ -f "$STATE_FILE" ]]; then
    grep -v "^${tile}	" "$STATE_FILE" > "${STATE_FILE}.tmp" 2>/dev/null || true
    mv "${STATE_FILE}.tmp" "$STATE_FILE"
  fi
  printf '%s	%s	%s	%s\n' "$tile" "$status" "$(date -u +%Y-%m-%dT%H:%M:%SZ)" "$note" >> "$STATE_FILE"
}

state_is_success() {
  local tile="$1"
  [[ -f "$STATE_FILE" ]] || return 1
  awk -F'	' -v t="$tile" '$1==t && $2=="ok" {found=1} END{exit !found}' "$STATE_FILE"
}

list_tiles() {
  if [[ -n "${FINEAGE_INTERLUDE_TILES:-}" ]]; then
    echo "$FINEAGE_INTERLUDE_TILES" | tr ', ' '\n' | sed '/^$/d'
    return
  fi
  if [[ "${FINEAGE_INTERLUDE_TILES_ALL:-}" == "1" ]] || [[ "${1:-}" == "all" ]]; then
  ls "$CLIENT/maps"/*.unr 2>/dev/null | xargs -n1 basename | sed 's/.unr$//' | sort
    return
  fi
  echo "$TILE"
}

phase_a() {
  local tile="${1:-$TILE}"
  if [[ -z "$CLIENT" ]]; then
    echo "Set L2_INTERLUDE_CLIENT_ROOT to your Lineage II folder (maps/, textures/, staticmeshes/)." >&2
    exit 1
  fi
  local unr="$CLIENT/maps/${tile}.unr"
  if [[ ! -f "$unr" ]]; then
    echo "Missing map: $unr" >&2
    exit 1
  fi
  if [[ ! -d "$EXTRACTOR" ]]; then
    echo "L2TerrainExtractor not found at $EXTRACTOR" >&2
    exit 1
  fi
  mkdir -p "$EXTRACT"
  echo "== Phase A ($tile): L2TerrainExtractor -> $EXTRACT/$tile"
  local jar height_utx height_source
  jar="$(ls "$EXTRACTOR"/build/libs/l2terrain-1.0.0-all.jar 2>/dev/null | head -1)"
  if [[ -z "$jar" ]]; then
    jar="$(ls "$EXTRACTOR"/build/libs/*-all.jar 2>/dev/null | head -1 || true)"
  fi
  local official_json
  official_json="$(python3 "$REPO/tools/interlude/tile_terrain_official.py" "$tile" --json --client "$CLIENT" --jar "$jar")"
  height_utx="$(echo "$official_json" | python3 -c 'import json,sys; print(json.load(sys.stdin)["height_utx"])')"
  height_source="$(echo "$official_json" | python3 -c 'import json,sys; print(json.load(sys.stdin)["height_source"])')"
  echo "== Phase A ($tile): TerrainMap height package ${height_utx}.utx (source=${height_source})"
  local cache_ok=0
  if [[ -f "$EXTRACT/$tile/${tile}_metadata.txt" && -f "$EXTRACT/$tile/staticmeshes.json" ]]; then
    if [[ "$height_source" == "missing_retail_height_package" ]]; then
      if [[ ! -f "$EXTRACT/$tile/${tile}_heightmap.raw" ]]; then
        cache_ok=1
      fi
    elif [[ -f "$EXTRACT/$tile/${tile}_heightmap.raw" ]]; then
      cache_ok=1
    fi
  fi
  if [[ "$cache_ok" == "1" ]]; then
    echo "extract cache hit: $EXTRACT/$tile"
  elif [[ -n "$jar" ]]; then
    if [[ "$height_source" == "client_utx" ]]; then
      (cd "$EXTRACTOR" && java -jar "$jar" "$CLIENT/textures" -p "${height_utx}.utx" --maps="$CLIENT/maps" --detail-maps="$CLIENT/textures" --static-meshes --terrain-textures -o "$EXTRACT")
      python3 -c "from pathlib import Path; import sys; sys.path.insert(0, '$REPO/tools/interlude'); from tile_terrain_official import stage_height_raw_for_tile; stage_height_raw_for_tile('$tile', Path('$EXTRACT'))"
    elif [[ "$height_source" == "level_vertex_grid" ]]; then
      echo "== Phase A ($tile): retail client has no ${height_utx}.utx; height from TerrainInfo vertex grid"
      python3 "$REPO/tools/interlude/tile_terrain_official.py" extract-level-height "$tile" \
        --client "$CLIENT" --extract "$EXTRACT" --jar "$jar"
      python3 -c "from pathlib import Path; import sys; sys.path.insert(0, '$REPO/tools/interlude'); from tile_terrain_official import stage_height_raw_for_tile; stage_height_raw_for_tile('$tile', Path('$EXTRACT'))"
    elif [[ "$height_source" == "missing_retail_height_package" ]]; then
      echo "== Phase A ($tile): retail missing ${height_utx}.utx — shell extract (no height synthesis)"
      python3 "$REPO/tools/interlude/tile_terrain_official.py" ensure-shell-extract "$tile" \
        --client "$CLIENT" --extract "$EXTRACT" --jar "$jar"
    else
      echo "ERROR: unknown height_source=${height_source} for $tile" >&2
      exit 1
    fi
  else
    (cd "$EXTRACTOR" && ./gradlew run --args="--client-root $CLIENT --map $tile --output $EXTRACT/$tile --static-meshes")
  fi
  if [[ -n "$jar" ]]; then
    java -cp "$jar" "$REPO/tools/interlude/BrushDump.java" "$unr" "$EXTRACT/$tile/brushes.t3d" \
      || { echo "ERROR: BrushDump failed for $tile" >&2; exit 1; }
    java -cp "$jar" "$REPO/tools/interlude/LevelBspDump.java" "$unr" "$EXTRACT/$tile/level_bsp.t3d" \
      || { echo "ERROR: LevelBspDump failed for $tile" >&2; exit 1; }
  fi
  echo "== Phase A ($tile): prepare_interlude_tile.py"
  python3 "$REPO/tools/interlude/prepare_interlude_tile.py" "$tile" --extract-dir "$EXTRACT"
  python3 "$REPO/tools/interlude-extract/patch_t3d_sma_collision.py" --tile "$tile" --write
}

tile_static_mesh_count() {
  local tile="$1"
  local j="$EXTRACT/$tile/staticmeshes.json"
  [[ -f "$j" ]] || { echo 0; return; }
  python3 -c "import json; print(len(json.load(open('$j')).get('staticMeshes', [])))"
}

meshes_for() {
  local tile="$1"
  local export_dir="$REPO/.work/umodel-export-$tile"
  local sm_count
  sm_count="$(tile_static_mesh_count "$tile")"
  if [[ "${FINEAGE_TILE_BAKE_FORCE:-}" == "1" ]]; then
    rm -rf "$export_dir"
  fi
  reject_stale_export "$export_dir" "$tile"
  mkdir -p "$export_dir"
  if [[ "$sm_count" == "0" ]]; then
    echo "== meshes ($tile): no static mesh actors; skip umodel/docker"
    write_export_stamp "$export_dir" "$tile"
    return 0
  fi
  ensure_umodel
  export L2_UMODEL_EXPORT_DIR="$export_dir"
  export FINEAGE_INTERLUDE_TILE="$tile"
  if ! "$REPO/tools/interlude/export_tile_staticmeshes.sh"; then
    echo "ERROR: export_tile_staticmeshes failed for $tile" >&2
    exit 1
  fi
  python3 "$REPO/tools/interlude/link_export_package_dirs.py"
  python3 "$REPO/tools/interlude/sync_export_props_to_resources.py" "$export_dir"
  python3 "$REPO/tools/interlude-extract/build_ue2_props_index.py"
  python3 "$REPO/tools/interlude-extract/build_staticmesh_material_shader_roles.py"
  if command -v blender >/dev/null 2>&1; then
  if ! blender -b -P "$REPO/tools/interlude/pskx_to_fbx_batch.py" -- "$export_dir"; then
      echo "ERROR: blender fbx export failed for $tile" >&2
      exit 1
    fi
  else
    echo "Install Blender and re-run meshes for $tile" >&2
    exit 1
  fi
  require_umodel_export "$export_dir" "$tile"
  write_export_stamp "$export_dir" "$tile"
}

unity_bake_for() {
  local tile="$1"
  local export_dir="$REPO/.work/umodel-export-$tile"
  if [[ -z "$CLIENT" ]]; then
    echo "Set L2_INTERLUDE_CLIENT_ROOT" >&2
    exit 1
  fi
  if ! export_stamp_ok "$export_dir" "$tile"; then
    echo "ERROR: $export_dir missing valid .fineage-export-stamp.json for this repo/tile; run meshes first" >&2
    exit 1
  fi
  export L2_INTERLUDE_CLIENT_ROOT="$CLIENT"
  export L2_UMODEL_EXPORT_DIR="$export_dir"
  export FINEAGE_INTERLUDE_TILE="$tile"
  local log="$REPO/work/unity-bake-${tile}.log"
  mkdir -p "$(dirname "$log")"
  export FINEAGE_INTERLUDE_TILE="$tile"
  echo "== Unity L2TileBakeCli.Run tile=$tile (GPU — do not use -nographics)"
  set +e
  "$UNITY" -batchmode -quit \
    -projectPath "$REPO/l2-unity" \
    -executeMethod L2TileBakeCli.Run \
    "--tile=${tile}" \
    -logFile "$log"
  local ec=$?
  set -e
  local baked=no
  if grep -q "tile=${tile} baked=yes" "$log" 2>/dev/null; then
    baked=yes
  fi
  echo "== unity exit=$ec baked=$baked log=$log"
  if [[ "$baked" != "yes" || "$ec" -ne 0 ]]; then
    state_mark "$tile" "fail" "exit=$ec baked=$baked"
    tail -40 "$log" >&2 || true
    return 1
  fi
  state_mark "$tile" "ok" "L2TileBakeCli"
  return 0
}

pipeline_one() {
  local tile="$1"
  if [[ "${FINEAGE_TILE_BAKE_FORCE:-}" != "1" ]] && state_is_success "$tile"; then
    echo "== Resume skip $tile (already ok in $STATE_FILE)"
    return 0
  fi
  phase_a "$tile"
  meshes_for "$tile"
  unity_bake_for "$tile"
}

meshes() { meshes_for "$TILE"; }

unity_bake() { unity_bake_for "$TILE"; }

pipeline() {
  local failed=0
  while IFS= read -r t; do
    [[ -n "$t" ]] || continue
    if ! pipeline_one "$t"; then
      failed=1
    fi
  done < <(list_tiles "${1:-}")
  return "$failed"
}

cmd="${1:-}"
case "$cmd" in
  phase-a) phase_a "$TILE" ;;
  meshes) meshes ;;
  unity) unity_bake ;;
  pipeline)
    if [[ -n "${FINEAGE_INTERLUDE_TILES:-}" ]]; then
      pipeline
    else
      pipeline_one "$TILE"
    fi
    ;;
  pipeline-all)
    export FINEAGE_INTERLUDE_TILES_ALL=1
    pipeline all
    ;;
  all)
    pipeline_one "$TILE"
    ;;
  *)
    echo "Usage: FINEAGE_INTERLUDE_TILE=22_23 L2_INTERLUDE_CLIENT_ROOT=... $0 {phase-a|meshes|unity|pipeline|pipeline-all|all}" >&2
    exit 1
    ;;
esac