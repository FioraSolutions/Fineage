#!/usr/bin/env python3
"""Cheap static guards for Unity EditMode / C# version footguns."""

from __future__ import annotations

import re
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
ASSETS = REPO / "l2-unity/Assets"
SCRIPTS = ASSETS / "Scripts"
EDITMODE_TESTS = ASSETS / "Tests/EditMode"
CONTRACT = SCRIPTS / "Networking/Net/Contract"
# asmdef trees that must not reference Assembly-CSharp types directly.
ASM_DEF_SOURCES = {
    "Fineage.Game": SCRIPTS / "Fineage.Game",
    "Fineage.UI": SCRIPTS / "Fineage.UI",
}
EDITOR_ROOT = ASSETS / "Editor"
UNITY_GLOBALS = frozenset(
    {
        "Mathf",
        "Vector2",
        "Vector3",
        "Vector4",
        "Quaternion",
        "Color",
        "Color32",
        "Rect",
        "Bounds",
        "Ray",
        "Time",
        "Debug",
        "Application",
        "Resources",
        "ScriptableObject",
        "MonoBehaviour",
        "Behaviour",
        "Component",
        "Rigidbody",
        "Collider",
        "Renderer",
        "Material",
        "Texture",
        "Texture2D",
        "Shader",
        "GUILayout",
        "GUI",
    }
)

FILE_SCOPED_NS = re.compile(r"^\s*namespace\s+[^;{]+;\s*$")
COLLECTION_EMPTY = re.compile(r"\{\s*get;\s*set;\s*\}\s*=\s*\[\]\s*;")
TYPE_NAME = re.compile(
    r"^\s*public\s+(?:static\s+|sealed\s+|partial\s+|abstract\s+)*"
    r"(?:class|struct|enum|interface)\s+(\w+)",
    re.MULTILINE,
)
BUILTIN_ALLOW = frozenset(
    {
        "Assert",
        "String",
        "Object",
        "GameObject",
        "Transform",
        "Vector3",
        "Quaternion",
        "Mathf",
        "Exception",
        "Int32",
        "Single",
        "Boolean",
        "Byte",
        "Array",
        "List",
        "Dictionary",
        "HashSet",
        "Task",
        "Action",
        "Func",
        "Enumerable",
        "Span",
        "ReadOnlySpan",
    }
)


def _code_fragment(line: str) -> str:
    """Drop comments and string literals so guards ignore log text and messages."""
    stripped = line.lstrip()
    if stripped.startswith("///") or stripped.startswith("*"):
        return ""
    if "//" in line:
        line = line[: line.index("//")]
    return re.sub(r'"[^"\\]*(?:\\.[^"\\]*)*"', '""', line)


IDENT = re.compile(r"\w+")


def _candidate_names(foreign: set[str], code: str) -> list[str]:
    r"""Foreign type names that occur as an identifier token in `code`.

    Every regex in `_uses_type_name` requires `\b<name>\b`, and `\w` is exactly the
    `\b` word class, so a name that is not a whole token of `code` can never match.
    Intersecting with the token set first keeps the per-name regexes off the thousands
    of names a file never mentions; the result is identical to scanning all of `foreign`.
    """
    return sorted((foreign - BUILTIN_ALLOW) & set(IDENT.findall(code)))


def _type_defined_in_file(text: str, name: str) -> bool:
    return bool(
        re.search(
            rf"(?:class|struct|interface|enum)\s+{re.escape(name)}\b"
            rf"|\b{re.escape(name)}\s*\{{",
            text,
        )
    )


def _method_defined_in_file(text: str, name: str) -> bool:
    """A helper declared in this file is not an Assembly-CSharp type of the same name."""
    return bool(
        re.search(
            rf"(?:^|\n)\s*(?:(?:public|private|protected|internal|static|async|override|virtual|sealed|unsafe)\s+)*"
            rf"(?:[\w.<>,\[\]?]+\s+){re.escape(name)}\s*\(",
            text,
        )
    )


MEMBER_DECL = re.compile(
    r"^\s*(?:public|private|protected|internal)\s+(?:static\s+)?[\w.?]+\s+(\w+)\s*(?:=>|\{|;)",
    re.MULTILINE,
)


def _code_without_member_declarations(text: str, name: str) -> str:
    """Drop lines that declare a member named `name` (avoids `int ProtocolVersion =>` false positives)."""
    lines: list[str] = []
    for line in text.splitlines():
        m = MEMBER_DECL.match(line)
        if m and m.group(1) == name:
            continue
        lines.append(line)
    return "\n".join(lines)


