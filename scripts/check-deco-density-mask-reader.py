#!/usr/bin/env python3
"""CI guard for #2016: DecoLayer density masks must come from grayscale RGB, never PNG alpha alone.

The shared reader lives in ``L2DecoMapReader``; bake/CLI must call it via ``L2DecoMapPngIo`` /
``L2DecoArchiveBakeCore.ReadGrayscaleMaskFile``.
"""
from __future__ import annotations

import re
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
READER = REPO / "l2-unity/Assets/Scripts/Fineage.Domain/World/L2DecoMapReader.cs"
BAKE_CORE = REPO / "l2-unity/Assets/Scripts/Fineage.Domain/World/L2DecoArchiveBakeCore.cs"
DOMAIN_DECO = REPO / "l2-unity/Assets/Scripts/Fineage.Domain/World"

FORBIDDEN_BAKE = re.compile(
    r"(?:ReadAlpha|pixels\s*\[[^\]]+\]\s*\.\s*a\b|GetPixel\w*\([^)]*\)\s*\.\s*a\b)",
    re.MULTILINE,
)


def main() -> int:
  errors: list[str] = []
  if not READER.is_file():
    errors.append(f"missing {READER.relative_to(REPO)}")
  else:
    text = READER.read_text(encoding="utf-8")
    if "GrayscaleMaskSample" not in text:
      errors.append(f"{READER.relative_to(REPO)}: missing GrayscaleMaskSample")
    if "PackTopDownGrayscaleMask" not in text:
      errors.append(f"{READER.relative_to(REPO)}: missing PackTopDownGrayscaleMask")
    if re.search(r"return\s+a\s*;", text):
      errors.append(f"{READER.relative_to(REPO)}: must not return alpha as mask")
    if "Never uses" not in text and ".a" not in text:
      pass  # doc documents alpha exclusion

  if not BAKE_CORE.is_file():
    errors.append(f"missing {BAKE_CORE.relative_to(REPO)}")
  else:
    core = BAKE_CORE.read_text(encoding="utf-8")
    if "ReadGrayscaleMaskFile" not in core:
      errors.append(f"{BAKE_CORE.relative_to(REPO)}: must use ReadGrayscaleMaskFile for density")
    if "PackTopDownGrayscaleMask" not in core:
      errors.append(f"{BAKE_CORE.relative_to(REPO)}: must pack masks through L2DecoMapReader")

  for path in sorted(DOMAIN_DECO.glob("L2Deco*.cs")):
    rel = path.relative_to(REPO).as_posix()
    body = path.read_text(encoding="utf-8")
    for m in FORBIDDEN_BAKE.finditer(body):
      snippet = m.group(0).replace("\n", " ")
      errors.append(f"{rel}: forbidden density alpha read `{snippet}`")

  if errors:
    print("check-deco-density-mask-reader failed:", file=sys.stderr)
    for line in errors:
      print(f"  - {line}", file=sys.stderr)
    return 1
  print("check-deco-density-mask-reader: ok")
  return 0


if __name__ == "__main__":
  raise SystemExit(main())