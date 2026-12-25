#!/usr/bin/env bash
# Closes the #932 login-screen extraction gaps (Docs/LOBBY_LOGIN_EXTRACTION_AUDIT.md).
# Runs on a machine with the official Interlude client (Nikita's Mac).
# Everything lands in committed reference dirs; no original binaries are written
# to the repo.
#
# Usage:
#   L2_INTERLUDE_CLIENT_ROOT="$HOME/Downloads/L2_Interlude_Client/Lineage II" \
#     bash tools/interlude-extract/extract_login_lobby.sh [--only 4,5] [--skip 3]
#   bash tools/interlude-extract/extract_login_lobby.sh --place-only
#
# --place-only does not read the client. It copies assets already dumped under
# .work/lobby-extract into Unity. A file that is neither dumped nor already
# placed is an error naming the texture or the mesh and its package.
#
# Steps: 1=property dumps, 2=terrain quadvisibility, 3=BSP brushes,
#        4=Engine/UWindow .uc defaults, 5=sysstring-e.tsv,
#        6=texture pixels (java, no umodel), 7=G8 meshes (Docker umodel+Blender),
#        8=camera BSP zones (ZoneAtPoint). Writes Lobby.camera-zones.tsv.
#          A failed walk exits with ZoneAtPoint's status. L2 packages are
#          version 123, licensee 16..36 (Interlude ships 19 and 28).
#        9=l2_skies material chains (.props.txt via Docker umodel).
#        10=terrain heightmap BMP from the utx G16 that TerrainInfo.TerrainMap
#           names (ExportLevelHeight).
#
# Prerequisites (already needed by other extraction tools):
#   - Cruma 1.2.0+ (CRUMA_JAR or default ~/Tools/Cruma install) for steps 1-2
#   - java, javac, python3, dotnet (UScriptDump) for steps 1-4
#   - L2TerrainExtractor fat jar for steps 3+6. The task is fatJar.
#     gradle/wrapper/gradle-wrapper.jar is gitignored (*.jar), so a clean
#     checkout cannot run ./gradlew. Set L2TERRAIN_JAR to a built
#     l2terrain-*-all.jar, or install Gradle and the script runs `gradle fatJar`.
#   - l2encdec Darwin binary for step 5 (optional; step is skipped loudly if absent)
#   - steps 7 and 9: Docker + Blender on PATH + the umodel linux binary at
#     l2-unity/External/UEViewer/umodel. l2-unity/External/ is gitignored, so
#     the binary is never in the checkout. The script exits before any extract
#     step when 7 or 9 will run and the binary is missing. UE Viewer:
#     https://www.gildor.org/downloads — no native macOS arm64 build exists;
#     the linux/amd64 binary in Docker is the supported path on Apple Silicon.
#     Mesh .usx packages come from lobby_mesh_resolve.py (package_index), not
#     a hardcoded list.
set -euo pipefail
# Print this script's status on the way out. A caller that pipes into tee and
# then runs $(date) sees tee's status (0). The line below is the real code;
# with `set -o pipefail`, it is also ${PIPESTATUS[0]}.
trap 'status=$?; echo "extract_login_lobby exit=$status" >&2; exit "$status"' EXIT

ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
CLIENT="${L2_INTERLUDE_CLIENT_ROOT:-$HOME/Downloads/L2_Interlude_Client/Lineage II}"
WORLD="$ROOT/l2-unity/docs/interlude-ref/world"
WORK="$ROOT/.work/lobby-extract"

ONLY=""
SKIP=""
PLACE_ONLY=0
while [[ $# -gt 0 ]]; do
  case "$1" in
    --only) ONLY="$2"; shift 2 ;;
    --skip) SKIP="$2"; shift 2 ;;
    --place-only) PLACE_ONLY=1; shift ;;
    *) echo "ERROR: unknown arg '$1' (want --only a,b,c, --skip a,b,c, or --place-only)" >&2; exit 2 ;;
  esac
done

want_step() {
  case ",$ONLY," in *",$1,"*) ;; *) [[ -z "$ONLY" ]] || return 1 ;; esac
  case ",$SKIP," in *",$1,"*) return 1 ;; esac
  return 0
}

