#!/usr/bin/env python3
"""The UE2 material indexes must describe the tree, not a past state of it.

ue2-props-index.tsv maps a material to its committed *.props.txt, ue2-texture-index.tsv maps a
UE2 texture to its Resources path. The runtime and the editor importers resolve through them,
so a row that points nowhere, a row in the wrong kind folder or a duplicated row turns into a
wrong material at runtime. Paths are checked against `git ls-files`, so the test needs no
checkout of the image files (the repo may be a sparse checkout).
"""
from __future__ import annotations

import subprocess
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
RES = "l2-unity/Assets/Resources/"
META = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials"
TEXTURE_EXTS = (".png", ".tga", ".bmp", ".jpg", ".dds")


def tracked() -> set[str]:
    out = subprocess.check_output(["git", "ls-files", "l2-unity/Assets/Resources"], cwd=REPO, text=True)
    return set(out.splitlines())


def rows(name: str) -> list[list[str]]:
    lines = (META / name).read_text(encoding="utf-8").splitlines()
    return [line.split("\t") for line in lines[1:] if line]


class Ue2IndexTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls) -> None:
        cls.files = tracked()

    def test_props_index_rows_point_at_committed_props_in_their_kind_folder(self) -> None:
        problems = []
        for package, name, kind, root, resource_path in rows("ue2-props-index.tsv"):
            if RES + resource_path + ".txt" not in self.files:
                problems.append(f"{package}/{name}: {resource_path}.txt is not committed")
            if resource_path.split("/")[-2] != kind:
                problems.append(f"{package}/{name}: kind {kind} but folder {resource_path.split('/')[-2]}")
            if resource_path.split("/")[1] != root:
                problems.append(f"{package}/{name}: root {root} but path {resource_path}")
        self.assertEqual([], problems[:20], f"{len(problems)} bad rows")

    def test_props_index_rows_are_unique(self) -> None:
        paths = [r[4].lower() for r in rows("ue2-props-index.tsv")]
        self.assertEqual(len(paths), len(set(paths)), "a props path is listed twice")

    def test_texture_index_rows_point_at_a_committed_texture(self) -> None:
        problems = [
            f"{name} ({package}): no {resource_path}.<img> committed"
            for name, package, resource_path in rows("ue2-texture-index.tsv")
            if not any(RES + resource_path + ext in self.files for ext in TEXTURE_EXTS)
        ]
        self.assertEqual([], problems[:20], f"{len(problems)} bad rows")

    def test_texture_index_rows_are_unique(self) -> None:
        keys = [tuple(r) for r in rows("ue2-texture-index.tsv")]
        self.assertEqual(len(keys), len(set(keys)), "a texture row is listed twice")


if __name__ == "__main__":
    unittest.main()
