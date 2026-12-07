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


class CheckPropsCorpusTests(unittest.TestCase):
    def run_check(self, export_text: str | None, corpus_text: str | None) -> tuple[int, str]:
        with tempfile.TemporaryDirectory() as tmp:
            src, corpus = Path(tmp) / "src", Path(tmp) / "corpus"
            corpus.mkdir()
            write(src, "speaking_tree_t/Shader/msleaf1_1.props.txt", export_text or "")
            (corpus / "Speaking_Tree_T").mkdir()
            if corpus_text is not None:
                # different group folder on purpose: matching is by package + name
                write(corpus, "Speaking_Tree_T/Materials/msleaf1_1.props.txt", corpus_text)
            err = io.StringIO()
            with contextlib.redirect_stderr(err), contextlib.redirect_stdout(io.StringIO()):
                rc = chk.main(["--src", str(src), "--corpus", str(corpus)])
            return rc, err.getvalue()

    def test_identical_passes_across_group_folders_and_case(self) -> None:
        rc, err = self.run_check(LEAF_TRUE, LEAF_TRUE)
        self.assertEqual(rc, 0, err)

    def test_hand_edited_fields_are_named(self) -> None:
        rc, err = self.run_check(LEAF_TRUE, LEAF_FALSE)
        self.assertEqual(rc, 1)
        for field in ("TwoSided", "ZWrite", "Diffuse"):
            self.assertIn(f"speaking_tree_t/msleaf1_1.props.txt {field}", err)
        self.assertNotIn("AlphaRef", err)

    def test_partial_export_ignores_corpus_only_files(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            src, corpus = Path(tmp) / "src", Path(tmp) / "corpus"
            write(src, "speaking_tree_t/Shader/msleaf1_1.props.txt", LEAF_TRUE)
            write(corpus, "speaking_tree_t/Shader/msleaf1_1.props.txt", LEAF_TRUE)
            write(corpus, "speaking_tree_t/Shader/other.props.txt", LEAF_FALSE)
            with contextlib.redirect_stderr(io.StringIO()), contextlib.redirect_stdout(io.StringIO()):
                strict = chk.main(["--src", str(src), "--corpus", str(corpus)])
                partial = chk.main(["--src", str(src), "--corpus", str(corpus), "--partial"])
        self.assertEqual(strict, 1)
        self.assertEqual(partial, 0)

    def test_missing_corpus_file_is_an_error(self) -> None:
        rc, err = self.run_check(LEAF_TRUE, None)
        self.assertEqual(rc, 1)
        self.assertIn("not in corpus", err)


if __name__ == "__main__":
    unittest.main()
