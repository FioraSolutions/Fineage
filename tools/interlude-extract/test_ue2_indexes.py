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
TEXTURE_EXTS = (".png", ".tga", ".bmp", ".jpg", ".dds", ".cubemap")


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
        for package, name, kind, group, root, resource_path in rows("ue2-props-index.tsv"):
            if RES + resource_path + ".txt" not in self.files:
                problems.append(f"{package}/{name}: {resource_path}.txt is not committed")
            parts = resource_path.split("/")
            if len(parts) == 5:
                path_kind, path_group = parts[3], ""
            elif len(parts) == 6:
                path_kind, path_group = parts[3], parts[4]
            else:
                problems.append(f"{package}/{name}: unexpected resourcePath depth {resource_path}")
                continue
            if path_kind != kind:
                problems.append(f"{package}/{name}: kind {kind} but folder {path_kind}")
            if path_group != (group or ""):
                problems.append(f"{package}/{name}: group {group!r} but folder {path_group!r}")
            if parts[1] != root:
                problems.append(f"{package}/{name}: root {root} but path {resource_path}")
        self.assertEqual([], problems[:20], f"{len(problems)} bad rows")

    def test_props_index_rows_are_unique(self) -> None:
        paths = [r[5].lower() for r in rows("ue2-props-index.tsv")]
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

    def test_committed_world_mat_rows_have_matching_props_index_package(self) -> None:
        props_keys = {(r[0].lower(), r[1].lower()) for r in rows("ue2-props-index.tsv") if r[2] == "Shader"}
        texture_keys = {(r[1].lower(), r[0].lower()) for r in rows("ue2-texture-index.tsv")}
        committed = META / "staticmesh-material-committed-mat.tsv"
        if not committed.is_file():
            self.skipTest("no committed-mat index")
        problems = []
        for line in committed.read_text(encoding="utf-8").splitlines()[1:]:
            if not line.strip():
                continue
            pkg, shader, mat = line.split("\t")
            key = (pkg.lower(), shader.lower())
            if key in props_keys or key in texture_keys:
                continue
            problems.append(
                f"{pkg}.{shader}: no Shader row in ue2-props-index.tsv and no ue2-texture-index row (mat {mat})"
            )
        self.assertEqual([], problems[:20], f"{len(problems)} committed rows missing props/texture index")


if __name__ == "__main__":
    unittest.main()
