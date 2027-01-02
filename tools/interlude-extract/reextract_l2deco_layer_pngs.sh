#!/usr/bin/env bash
# Refs #2016 — re-export L2DecoLayer*.utx density maps from the retail Interlude client (Mac).
# Writes grayscale RGB PNGs via TextureDecoder (same path as L2TerrainExtractor DetailMapExtractor).
set -euo pipefail

REPO_ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
JAR="$REPO_ROOT/tools/interlude/L2TerrainExtractor/build/libs/l2terrain-1.0.0-all.jar"
EXPORT_DIR="${EXPORT_DIR:-$REPO_ROOT/.work/l2deco-layer-export}"

if [[ -z "${L2_TEXTURES:-}" ]]; then
  echo "Set L2_TEXTURES to the Interlude client textures folder (contains L2DecoLayer*.utx)." >&2
  exit 1
fi

if [[ ! -f "$JAR" ]]; then
  echo "Building L2TerrainExtractor jar…" >&2
  (cd "$REPO_ROOT/tools/interlude/L2TerrainExtractor" && ./gradlew shadowJar)
fi

WORK_UTX="$(mktemp -d)"
trap 'rm -rf "$WORK_UTX"' EXIT
for f in "$L2_TEXTURES"/L2DecoLayer*.utx; do
  [[ -e "$f" ]] || continue
  ln -s "$f" "$WORK_UTX/"
done
shopt -s nullglob
if [[ ! "$WORK_UTX"/*.utx ]]; then
  echo "No L2DecoLayer*.utx under L2_TEXTURES=$L2_TEXTURES" >&2
  exit 1
fi

mkdir -p "$EXPORT_DIR"
java -jar "$JAR" "$WORK_UTX" -o "$EXPORT_DIR" --detail-maps "$WORK_UTX" --no-splatmaps

python3 "$REPO_ROOT/tools/interlude-extract/install_l2deco_layer_pngs.py" --export-dir "$EXPORT_DIR"

echo "Rebake shipped deco archives:" >&2
echo "  dotnet run --project $REPO_ROOT/tools/rebake-deco-archives/Fineage.RebakeDecoArchives.csproj -- --repo $REPO_ROOT" >&2