def _uses_type_name(fragment: str, name: str) -> bool:
    # `Outer.Poly(` is the nested type, not Assembly-CSharp `Poly`.
    if not re.search(rf"(?<!\.)\b{re.escape(name)}\b", fragment):
        return False
    if re.search(rf"\bNetOpcode\.{re.escape(name)}\b", fragment):
        return False
    if len(name) >= 12:
        return True
    return bool(
        re.search(
            rf"(?:\btypeof\({re.escape(name)}\)|AddComponent<{re.escape(name)}>|"
            rf"\bis\s+{re.escape(name)}\b|\b{re.escape(name)}\.|\b{re.escape(name)}\()",
            fragment,
        )
    )


def asmdef_roots(scripts: Path) -> list[Path]:
    roots: list[Path] = []
    for asm in sorted(scripts.rglob("*.asmdef")):
        roots.append(asm.parent)
    return roots


def owning_asmdef(path: Path, roots: list[Path]) -> Path | None:
    best: Path | None = None
    for root in roots:
        if path == root or root in path.parents:
            if best is None or len(root.parts) > len(best.parts):
                best = root
    return best


def type_names_in_tree(root: Path) -> set[str]:
    names: set[str] = set()
    if not root.is_dir():
        return names
    for cs in root.rglob("*.cs"):
        try:
            text = cs.read_text(encoding="utf-8-sig", errors="replace")
        except OSError:
            continue
        for m in TYPE_NAME.finditer(text):
            names.add(m.group(1))
    return names


def editor_script_type_names() -> set[str]:
    """Types in the default UnityEditor assembly (Assets/Editor, no nested asmdef)."""
    roots = asmdef_roots(SCRIPTS)
    editor_asmdef_roots = [asm.parent for asm in sorted((ASSETS / "Editor").rglob("*.asmdef"))]
    names: set[str] = set()
    if not EDITOR_ROOT.is_dir():
        return names
    for cs in EDITOR_ROOT.rglob("*.cs"):
        if any(root in cs.parents or cs.parent == root for root in editor_asmdef_roots):
            continue
        if owning_asmdef(cs, roots) is not None:
            continue
        try:
            text = cs.read_text(encoding="utf-8-sig", errors="replace")
        except OSError:
            continue
        for m in TYPE_NAME.finditer(text):
            names.add(m.group(1))
    return names


def assembly_csharp_type_names(scripts: Path) -> set[str]:
    roots = asmdef_roots(scripts)
    names: set[str] = set()
    for cs in scripts.rglob("*.cs"):
        if CONTRACT in cs.parents:
            continue
        if owning_asmdef(cs, roots) is not None:
            continue
        try:
            text = cs.read_text(encoding="utf-8-sig", errors="replace")
        except OSError:
            continue
        for m in TYPE_NAME.finditer(text):
            names.add(m.group(1))
    return names


def check_editmode_asmdef_types() -> list[str]:
    if not (EDITMODE_TESTS / "Fineage.EditModeTests.asmdef").is_file():
        return [f"missing {EDITMODE_TESTS / 'Fineage.EditModeTests.asmdef'}"]

    ac_types = assembly_csharp_type_names(SCRIPTS)
    errors: list[str] = []
    for test in sorted(EDITMODE_TESTS.glob("*.cs")):
        text = test.read_text(encoding="utf-8-sig", errors="replace")
        fragments = [_code_fragment(line) for line in text.splitlines()]
        code = "\n".join(fragments)
        used = sorted(
            name
            for name in _candidate_names(ac_types, code)
            if not _type_defined_in_file(text, name)
            and not _method_defined_in_file(code, name)
            and _uses_type_name(_code_without_member_declarations(code, name), name)
        )
        if not used:
            continue
        errors.append(
            f"{test.relative_to(REPO)}: references Assembly-CSharp type(s) {used} "
            "(move test to Assets/Editor/EditModeTests/)"
        )
    return errors


def check_asmdef_references_assembly_csharp() -> list[str]:
    """Fail when a Fineage.* asmdef .cs file uses types from the default assembly."""
    ac_types = assembly_csharp_type_names(SCRIPTS)
    errors: list[str] = []
    for asm_label, root in ASM_DEF_SOURCES.items():
        if not root.is_dir():
            continue
        own_types = type_names_in_tree(root)
        foreign = ac_types - own_types
        for path in sorted(root.rglob("*.cs")):
            text = path.read_text(encoding="utf-8-sig", errors="replace")
            fragments = [_code_fragment(line) for line in text.splitlines()]
            code = "\n".join(fragments)
            used = sorted(
                name
                for name in _candidate_names(foreign, code)
                if not _type_defined_in_file(text, name)
                and _uses_type_name(code, name)
            )
            if not used:
                continue
            errors.append(
                f"{path.relative_to(REPO)} ({asm_label}): uses Assembly-CSharp type(s) {used} "
                "(move implementation or introduce a Fineage.*-visible seam)"
            )
    return errors