cruma_jar() {
  if [[ -n "${CRUMA_JAR:-}" ]]; then
    JAR="$CRUMA_JAR"
  elif [[ -f "$HOME/Tools/Cruma/Cruma.app/Contents/app/cruma.jar" ]]; then
    JAR="$HOME/Tools/Cruma/Cruma.app/Contents/app/cruma.jar"
    JAVA="${CRUMA_JAVA:-$HOME/Tools/Cruma/Cruma.app/Contents/runtime/Contents/Home/bin/java}"
  elif [[ -f "$HOME/Tools/Cruma/Cruma/lib/app/cruma.jar" ]]; then
    JAR="$HOME/Tools/Cruma/Cruma/lib/app/cruma.jar"
    JAVA="${CRUMA_JAVA:-$HOME/Tools/Cruma/Cruma/lib/runtime/bin/java}"
  else
    echo "ERROR: set CRUMA_JAR to cruma.jar (Cruma 1.2.0+)." >&2
    exit 2
  fi
  JAVA="${JAVA:-${CRUMA_JAVA:-java}}"
}

require_umodel() {
  UMODEL="$ROOT/l2-unity/External/UEViewer/umodel"
  if [[ ! -x "$UMODEL" ]]; then
    echo "ERROR: umodel linux binary missing at $UMODEL" >&2
    echo "l2-unity/External/ is gitignored, so a clean checkout does not contain it." >&2
    echo "Get UE Viewer (linux build) from https://www.gildor.org/downloads and" >&2
    echo "place the binary there. There is no official macOS arm64 build; the" >&2
    echo "linux/amd64 binary inside Docker is the supported path on Apple Silicon." >&2
    exit 2
  fi
  if ! command -v docker >/dev/null 2>&1; then
    echo "ERROR: docker is required to run the linux/amd64 umodel binary ($UMODEL)." >&2
    exit 2
  fi
}

if [[ "$PLACE_ONLY" -eq 1 ]]; then
  echo "== place dumped login assets (no client extract) =="
  python3 "$ROOT/tools/interlude-extract/place_login_assets.py" textures --src "$WORK/tex"
  python3 "$ROOT/tools/interlude-extract/place_login_assets.py" meshes --src "$WORK/mesh-export"
  python3 "$ROOT/tools/interlude-extract/place_login_assets.py" props --src "$WORK/props-export"
  exit 0
fi

if want_step 7 || want_step 9; then
  require_umodel
fi

if [[ ! -d "$CLIENT/maps" || ! -d "$CLIENT/system" ]]; then
  echo "ERROR: client not found at '$CLIENT' (need maps/ and system/)." >&2
  echo "Set L2_INTERLUDE_CLIENT_ROOT to the 'Lineage II' folder." >&2
  exit 2
fi
mkdir -p "$WORK/l2_lobby" "$WORK/decrypted"

if want_step 1; then
  echo "== [1/9] Property dumps: Lobby + lobby packages (gap G2) =="
  EXPORT_OUT="$WORLD/env" bash "$ROOT/tools/interlude-extract/export_client_packages.sh" -- \
    Lobby L2_Lobby_T l2_lobby Lobby_terrain_t l2_skies L2Font
fi

if want_step 2; then
  echo "== [2/9] Terrain QuadVisibilityBitmap sidecar for Lobby (gap G3) =="
  cruma_jar
  TOOL_DIR="$ROOT/tools/interlude-extract"
  javac --release 25 -proc:none -cp "$JAR" -d "$TOOL_DIR" \
    "$TOOL_DIR/ExportPackageProperties.java" \
    "$TOOL_DIR/MeshAnimationNotifyReader.java" \
    "$TOOL_DIR/DumpTerrainHoles.java"
  # DumpTerrainHoles writes the sidecar into <tsv-dir>/quadvisibility/, so emit
  # the tsv at world/ root and then move it next to the sidecar.
  "$JAVA" --enable-native-access=ALL-UNNAMED -Xmx4g -cp "$TOOL_DIR:$JAR" \
    DumpTerrainHoles "$CLIENT" "$WORLD/lobby-holes.tsv" Lobby
  mv "$WORLD/lobby-holes.tsv" "$WORLD/quadvisibility/lobby-holes.tsv"
  echo "sidecar -> $WORLD/quadvisibility/Lobby.quadvisibility.txt"
fi

