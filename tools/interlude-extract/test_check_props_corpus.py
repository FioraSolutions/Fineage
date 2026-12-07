#!/usr/bin/env python3
"""check_props_corpus must name the exact material and field that drifted."""
from __future__ import annotations

import contextlib
import io
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import check_props_corpus as chk  # noqa: E402

LEAF_TRUE = "Diffuse = Texture'tree.msleaf1'\nTwoSided = true\nZWrite = true\nAlphaTest = true\nAlphaRef = 10\n"
LEAF_FALSE = "Diffuse = Texture'Tree.msleaf1'\nTwoSided = false\nZWrite = false\nAlphaTest = true\nAlphaRef = 10\n"


def write(root: Path, rel: str, text: str) -> None:
    p = root / rel
    p.parent.mkdir(parents=True, exist_ok=True)
    p.write_text(text, encoding="utf-8")


def run(src: Path, corpus: Path, *extra: str) -> tuple[int, str, str]:
    err, out = io.StringIO(), io.StringIO()
    with contextlib.redirect_stderr(err), contextlib.redirect_stdout(out):
        rc = chk.main(["--src", str(src), "--corpus", str(corpus), *extra])
    return rc, err.getvalue(), out.getvalue()


class CheckPropsCorpusTests(unittest.TestCase):
    def setUp(self) -> None:
        self._tmp = tempfile.TemporaryDirectory()
        self.src = Path(self._tmp.name) / "src"
        self.corpus = Path(self._tmp.name) / "corpus"
        self.corpus.mkdir()
        self.addCleanup(self._tmp.cleanup)

    def test_identical_passes_across_class_folders_and_case(self) -> None:
        write(self.src, "speaking_tree_t/Shader/msleaf1_1.props.txt", LEAF_TRUE)
        write(self.corpus, "Speaking_Tree_T/Shader/msleaf1_1.props.txt", LEAF_TRUE)
        rc, err, _ = run(self.src, self.corpus)
        self.assertEqual(rc, 0, err)

    def test_hand_edited_fields_are_named(self) -> None:
        write(self.src, "speaking_tree_t/Shader/msleaf1_1.props.txt", LEAF_TRUE)
        write(self.corpus, "speaking_tree_t/Shader/msleaf1_1.props.txt", LEAF_FALSE)
        rc, err, _ = run(self.src, self.corpus)
        self.assertEqual(rc, 1)
        for field in ("TwoSided", "ZWrite", "Diffuse"):
            self.assertIn(f"speaking_tree_t/msleaf1_1.props.txt {field}", err)
        self.assertNotIn("AlphaRef", err)

    def test_committed_file_without_original_is_an_error(self) -> None:
        write(self.src, "speaking_tree_t/Shader/msleaf1_1.props.txt", LEAF_TRUE)
        write(self.corpus, "speaking_tree_t/Shader/msleaf1_1.props.txt", LEAF_TRUE)
        write(self.corpus, "speaking_tree_t/Shader/invented.props.txt", LEAF_TRUE)
        rc, err, _ = run(self.src, self.corpus)
        self.assertEqual(rc, 1)
        self.assertIn("invented.props.txt: committed file has no original", err)

    def test_partial_export_skips_only_missing_originals(self) -> None:
        write(self.src, "speaking_tree_t/Shader/msleaf1_1.props.txt", LEAF_TRUE)
        write(self.corpus, "speaking_tree_t/Shader/msleaf1_1.props.txt", LEAF_FALSE)
        write(self.corpus, "speaking_tree_t/Shader/not_in_subset.props.txt", LEAF_TRUE)
        rc, err, _ = run(self.src, self.corpus, "--partial")
        self.assertEqual(rc, 1)
        self.assertIn("msleaf1_1.props.txt TwoSided", err)
        self.assertNotIn("not_in_subset", err)

    def test_export_may_hold_more_than_the_corpus(self) -> None:
        write(self.src, "speaking_tree_t/Shader/msleaf1_1.props.txt", LEAF_TRUE)
        write(self.src, "speaking_tree_t/Shader/other.props.txt", LEAF_FALSE)
        write(self.src, "speaking_tree_t/Shader/._other.props.txt", "\x00junk")
        write(self.src, "other_pkg/Shader/x.props.txt", LEAF_FALSE)
        write(self.corpus, "speaking_tree_t/Shader/msleaf1_1.props.txt", LEAF_TRUE)
        rc, err, _ = run(self.src, self.corpus)
        self.assertEqual(rc, 0, err)
        rc, err, _ = run(self.src, self.corpus, "--require-all")
        self.assertEqual(rc, 1)
        self.assertIn("other.props.txt: in the export but not in the corpus", err)

    def test_corpus_package_missing_from_export_is_reported_not_silent(self) -> None:
        write(self.src, "a_pkg/Shader/x.props.txt", LEAF_TRUE)
        write(self.corpus, "a_pkg/Shader/x.props.txt", LEAF_TRUE)
        write(self.corpus, "b_pkg/Shader/y.props.txt", LEAF_TRUE)
        rc, err, out = run(self.src, self.corpus)
        self.assertEqual(rc, 0, err)
        self.assertIn("b_pkg", out)
        rc, err, _ = run(self.src, self.corpus, "--packages", "b_pkg")
        self.assertEqual(rc, 1)
        self.assertIn("package b_pkg: not in the export", err)

    def test_textures_props_outside_the_umodel_class_folder_is_a_layout_error(self) -> None:
        write(self.src, "speaking_tree_t/Shader/msleaf1_1.props.txt", LEAF_TRUE)
        write(self.corpus, "speaking_tree_t/Materials/msleaf1_1.props.txt", LEAF_TRUE)
        rc, err, _ = run(self.src, self.corpus)
        self.assertEqual(rc, 1)
        self.assertIn("LAYOUT speaking_tree_t/msleaf1_1.props.txt: committed at Materials/msleaf1_1.props.txt, "
                      "canonical Textures path is Shader/msleaf1_1.props.txt", err)

    def test_systextures_are_checked_flat_in_materials(self) -> None:
        sys_root = Path(self._tmp.name) / "SysTextures"
        write(self.src, "LineageNpcsTexEV/Shader/Body/npc_a.props.txt", LEAF_TRUE)
        write(sys_root, "LineageNpcsTexEV/Materials/npc_a.props.txt", LEAF_TRUE)
        rc, err, out = run(self.src, sys_root)
        self.assertEqual(rc, 0, err)
        self.assertIn("checked 1", out)
        write(sys_root, "LineageNpcsTexEV/Shader/npc_a.props.txt", LEAF_TRUE)
        (sys_root / "LineageNpcsTexEV/Materials/npc_a.props.txt").unlink()
        rc, err, _ = run(self.src, sys_root)
        self.assertEqual(rc, 1)
        self.assertIn("canonical SysTextures path is Materials/npc_a.props.txt", err)

    def test_systextures_field_drift_is_named(self) -> None:
        sys_root = Path(self._tmp.name) / "SysTextures"
        write(self.src, "FDwarf/Shader/fd_a.props.txt", LEAF_TRUE)
        write(sys_root, "FDwarf/Materials/fd_a.props.txt", LEAF_FALSE)
        rc, err, _ = run(self.src, sys_root)
        self.assertEqual(rc, 1)
        self.assertIn("DIFF FDwarf/fd_a.props.txt TwoSided", err)


if __name__ == "__main__":
    unittest.main()
