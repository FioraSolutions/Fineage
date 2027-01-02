"""Skill-wave import helpers; GUID preservation lives in scripts/lib/asset_import_policy.py."""
from __future__ import annotations

import sys
import uuid
from pathlib import Path

_REPO = Path(__file__).resolve().parents[2]
_LIB = _REPO / "scripts" / "lib"
if str(_LIB) not in sys.path:
    sys.path.insert(0, str(_LIB))

from asset_import_policy import (  # noqa: E402
    prior_audio_meta_guid,
    read_unity_meta_guid,
    set_unity_meta_guid,
    write_audio_meta_preserving_guid,
)

AUDIO_META = """fileFormatVersion: 2
guid: {guid}
AudioImporter:
  externalObjects: {{}}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: 0
    sampleRateSetting: 0
    sampleRateOverride: 44100
    compressionFormat: 1
    quality: 1.0
    conversionMode: 0
    preloadAudioData: 0
  platformSettingOverrides: {{}}
  forceToMono: 0
  normalize: 1
  loadInBackground: 0
  ambisonic: 0
  3D: 1
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""

FOLDER_META = """fileFormatVersion: 2
guid: {guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


def read_meta_guid(meta_path: Path) -> str | None:
    return read_unity_meta_guid(meta_path)


def set_meta_guid(meta_text: str, guid: str) -> str:
    return set_unity_meta_guid(meta_text, guid)


def write_audio_meta(audio_path: Path) -> None:
    write_audio_meta_preserving_guid(audio_path, default_template=AUDIO_META)


def ensure_folder_meta(dirpath: Path) -> None:
    dirpath.mkdir(parents=True, exist_ok=True)
    meta = dirpath.with_name(dirpath.name + ".meta")
    if not meta.is_file():
        meta.write_text(FOLDER_META.format(guid=uuid.uuid4().hex), encoding="utf-8")


__all__ = [
    "ensure_folder_meta",
    "prior_audio_meta_guid",
    "read_meta_guid",
    "set_meta_guid",
    "write_audio_meta",
]