l2_jar() {
  local dir="$ROOT/tools/interlude/L2TerrainExtractor"
  L2JAR="${L2TERRAIN_JAR:-}"
  if [[ -n "$L2JAR" && ! -f "$L2JAR" ]]; then
    echo "ERROR: L2TERRAIN_JAR is set but is not a file: $L2JAR" >&2
    exit 2
  fi
  if [[ -z "$L2JAR" ]]; then
    L2JAR="$(ls "$dir"/build/libs/*-all.jar 2>/dev/null | head -1 || true)"
  fi
  if [[ -z "$L2JAR" || ! -f "$L2JAR" ]]; then
    echo "L2TerrainExtractor fat jar missing — building (task fatJar)."
    if [[ -f "$dir/gradle/wrapper/gradle-wrapper.jar" ]]; then
      (cd "$dir" && ./gradlew fatJar --no-daemon)
    elif command -v gradle >/dev/null 2>&1; then
      (cd "$dir" && gradle fatJar --no-daemon)
    else
      echo "ERROR: cannot build L2TerrainExtractor." >&2
      echo "gradle/wrapper/gradle-wrapper.jar is not in the checkout (gitignored *.jar)," >&2
      echo "and there is no gradle on PATH. Build with the fatJar task." >&2
      echo "Set L2TERRAIN_JAR to a built l2terrain-*-all.jar," >&2
      echo "or install Gradle and run: (cd tools/interlude/L2TerrainExtractor && gradle fatJar)" >&2
      exit 2
    fi
    L2JAR="$(ls "$dir"/build/libs/*-all.jar 2>/dev/null | head -1 || true)"
  fi
  if [[ -z "$L2JAR" || ! -f "$L2JAR" ]]; then
    echo "ERROR: fatJar did not produce $dir/build/libs/*-all.jar" >&2
    echo "Set L2TERRAIN_JAR to the built jar if Gradle wrote it somewhere else." >&2
    exit 2
  fi
}

if want_step 3; then
  echo "== [3/9] BSP brushes (compiled LevelBsp + authored sky) of Lobby.unr (gap G4) =="
  l2_jar
  java -cp "$L2JAR" "$ROOT/tools/interlude/BrushDump.java" \
    "$CLIENT/maps/Lobby.unr" "$WORK/l2_lobby/brushes.authored.t3d"
  java -cp "$L2JAR" "$ROOT/tools/interlude/LevelBspDump.java" \
    "$CLIENT/maps/Lobby.unr" "$WORK/l2_lobby/level_bsp.t3d"
  python3 "$ROOT/tools/interlude/merge_level_bsp.py" \
    --authored "$WORK/l2_lobby/brushes.authored.t3d" \
    --compiled "$WORK/l2_lobby/level_bsp.t3d" \
    --keep-authored-exports \
    --out "$WORK/l2_lobby/brushes.t3d"
  cp "$WORK/l2_lobby/brushes.t3d" "$WORLD/env/Lobby.brushes.t3d"
  echo "brushes -> $WORLD/env/Lobby.brushes.t3d"
fi

if want_step 4; then
  echo "== [4/9] Class defaults: Engine.u + UWindow.u .uc dump (gap G1) =="
  # system/*.u is L2-encrypted (Lineage2Ver111/121 XOR header); UELib only reads
  # plain UPackage. decrypt_package_file strips the header and verifies the
  # 0x9E2A83C1 signature.
  python3 "$ROOT/tools/interlude-extract/decrypt.py" \
    "$CLIENT/system/Engine.u" "$WORK/decrypted/Engine.u"
  python3 "$ROOT/tools/interlude-extract/decrypt.py" \
    "$CLIENT/system/UWindow.u" "$WORK/decrypted/UWindow.u"
  dotnet run --project "$ROOT/tools/interlude-extract/UScriptDump" -- \
    "$WORK/decrypted/Engine.u" "$ROOT/l2-unity/docs/interlude-ref/scripts/Engine.u"
  dotnet run --project "$ROOT/tools/interlude-extract/UScriptDump" -- \
    "$WORK/decrypted/UWindow.u" "$ROOT/l2-unity/docs/interlude-ref/scripts/UWindow.u"
fi

if want_step 5; then
  echo "== [5/9] sysstring-e.dat captions (gap G7) =="
  L2ENCDEC="${L2ENCDEC:-$ROOT/tools/interlude-dat/l2encdec-bin/l2encdec-1.5.0-Darwin/l2encdec}"
  if [[ -x "$L2ENCDEC" ]]; then
    "$L2ENCDEC" -c decode -p 413 -l -o "$WORK/sysstring-e.dec" "$CLIENT/system/sysstring-e.dat"
    python3 "$ROOT/tools/ui-extract/dump_sysstring.py" "$WORK/sysstring-e.dec" \
      --out "$ROOT/l2-unity/docs/interlude-ref/dats/sysstring-e.tsv"
  else
    echo "WARN: l2encdec not found at $L2ENCDEC — skipping sysstring-e (set L2ENCDEC)." >&2
  fi
fi

