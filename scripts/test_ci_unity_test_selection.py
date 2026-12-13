#!/usr/bin/env python3
"""Unit tests for scripts/ci-unity-test-selection.py (synthetic asmdef trees, no Unity needed)."""
from __future__ import annotations

import importlib.util
import json
import os
import tempfile
import unittest
from pathlib import Path

spec = importlib.util.spec_from_file_location("sel", Path(__file__).with_name("ci-unity-test-selection.py"))
sel = importlib.util.module_from_spec(spec)
spec.loader.exec_module(sel)

NUNIT = "using NUnit.Framework;\npublic class T { [Test] public void A() {} }\n"
SCANNER = 'using NUnit.Framework;\npublic class S { [Test] public void A() { var f = "*.cs"; } }\n'


def asmdef(name, refs=(), editor=False, auto=True, test=False):
    d = {"name": name, "references": list(refs), "autoReferenced": auto,
         "includePlatforms": ["Editor"] if editor else []}
    if test:
        d["optionalUnityReferences"] = ["TestAssemblies"]
    return json.dumps(d)


def build(tmp: Path, files: dict[str, str]) -> Path:
    for rel, text in files.items():
        p = tmp / rel
        p.parent.mkdir(parents=True, exist_ok=True)
        p.write_text(text, encoding="utf-8")
    return tmp


A = "l2-unity/Assets"
BASE = {
    f"{A}/Scripts/Lib.Domain/Lib.Domain.asmdef": asmdef("Lib.Domain"),
    f"{A}/Scripts/Lib.Game/Lib.Game.asmdef": asmdef("Lib.Game", ["Lib.Domain"]),
    f"{A}/Scripts/Lib.Leaf/Lib.Leaf.asmdef": asmdef("Lib.Leaf", ["Lib.Domain"], auto=False),
    f"{A}/Tests/EditMode/Lib.Tests.asmdef": asmdef("Lib.Tests", ["Lib.Game"], editor=True, auto=False, test=True),
    f"{A}/Tests/EditMode/FooTests.cs": NUNIT,
    f"{A}/Editor/EditModeTests/BarTests.cs": NUNIT,
    f"{A}/Scripts/Plain/Thing.cs": "class Thing {}",
}


class Selection(unittest.TestCase):
    def run_pr(self, files, changed, head="agent1/x", labels=(), body="", extra_env=None):
        with tempfile.TemporaryDirectory() as t:
            repo = build(Path(t), {**BASE, **files})
            old = dict(os.environ)
            os.environ.update(extra_env or {})
            try:
                return sel.decide(repo, "pull_request",
                                  {"head_ref": head, "labels": list(labels), "body": body, "changed": changed})
            finally:
                os.environ.clear()
                os.environ.update(old)

    NO_SCAN = {"FINEAGE_SELECTION_KEEP_SOURCE_SCANNERS": "false"}

    def test_push_is_full(self):
        with tempfile.TemporaryDirectory() as t:
            d = sel.decide(build(Path(t), BASE), "push", {})
        self.assertEqual((d["mode"], d["custom_parameters"]), ("full", ""))

    def test_assembly_csharp_only_selects_predefined_editor_tests(self):
        d = self.run_pr({}, [f"{A}/Scripts/Plain/Thing.cs"])
        self.assertEqual(d["mode"], "affected")
        self.assertEqual(d["custom_parameters"], "-assemblyNames Assembly-CSharp-Editor")

    def test_test_only_change_selects_that_assembly(self):
        d = self.run_pr({}, [f"{A}/Tests/EditMode/FooTests.cs", f"{A}/Tests/EditMode/FooTests.cs.meta"])
        self.assertEqual(d["custom_parameters"], "-assemblyNames Lib.Tests")

    def test_domain_change_reaches_everything_so_full(self):
        d = self.run_pr({f"{A}/Scripts/Lib.Domain/X.cs": "class X {}"}, [f"{A}/Scripts/Lib.Domain/X.cs"])
        self.assertEqual(d["mode"], "full")
        self.assertIn("all 2 test assemblies", d["reason"])

    def test_non_auto_referenced_leaf_not_seen_by_predefined(self):
        # Lib.Leaf is autoReferenced=false: nothing depends on it → no test assembly sees it → full, never skip.
        d = self.run_pr({}, [f"{A}/Scripts/Lib.Leaf/Leaf.cs"])
        self.assertEqual(d["mode"], "full")
        self.assertIn("never skip", d["reason"])

    def test_unmappable_paths_fall_back_to_full(self):
        for path in ("l2-unity/ProjectSettings/ProjectSettings.asset", "l2-unity/Packages/manifest.json",
                     f"{A}/Scripts/Lib.Game/Lib.Game.asmdef", f"{A}/Resources/Data/x.json",
                     ".github/workflows/unity-compile.yml", "scripts/ci-unity-test-selection.py"):
            with self.subTest(path=path):
                self.assertEqual(self.run_pr({}, [path, f"{A}/Scripts/Plain/Thing.cs"])["mode"], "full")

    def test_unknown_change_set_is_full(self):
        self.assertEqual(self.run_pr({}, None)["mode"], "full")

    def test_scanner_rule_keeps_assembly_by_default(self):
        files = {f"{A}/Tests/EditMode/ScanTests.cs": SCANNER}
        d = self.run_pr(files, [f"{A}/Scripts/Plain/Thing.cs"])
        self.assertEqual(d["mode"], "full")  # Lib.Tests kept because a test enumerates "*.cs"
        d = self.run_pr(files, [f"{A}/Scripts/Plain/Thing.cs"], extra_env=self.NO_SCAN)
        self.assertEqual(d["custom_parameters"], "-assemblyNames Assembly-CSharp-Editor")
        self.assertTrue(any("NOT selected" in w for w in d["why"]))

    def test_named_source_read_keeps_assembly(self):
        named = 'using NUnit.Framework;\npublic class R { [Test] public void A() { Read("Scripts/Plain/Thing.cs"); } }\n'
        d = self.run_pr({f"{A}/Tests/EditMode/ReadTests.cs": named}, [f"{A}/Scripts/Plain/Thing.cs"])
        self.assertEqual(d["mode"], "full")

    def test_asmref_maps_to_target(self):
        files = {f"{A}/Scripts/Extra/Lib.Game.asmref": json.dumps({"reference": "Lib.Game"}),
                 f"{A}/Scripts/Extra/Y.cs": "class Y {}"}
        d = self.run_pr(files, [f"{A}/Scripts/Extra/Y.cs"])
        self.assertEqual(d["mode"], "full")  # Lib.Game → Lib.Tests and (autoRef) Assembly-CSharp-Editor

    def test_editor_folder_without_asmdef_is_predefined_editor(self):
        d = self.run_pr({f"{A}/Scripts/Plain/Editor/Tool.cs": "class Tool {}"}, [f"{A}/Scripts/Plain/Editor/Tool.cs"])
        self.assertEqual(d["custom_parameters"], "-assemblyNames Assembly-CSharp-Editor")

    def test_docs_only_inside_unity_root_is_full(self):
        d = self.run_pr({}, ["l2-unity/docs/x.md"])
        self.assertEqual(d["mode"], "full")


