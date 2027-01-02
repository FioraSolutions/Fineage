#!/usr/bin/env bash
# Import retail Interlude music/ → FMOD assets, rebuild Music.bank (FMOD Studio), refresh event TSV.
set -euo pipefail
repo_root="$(cd "$(dirname "$0")/.." && pwd)"
cd "$repo_root"

client_root="${FINEAGE_L2_CLIENT:-${L2_INTERLUDE_CLIENT:-$HOME/Downloads/L2_Interlude_Client/Lineage II}}"
music_dir="${client_root%/}/music"
if [[ ! -d "$music_dir" ]]; then
  echo "rebuild-interlude-music: missing $music_dir — install full Interlude client music/ first." >&2
  exit 1
fi

python3 tools/interlude-extract/import_interlude_music_ogg.py --client-root "$client_root"
python3 tools/interlude-extract/scaffold_fmod_music_events.py
fspro="$repo_root/l2-unity-fmod/l2-unity-fmod.fspro"
fmodstudiocl="/Applications/FMOD Studio.app/Contents/MacOS/fmodstudiocl"
if [[ ! -x "$fmodstudiocl" ]]; then
  echo "rebuild-interlude-music: install FMOD Studio and rebuild Music.bank manually, then run:" >&2
  echo "  python3 tools/interlude-extract/build_official_music_bank_events.py --write" >&2
  exit 2
fi
"$fmodstudiocl" -build -banks Music "$fspro"
cp -f "$repo_root/l2-unity-fmod/Build/Desktop/Music.bank" "$repo_root/l2-unity/Assets/StreamingAssets/Music.bank"
python3 tools/interlude-extract/build_official_music_bank_events.py --write
python3 tools/interlude-extract/build_official_music_bank_events.py --audit
echo "rebuild-interlude-music: done"