if want_step 6; then
  echo "== [6/9] Texture pixels: l2_skies set, L2Font logos, H_M_05 (gaps G5/G6/G8) =="
  # ExportNamedTextures self-decrypts the package (Lineage2Ver XOR) and writes
  # PNGs — java + the l2terrain jar only, no umodel/Docker.
  l2_jar
  SKY_NAMES="$(python3 -c "import json; print(','.join(sorted({e['name'] for e in json.load(open('$WORLD/env/l2_skies.json'))['exports'] if e['class']=='Texture'})))")"
  if [[ -z "$SKY_NAMES" ]]; then
    echo "ERROR: no Texture exports in $WORLD/env/l2_skies.json — run step 1 first." >&2
    exit 2
  fi
  java -cp "$L2JAR" "$ROOT/tools/interlude/ExportNamedTextures.java" \
    "$CLIENT/textures/l2_skies.utx" "$WORK/tex/l2_skies" "$SKY_NAMES"
  java -cp "$L2JAR" "$ROOT/tools/interlude/ExportNamedTextures.java" \
    "$CLIENT/systextures/L2Font.utx" "$WORK/tex/L2Font" "start_logo-k,start_minilogo-k"
  java -cp "$L2JAR" "$ROOT/tools/interlude/ExportNamedTextures.java" \
    "$CLIENT/textures/Lobby_terrain_t.utx" "$WORK/tex/Lobby_terrain_t" "H_M_05"
  # PNGs land in Unity (Textures/l2_skies/*, Textures/lobby_terrain_t/H_M_05.png,
  # Data/UI/Assets/Login/start_logo-k.png + start_minilogo-k.png), .meta cloned
  # from existing siblings. Missing exports are ERRORs.
  python3 "$ROOT/tools/interlude-extract/place_login_assets.py" textures --src "$WORK/tex"
fi

if want_step 7; then
  echo "== [7/9] Lobby static meshes via umodel (Docker linux/amd64) + Blender =="
  # Packages come from Lobby.json package_index. Meshes whose FBX is already
  # under StaticMeshes/<package>/ are not exported again. A missing .usx names
  # the mesh and the package and stops before docker.
  PLAN_FILE="$WORK/mesh-plan.tsv"
  mkdir -p "$WORK"
  python3 "$ROOT/tools/interlude-extract/lobby_mesh_resolve.py" \
    --missing-fbx --client "$CLIENT" > "$PLAN_FILE"
  if [[ ! -s "$PLAN_FILE" ]]; then
    echo "every Lobby.json static mesh already has an FBX; nothing to export"
  else
    if ! command -v blender >/dev/null 2>&1; then
      echo "ERROR: blender not on PATH (need: blender -b -P tools/interlude/pskx_to_fbx_batch.py -- $WORK/mesh-export)." >&2
      exit 2
    fi
    INNER='apt-get update -qq && apt-get install -y -qq libpng16-16 libsdl2-2.0-0 >/dev/null'
    while IFS=$'\t' read -r pkg mesh usx; do
      [[ -z "${pkg:-}" ]] && continue
      echo "export mesh $mesh from package $pkg ($usx)"
      INNER="$INNER && /umodel -path=/client -game=l2 -export -out=/export $(printf '%q' "$usx") $(printf '%q' "$mesh")"
    done < "$PLAN_FILE"
    mkdir -p "$WORK/mesh-export"
    docker run --rm --platform linux/amd64 \
      -v "$CLIENT:/client:ro" \
      -v "$WORK/mesh-export:/export" \
      -v "$UMODEL:/umodel:ro" \
      ubuntu:22.04 bash -lc "$INNER"
    blender -b -P "$ROOT/tools/interlude/pskx_to_fbx_batch.py" -- "$WORK/mesh-export"
  fi
  python3 "$ROOT/tools/interlude-extract/place_login_assets.py" meshes --src "$WORK/mesh-export"
fi

if want_step 8; then
  echo "== [8/9] Camera BSP zones (UModel point-zone query) =="
  # Lobby.camera-zones.tsv is this step's output. ZoneAtPoint names the model
  # or the actor when the walk fails and does not invent a zone. The status is
  # captured before any later command so the script exits with ZoneAtPoint's code.
  l2_jar
  set +e
  java -cp "$L2JAR" "$ROOT/tools/interlude/ZoneAtPoint.java" \
    "$CLIENT/maps/Lobby.unr" "$WORLD/env/Lobby.camera-zones.tsv"
  zone_status=$?
  set -e
  if [[ "$zone_status" -ne 0 ]]; then
    echo "ERROR: ZoneAtPoint exited $zone_status. Lobby.camera-zones.tsv was not written." >&2
    exit "$zone_status"
  fi
  if [[ ! -f "$WORLD/env/Lobby.camera-zones.tsv" ]]; then
    echo "ERROR: ZoneAtPoint exited 0 but did not write $WORLD/env/Lobby.camera-zones.tsv" >&2
    exit 2
  fi
  echo "camera zones -> $WORLD/env/Lobby.camera-zones.tsv"