def check_asmdef_references_editor_scripts() -> list[str]:
    editor_types = editor_script_type_names()
    errors: list[str] = []
    for asm_label, root in ASM_DEF_SOURCES.items():
        if not root.is_dir():
            continue
        own_types = type_names_in_tree(root)
        foreign_editor = editor_types - own_types
        for path in sorted(root.rglob("*.cs")):
            text = path.read_text(encoding="utf-8-sig", errors="replace")
            fragments = [_code_fragment(line) for line in text.splitlines()]
            code = "\n".join(fragments)
            used = sorted(
                name
                for name in _candidate_names(foreign_editor, code)
                if not _type_defined_in_file(text, name)
                and _uses_type_name(code, name)
            )
            if not used:
                continue
            errors.append(
                f"{path.relative_to(REPO)} ({asm_label}): references Editor-only type(s) {used} "
                "(move shared code into runtime asmdef folder)"
            )
    return errors


def check_asmdef_missing_unityengine_usings() -> list[str]:
    errors: list[str] = []
    for asm_label, root in ASM_DEF_SOURCES.items():
        if not root.is_dir():
            continue
        for path in sorted(root.rglob("*.cs")):
            text = path.read_text(encoding="utf-8-sig", errors="replace")
            if re.search(r"^\s*using\s+UnityEngine\s*;", text, re.MULTILINE):
                continue
            code = "\n".join(_code_fragment(line) for line in text.splitlines())
            missing = sorted(
                ident
                for ident in UNITY_GLOBALS
                if re.search(rf"\b{re.escape(ident)}\.", code)
                or re.search(rf"\b{re.escape(ident)}\s*\(", code)
            )
            if not missing:
                continue
            errors.append(
                f"{path.relative_to(REPO)} ({asm_label}): uses {missing} without `using UnityEngine;`"
            )
    return errors


def check_cs9_syntax() -> list[str]:
    errors: list[str] = []
    for path in sorted(ASSETS.rglob("*.cs")):
        rel = path.relative_to(REPO).as_posix()
        if rel.startswith("l2-unity/Assets/Plugins"):
            continue
        text = path.read_text(encoding="utf-8-sig", errors="replace")
        for line_no, line in enumerate(text.splitlines(), start=1):
            stripped = line.strip()
            if stripped.startswith("//") or stripped.startswith("*"):
                continue
            if FILE_SCOPED_NS.match(line):
                errors.append(f"{rel}:{line_no}: file-scoped namespace (C# 10+)")
            if COLLECTION_EMPTY.search(line):
                errors.append(f"{rel}:{line_no}: collection expression `= []` (C# 12+)")
    return errors


def check_ambiguous_system_object() -> list[str]:
    """Files with both `using System` and `using UnityEngine` must not bare-qualify `Object.`."""
    errors: list[str] = []
    pattern = re.compile(r"\bObject\.")
    for path in sorted(SCRIPTS.rglob("*.cs")):
        text = path.read_text(encoding="utf-8-sig", errors="replace")
        if not re.search(r"^\s*using\s+System\s*;", text, re.MULTILINE):
            continue
        if not re.search(r"^\s*using\s+UnityEngine\s*;", text, re.MULTILINE):
            continue
        for line_no, line in enumerate(text.splitlines(), start=1):
            code = _code_fragment(line)
            if pattern.search(code) and "UnityEngine.Object." not in code:
                errors.append(
                    f"{path.relative_to(REPO)}:{line_no}: `Object.` is ambiguous with System + UnityEngine — use UnityEngine.Object"
                )
    return errors


def check_anim_keyreduce_probe_registration() -> list[str]:
    """Every anim-keyreduce-*-probes.json fixture must appear in AnimKeyReducePilotEditModeTests.ProbeFiles."""
    test = EDITMODE_TESTS / "AnimKeyReducePilotEditModeTests.cs"
    fixtures = EDITMODE_TESTS / "Fixtures"
    if not test.is_file():
        return []
    text = test.read_text(encoding="utf-8-sig", errors="replace")
    listed = set(
        re.findall(
            r"Tests/EditMode/Fixtures/(anim-keyreduce-[^\"]+\.json)",
            text,
        )
    )
    on_disk = {p.name for p in fixtures.glob("anim-keyreduce-*-probes.json")}
    errors: list[str] = []
    for name in sorted(on_disk - listed):
        errors.append(
            f"anim-keyreduce fixture not listed in ProbeFiles: Assets/Tests/EditMode/Fixtures/{name}"
        )
    for name in sorted(listed - on_disk):
        errors.append(
            f"ProbeFiles references missing anim-keyreduce fixture: Assets/Tests/EditMode/Fixtures/{name}"
        )
    return errors


