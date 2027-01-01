#!/usr/bin/env bash
set -euo pipefail
REPO="$(cd "$(dirname "$0")/../.." && pwd)"
TILE="${FINEAGE_INTERLUDE_TILE:-22_22}"
CLIENT="${L2_INTERLUDE_CLIENT_ROOT:-}"
if [[ -z "$CLIENT" ]]; then
  echo "Set L2_INTERLUDE_CLIENT_ROOT to your Lineage II client folder." >&2
  exit 1
fi
EXPORT="${L2_UMODEL_EXPORT_DIR:-$REPO/.work/umodel-export-$TILE}"
UMODEL="${FINEAGE_UMODEL_BINARY:-$REPO/l2-unity/External/UEViewer/umodel}"
if [[ ! -f "$UMODEL" || ! -x "$UMODEL" ]]; then
  echo "ERROR: umodel binary is not an executable file: $UMODEL (run run_mac_tile_bake.sh meshes after ensure_umodel)" >&2
  exit 1
fi
STATIC_JSON="$REPO/.work/interlude-extract/$TILE/staticmeshes.json"
REPO_SM="$REPO/l2-unity/Assets/Resources/Data/StaticMeshes"

mkdir -p "$EXPORT"
if [[ ! -f "$STATIC_JSON" ]]; then
  echo "Missing $STATIC_JSON — run Phase A (prepare_interlude_tile / L2TerrainExtractor) first." >&2
  exit 1
fi
export REPO EXPORT CLIENT STATIC_JSON REPO_SM FINEAGE_UMODEL_BINARY="$UMODEL"

python3 <<'PY'
import json, os, subprocess
from pathlib import Path
repo = Path(os.environ["REPO"])
export = Path(os.environ["EXPORT"])
client = Path(os.environ["CLIENT"])
umodel = Path(os.environ.get("FINEAGE_UMODEL_BINARY", repo / "l2-unity/External/UEViewer/umodel"))
if not umodel.is_file():
    raise SystemExit(f"umodel must be a file: {umodel}")
static_json = Path(os.environ["STATIC_JSON"])
repo_sm = Path(os.environ["REPO_SM"])
data = json.loads(static_json.read_text())
pkgs = sorted({m["package"] for m in data["staticMeshes"]})
usx_names = []
for pkg in pkgs:
    for cand in (f"{pkg}.usx", f"{pkg}.USX"):
        if (client / "staticmeshes" / cand).is_file():
            usx_names.append(cand)
            break
    else:
        print("skip missing usx", pkg)
if usx_names:
    inner = "apt-get update -qq && apt-get install -y -qq libpng16-16 libsdl2-2.0-0 >/dev/null\n"
    for name in usx_names:
        inner += f'/umodel -path=/client -game=l2 -export -out=/export staticmeshes/{name}\n'
    print("umodel packages:", len(usx_names))
    subprocess.run([
        "docker", "run", "--rm", "--platform", "linux/amd64",
        "-v", f"{client}:/client:ro",
        "-v", f"{export}:/export",
        "-v", f"{umodel}:/umodel:ro",
        "ubuntu:22.04", "bash", "-lc", inner,
    ], check=True)
# Do not symlink committed FBX into the export tree: fresh umodel .props.txt must pair with
# blender-generated FBX from this export's .pskx (symlinks caused Materials[] != submesh count).
print("done export root", export)
PY
