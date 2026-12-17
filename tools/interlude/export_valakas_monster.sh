#!/usr/bin/env bash
# Export Valakas skeletal mesh + LineageMonstersTex2 valakas skins via umodel, then downscale textures.
#
# Valakas (npc 29028, LineageMonsters2.valakas_m00) ships multi-megabyte RGBA in
# lineagemonsterstex2.utx (valakas_t00_sp / valakas_t02_sp ≈1.4 MiB DXT each → 16+ MiB PNG
# per object at full umodel decode). optimize_umodel_textures caps at 2048 before import.
#
# Usage (Mac / Linux with Docker + Interlude client):
#   export L2_INTERLUDE_CLIENT_ROOT="$HOME/.../Lineage II"
#   ./tools/interlude/export_valakas_monster.sh
#
# After export:
#   python3 tools/interlude/import_npc_materials.py --missing-materials --export "$OUT"
#   (then standard PSK→FBX + Unity prefab import for valakas_m00 — see export_race_armor.sh)
set -euo pipefail

REPO="$(cd "$(dirname "$0")/../.." && pwd)"
CLIENT="${L2_INTERLUDE_CLIENT_ROOT:-}"
UMODEL="$REPO/l2-unity/External/UEViewer/umodel"
OUT="${L2_VALAKAS_EXPORT_DIR:-$REPO/.work/valakas-export}"
OPT="$REPO/tools/interlude/optimize_umodel_textures.py"
INVOKE="$REPO/tools/interlude-extract/umodel_invoke.py"

if [[ -z "$CLIENT" ]]; then
  echo "Set L2_INTERLUDE_CLIENT_ROOT to the Interlude client root" >&2
  exit 1
fi
if [[ ! -f "$UMODEL" ]]; then
  echo "Missing umodel at $UMODEL" >&2
  exit 1
fi

mkdir -p "$OUT"
echo "== Valakas export -> $OUT"

# Mesh: one object (whole LineageMonsters2.ukx is enormous).
MESH_APT="$(python3 "$INVOKE" --package animations/LineageMonsters2.ukx --object valakas_m00 --apt --out /export)"
# Textures: valakas package under systextures (whole .utx; optimize pass trims PNG size).
TEX_PKG=""
for cand in lineagemonsterstex2.utx LineageMonstersTex2.utx; do
  if [[ -f "$CLIENT/systextures/$cand" ]]; then
    TEX_PKG="systextures/$cand"
    break
  fi
done
if [[ -z "$TEX_PKG" ]]; then
  echo "ERROR: lineagemonsterstex2.utx not under $CLIENT/systextures" >&2
  exit 1
fi
TEX_APT="$(python3 "$INVOKE" --package "$TEX_PKG" --apt --out /export)"

docker run --rm --platform linux/amd64 \
  -v "$CLIENT:/client:ro" \
  -v "$OUT:/export" \
  -v "$UMODEL:/umodel:ro" \
  ubuntu:22.04 bash -lc "${MESH_APT}; ${TEX_APT}"

echo "== optimize textures (max edge 2048)"
python3 "$OPT" "$OUT"

echo "DONE Valakas export. Report largest PNG:"
find "$OUT" -iname '*.png' -printf '%s %p\n' 2>/dev/null | sort -n | tail -5 || \
  find "$OUT" -iname '*.png' -exec ls -l {} \; | sort -k5 -n | tail -5