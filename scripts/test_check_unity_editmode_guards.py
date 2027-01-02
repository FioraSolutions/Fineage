#!/usr/bin/env python3
"""Unit tests for Unity EditMode static guards (Assembly-CSharp type detection)."""
from __future__ import annotations

import importlib.util
import sys
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
GUARD_PATH = REPO / "scripts/check-unity-editmode-guards.py"


def load_guard():
    spec = importlib.util.spec_from_file_location("check_unity_editmode_guards", GUARD_PATH)
    mod = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    sys.modules[spec.name] = mod
    spec.loader.exec_module(mod)
    return mod


class UsesTypeNameTests(unittest.TestCase):
    def test_suffix_kind_enum_member_not_assembly_csharp_kind(self) -> None:
        guard = load_guard()
        code = "\n".join(
            [
                "InterludeActionWireKind.RecommendTarget",
                "ChatPlayerCommandRouteKind.Evaluate, route.Kind",
                "Kind = EntityKindNet.Player",
            ]
        )
        self.assertFalse(guard._uses_type_name(code, "Kind"))

    def test_real_kind_type_reference_still_detected(self) -> None:
        guard = load_guard()
        self.assertTrue(guard._uses_type_name("var x = typeof(Kind);", "Kind"))
        self.assertTrue(guard._uses_type_name("if (x is Kind) {}", "Kind"))


class InterludeC6RecommendationsGuardTests(unittest.TestCase):
    def test_editmode_file_does_not_reference_kind_type(self) -> None:
        guard = load_guard()
        path = REPO / "l2-unity/Assets/Tests/EditMode/InterludeC6RecommendationsEditModeTests.cs"
        if not path.is_file():
            self.skipTest("test file moved or missing")
        text = path.read_text(encoding="utf-8-sig", errors="replace")
        fragments = [guard._code_fragment(line) for line in text.splitlines()]
        code = "\n".join(fragments)
        ac_types = guard.assembly_csharp_type_names(guard.SCRIPTS)
        used = [
            name
            for name in guard._candidate_names(ac_types, code)
            if name == "Kind"
            and not guard._type_defined_in_file(text, name)
            and not guard._method_defined_in_file(code, name)
            and guard._uses_type_name(guard._code_without_member_declarations(code, name), name)
        ]
        self.assertEqual([], used)


class LiveRepoGuardTests(unittest.TestCase):
    def test_live_repo_passes(self) -> None:
        guard = load_guard()
        self.assertEqual(0, guard.main())


if __name__ == "__main__":
    unittest.main()