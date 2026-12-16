#!/usr/bin/env bash
# Export every Texture from a UE2 package (.u or .utx) into
# l2-unity/Assets/Resources/Data/Textures/<PackageName>/.
#
# Engine (Interlude): textures live in system/Engine.u, not a separate Engine.utx.
# Uses umodel (docker linux binary) + optional Java PNG export for the same tree.
#
# Env:
#   CRUMA_CLIENT              — Lineage II root (default: ~/Projects/l2-ref/interlude/Lineage II)
#   SOURCE_PACKAGE            — package path relative to client (default: system/Engine.u)
#   TEXTURE_OUT_PACKAGE       — Resources subfolder (default: Engine)
#   EXTRACTOR_JAR             — L2TerrainExtractor fat jar (Java PNG path)
#   SKIP_UMODEL=1             — skip docker umodel (Java only)
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
CLIENT="${CRUMA_CLIENT:-$HOME/Projects/l2-ref/interlude/Lineage II}"
SOURCE_PACKAGE="${SOURCE_PACKAGE:-system/Engine.u}"
OUT_PACKAGE="${TEXTURE_OUT_PACKAGE:-Engine}"
SOURCE_PATH="${SOURCE_PACKAGE_PATH:-}"

if [[ -z "$SOURCE_PATH" ]]; then
  SOURCE_PATH="$CLIENT/$SOURCE_PACKAGE"
fi

if [[ ! -f "$SOURCE_PATH" ]]; then
  echo "source package not found: $SOURCE_PATH" >&2
  echo "Set SOURCE_PACKAGE (e.g. system/Engine.u) or SOURCE_PACKAGE_PATH" >&2
  exit 2
fi

UMODEL="${UMODEL:-$ROOT/l2-unity/External/UEViewer/umodel}"
if [[ ! -f "$UMODEL" && -f "$HOME/Projects/Fineage/l2-unity/External/UEViewer/umodel" ]]; then
  UMODEL="$HOME/Projects/Fineage/l2-unity/External/UEViewer/umodel"
fi

OUT="$ROOT/l2-unity/Assets/Resources/Data/Textures/$OUT_PACKAGE"
mkdir -p "$OUT"
WORK="$ROOT/.work/export-textures-$$"
mkdir -p "$WORK"

export_java_png() {
  local jar="${EXTRACTOR_JAR:-$ROOT/tools/interlude/L2TerrainExtractor/build/libs/l2terrain-1.0.0-all.jar}"
  if [[ ! -f "$jar" ]]; then
    echo "missing $jar; run: (cd tools/interlude/L2TerrainExtractor && gradle fatJar)" >&2
    exit 2
  fi
  java -cp "$jar" "$ROOT/tools/interlude/ExportNamedTextures.java" "$SOURCE_PATH" "$OUT" '*'
}

if [[ "${SKIP_UMODEL:-0}" != "1" ]]; then
  if [[ ! -f "$UMODEL" ]]; then
    echo "missing umodel at $UMODEL (set SKIP_UMODEL=1 for Java export only)" >&2
    exit 2
  fi
  REL="${SOURCE_PACKAGE}"
  EXPORT_DIR="$WORK/umodel-out"
  mkdir -p "$EXPORT_DIR"
  echo "umodel export $REL -> $EXPORT_DIR"
  docker run --rm --platform linux/amd64 \
    -v "$CLIENT:/client:ro" \
    -v "$EXPORT_DIR:/export" \
    -v "$UMODEL:/umodel:ro" \
    ubuntu:22.04 bash -lc 'apt-get update -qq && apt-get install -y -qq libpng16-16 libsdl2-2.0-0 >/dev/null && /umodel -path=/client -game=l2 -export -out=/export '"$REL"
  # umodel layout: /export/<Pkg>/Texture/<Name>.tga — flatten to OUT/<Name>.png
  python3 - "$EXPORT_DIR" "$OUT" <<'PY'
import sys
from pathlib import Path
from PIL import Image

export_dir = Path(sys.argv[1])
out_dir = Path(sys.argv[2])
tgass = sorted(export_dir.rglob("*.tga"))
if not tgass:
    raise SystemExit(f"no .tga under {export_dir}")
out_dir.mkdir(parents=True, exist_ok=True)
for tga in tgass:
    name = tga.stem + ".png"
    dest = out_dir / name
    with Image.open(tga) as im:
        im.save(dest, "PNG")
    print("WROTE", dest.name)
print("done", len(tgass), "textures")
PY
else
  export_java_png
fi

rm -rf "$WORK"
echo "exported $SOURCE_PACKAGE textures to $OUT"