class RedProof(unittest.TestCase):
    def test_branch_and_label(self):
        self.assertTrue(sel.is_redproof("agent1/2168-redproof-gen", []))
        self.assertTrue(sel.is_redproof("agent1/RedProof-x", []))
        self.assertTrue(sel.is_redproof("agent1/foo", ["bug", "Red-Proof"]))
        self.assertFalse(sel.is_redproof("agent1/foo", ["bug"]))

    def test_parse_inline_and_fenced(self):
        self.assertEqual(sel.parse_redproof_tests("a\nRedProofTests: A.B.C; D.E.F\n"), ["A.B.C", "D.E.F"])
        self.assertEqual(sel.parse_redproof_tests("```\nRedProofTests:\n- A.B\n* `C.D`\n\nignored.Name\n```"),
                         ["A.B", "C.D"])
        self.assertEqual(sel.parse_redproof_tests("redprooftests : A.B;A.B"), ["A.B"])
        self.assertEqual(sel.parse_redproof_tests("nothing here"), [])

    def test_decision(self):
        d = sel.redproof_decision(["A.B.C", "D.E(1,2)"])
        self.assertEqual(d["custom_parameters"], "-testFilter A.B.C;D.E(1,2)")
        with self.assertRaises(sel.SelectionError):
            sel.redproof_decision([])
        for bad in ("A B", "A;rm", "$(x)", "A.B\"", "../x", "a|b", "A.B`x"):
            with self.subTest(bad=bad), self.assertRaises(sel.SelectionError):
                sel.redproof_decision([bad])

    def test_redproof_wins_over_changes(self):
        with tempfile.TemporaryDirectory() as t:
            d = sel.decide(build(Path(t), BASE), "pull_request",
                           {"head_ref": "agent1/x-redproof", "labels": [], "body": "RedProofTests: A.B",
                            "changed": ["l2-unity/ProjectSettings/x.asset"]})
        self.assertEqual(d["mode"], "redproof")

    def test_missing_filter_fails(self):
        with tempfile.TemporaryDirectory() as t, self.assertRaises(sel.SelectionError):
            sel.decide(build(Path(t), BASE), "pull_request",
                       {"head_ref": "agent1/x-redproof", "labels": [], "body": "", "changed": []})


if __name__ == "__main__":
    unittest.main(verbosity=1)