FOR_TESTS_DECL = re.compile(r"\b(?:public|internal)\b[^;=(\n]*?\b(\w+ForTests)\s*[({=;]")
FOR_TESTS_BASELINE = REPO / "scripts/for-tests-hooks-baseline.txt"


def check_no_new_for_tests_hooks() -> list[str]:
    """Ratchet: no NEW public/internal *ForTests member in production scripts (AGENTS.md rule).

    Existing ones are frozen in scripts/for-tests-hooks-baseline.txt (file|name); the list may
    only shrink. Tests reset state through real owners (fresh instances), not test hooks.
    """
    baseline = set()
    if FOR_TESTS_BASELINE.exists():
        for line in FOR_TESTS_BASELINE.read_text(encoding="utf-8").splitlines():
            line = line.strip()
            if line and not line.startswith("#"):
                baseline.add(line)
    errors: list[str] = []
    for path in sorted(SCRIPTS.rglob("*.cs")):
        rel = path.relative_to(REPO).as_posix()
        text = path.read_text(encoding="utf-8", errors="replace")
        for line_no, line in enumerate(text.splitlines(), 1):
            for m in FOR_TESTS_DECL.finditer(line):
                key = f"{rel}|{m.group(1)}"
                if key not in baseline:
                    errors.append(
                        f"{rel}:{line_no}: new test-only hook `{m.group(1)}` in production code "
                        "(own the state in an instance the test can create fresh)"
                    )
    return errors


def check_remote_cast_audio_before_world_apply() -> list[str]:
    """#3122: remote MagicSkillUse must schedule cast audio before world apply."""
    path = SCRIPTS / "Game/WorldApply/WorldPacketApply.PendingCastPackets.cs"
    if not path.is_file():
        return [f"missing {path.relative_to(REPO).as_posix()}"]
    text = path.read_text(encoding="utf-8", errors="replace")
    marker = "void ApplyMagicSkillUseNow"
    start = text.find(marker)
    if start < 0:
        return ["WorldPacketApply.PendingCastPackets.cs: ApplyMagicSkillUseNow not found"]
    # End of method: next method at same indentation in this partial class.
    end = text.find("\n    void ", start + len(marker))
    if end < 0:
        end = len(text)
    body = text[start:end]
    audio = body.find("SkillCastSound.OnMagicSkillUse")
    apply = body.find("apply.OnMagicSkillUse")
    if audio < 0 or apply < 0:
        return [
            "WorldPacketApply.ApplyMagicSkillUseNow must call SkillCastSound.OnMagicSkillUse "
            "and apply.OnMagicSkillUse (Refs #3122)"
        ]
    if audio > apply:
        return [
            "WorldPacketApply.ApplyMagicSkillUseNow must schedule remote cast audio "
            "(SkillCastSound.OnMagicSkillUse) before apply.OnMagicSkillUse (Refs #3122)"
        ]
    return []


def check_npc_prefab_no_loadall() -> list[str]:
    path = SCRIPTS / "Database/NpcPrefabResources.cs"
    if not path.is_file():
        return []
    text = path.read_text(encoding="utf-8", errors="replace")
    if "LoadAll" in text:
        return [
            "l2-unity/Assets/Scripts/Database/NpcPrefabResources.cs must not call Resources.LoadAll "
            "(NPC prefab/model stem collisions are resolved at asset/index time)."
        ]
    return []


def main() -> int:
    errors = (
        check_editmode_asmdef_types()
        + check_asmdef_references_assembly_csharp()
        + check_asmdef_references_editor_scripts()
        + check_asmdef_missing_unityengine_usings()
        + check_cs9_syntax()
        + check_ambiguous_system_object()
        + check_anim_keyreduce_probe_registration()
        + check_no_new_for_tests_hooks()
        + check_remote_cast_audio_before_world_apply()
        + check_npc_prefab_no_loadall()
    )
    if errors:
        print("Unity EditMode guard failed:", file=sys.stderr)
        for line in errors:
            print(f"  - {line}", file=sys.stderr)
        return 1
    print("Unity EditMode guards OK")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())