fi

if want_step 9; then
  echo "== [9/9] l2_skies material chains (.props.txt, Docker umodel) =="
  # The skybox brushes reference L2_Skies.Shaders.* chains (Cloud_Final,
  # HazeRing_Final, SkybackgroundColor + TexPanner/TexRotator/TexOscillator
  # modifiers). The runtime material path reads umodel-format .props.txt;
  # only l2_skies is missing them (L2_Lobby_T has no material exports,
  # Lobby_terrain_t only Palettes, FX_E_T WaterShader01 already committed).
  docker run --rm --platform linux/amd64 \
    -v "$CLIENT:/client:ro" \
    -v "$WORK/props-export:/export" \
    -v "$UMODEL:/umodel:ro" \
    ubuntu:22.04 bash -lc 'sed -i -e "s|http://archive.ubuntu.com/ubuntu|http://azure.archive.ubuntu.com/ubuntu|g" -e "s|http://security.ubuntu.com/ubuntu|http://azure.archive.ubuntu.com/ubuntu|g" /etc/apt/sources.list && apt-get update -qq && apt-get install -y -qq libpng16-16 libsdl2-2.0-0 >/dev/null && \
      /umodel -path=/client -game=l2 -export -out=/export/l2_skies textures/l2_skies.utx'
  python3 "$ROOT/tools/interlude-extract/place_login_assets.py" props --src "$WORK/props-export"
fi

if want_step 10; then
  echo "== [10/10] Terrain heightmap: the G16 Lobby's TerrainInfo.TerrainMap names =="
  # ExportLevelHeight resolves TerrainMap (import Lobby_terrain_t.Height) to
  # its utx export and writes mip0 as g16.raw. The BMP is written from that
  # raw, so the terrain mesh follows the client's heights.
  l2_jar
  java -cp "$L2JAR" "$ROOT/tools/interlude/ExportLevelHeight.java" \
    "$CLIENT" "$CLIENT/maps/Lobby.unr" "$WORK/height"
  python3 - "$WORK/height" "$ROOT" <<'PY'
import json, sys
from pathlib import Path
work, root = Path(sys.argv[1]), Path(sys.argv[2])
sys.path.insert(0, str(root / "tools/interlude"))
from prepare_interlude_tile import write_height_bmp
owner = json.loads((work / "owner.json").read_text())
if owner["group"]:
    raise SystemExit(f"ERROR: TerrainMap {owner['reference']} has group {owner['group']}; "
                     "the Unity path Height.<name>.bmp has no slot for it")
tex_root = root / "l2-unity/Assets/Resources/Data/Textures"
dirs = [d for d in tex_root.iterdir() if d.is_dir() and d.name.lower() == owner["package"].lower()]
if len(dirs) != 1:
    raise SystemExit(f"ERROR: TerrainMap package {owner['package']} matches {len(dirs)} dirs under {tex_root}")
bmp = dirs[0] / f"Height.{owner['name']}.bmp"
write_height_bmp(work / owner["g16"], bmp)
print(f"heightmap {owner['reference']} sha256 {owner['g16_sha256']} -> {bmp}")
PY
fi

cat <<EOF

Done. Commit the new reference dumps and assets:
  git add l2-unity/docs/interlude-ref/world/env \\
          l2-unity/docs/interlude-ref/world/env/Lobby.camera-zones.tsv \\
          l2-unity/docs/interlude-ref/world/quadvisibility \\
          l2-unity/docs/interlude-ref/scripts/Engine.u \\
          l2-unity/docs/interlude-ref/scripts/UWindow.u \\
          l2-unity/docs/interlude-ref/dats/sysstring-e.tsv \\
          l2-unity/Assets/Resources/Data/Textures/l2_skies \\
          l2-unity/Assets/Resources/Data/Textures/lobby_terrain_t/H_M_05.png* \\
          l2-unity/Assets/Resources/Data/Textures/lobby_terrain_t/Height.Height.bmp \\
          l2-unity/Assets/Resources/Data/UI/Assets/Login/start_logo-k.png* \\
          l2-unity/Assets/Resources/Data/UI/Assets/Login/start_minilogo-k.png* \\
          l2-unity/Assets/Resources/Data/StaticMeshes/<package> \\
          l2-unity/Assets/Resources/Data/Textures/l2_skies
  (work-dir sidecars under .work/lobby-extract are build inputs, not committed.)
EOF
