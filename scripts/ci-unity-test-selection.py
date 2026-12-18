#!/usr/bin/env python3
"""Decide which Unity tests (EditMode or PlayMode) a CI run executes. Used by unity-compile.yml.

Modes (printed in the job log, written to $GITHUB_OUTPUT as `mode`):

  full       push / schedule / workflow_dispatch, or a PR whose change cannot be mapped to test
             assemblies (ProjectSettings, Packages, asmdef graph edits, non-script assets, this
             workflow, unknown change set) → no filter, the whole suite for the platform runs.
  redproof   PR whose head branch matches `*redproof*` or that carries the label `red-proof`:
             only the tests named in the PR body (`RedProofTests: A.B.C; D.E.F`) run
             → `-testFilter "A.B.C;D.E.F"`. A missing / empty / malformed list FAILS the job.
             The list is split by platform (fixture location): each job runs only its slice,
             a name that matches no fixture anywhere FAILS loudly instead of running zero tests.
  affected   any other PR: only the test assemblies that can see the changed code run
             → `-assemblyNames "Asm1;Asm2"`.
  none       PlayMode only: no PlayMode test assembly can see the change (or none exists, or
             the red-proof list has no PlayMode tests) → the job reports success without Unity.
             EditMode never skips: an unmapped EditMode change falls back to FULL.

Compilation is never filtered: Unity imports and compiles the whole project on every run, the
filters only choose which tests execute afterwards.

Platforms (`--platform`, default editmode; the editmode decision is unchanged by the split):

  * editmode test assemblies = Editor-only test asmdefs (`includePlatforms=["Editor"]`)
    plus Assembly-CSharp-Editor when it contains NUnit tests.
  * playmode test assemblies = test asmdefs that are NOT Editor-only (all-platforms
    `includePlatforms=[]` included), plus Assembly-CSharp(-firstpass) when they contain
    NUnit tests outside Editor folders. Editor-folder files never count for PlayMode.

The assembly graph is derived from the repository (`*.asmdef` / `*.asmref` and the Unity rules for
predefined assemblies), never from a hardcoded list:

  * file → assembly: nearest asmdef/asmref directory; otherwise Assembly-CSharp-Editor (folder named
    Editor), the -firstpass assemblies (Plugins / Standard Assets) or Assembly-CSharp.
  * predefined assemblies reference every `autoReferenced` asmdef (Unity rule) and each other.
  * affected assemblies = changed assemblies plus everything that depends on them, transitively.
  * source-scanning tests: a test file with the literal "*.cs" enumerates source files, so its
    assembly is kept for any .cs change; a test that reads a named `X.cs` is kept when that file
    changes. (These checks read repository text, which no asmdef reference can express.) Set
    FINEAGE_SELECTION_KEEP_SOURCE_SCANNERS=false in the workflow to rely on the asmdef graph only;
    the full run on push to dev still executes those tests.

EditMode anything-unmappable falls back to FULL, never to "skip". PlayMode falls back to FULL
only within its own suite; provably-unaffected PlayMode is `none`.
"""
from __future__ import annotations

import argparse
import fnmatch
import json
import os
import re
import sys
from pathlib import Path

UNITY_ROOT = "l2-unity"
ASSETS = f"{UNITY_ROOT}/Assets"
WORKFLOW_FULL_TRIGGERS = (
    ".github/workflows/unity-compile.yml",
    "scripts/ci-unity-test-selection.py",
    "scripts/ci_pr_changed_paths.py",
)
PREDEFINED = (
    "Assembly-CSharp-firstpass",
    "Assembly-CSharp-Editor-firstpass",
    "Assembly-CSharp",
    "Assembly-CSharp-Editor",
)
TEST_REFS = {"UnityEngine.TestRunner", "UnityEditor.TestRunner"}
# One NUnit/Unity test name: dotted identifier path, optional parameter list.
TEST_NAME_RE = re.compile(r"^[A-Za-z_][A-Za-z0-9_.+]*(\([A-Za-z0-9_.,+\- ]*\))?$")
ASM_NAME_RE = re.compile(r"^[A-Za-z0-9_.\-]+$")
REDPROOF_LINE_RE = re.compile(r"^\s*(?:[-*]\s*)?`?RedProofTests`?\s*:\s*(.*)$", re.IGNORECASE)
FENCE_RE = re.compile(r"^\s*```")


class SelectionError(Exception):
    """A red-proof PR without a usable test list, or an unreadable asmdef graph."""


# --------------------------------------------------------------------------- red-proof

def is_redproof(head_ref: str, labels: list[str]) -> bool:
    if fnmatch.fnmatch((head_ref or "").lower(), "*redproof*"):
        return True
    return any(l.strip().lower() == "red-proof" for l in labels or [])


def parse_redproof_tests(body: str) -> list[str]:
    """Names from the PR body.

    Accepted forms (case-insensitive key):
      RedProofTests: Ns.Fixture.Test; Ns.Other.Test
      ```
      RedProofTests:
      Ns.Fixture.Test
      Ns.Other.Test
      ```
    Continuation lines after a bare `RedProofTests:` are taken until a blank line or a closing
    fence. Names are separated by `;` or newlines. Leading bullets and backticks are stripped.
    """
    names: list[str] = []
    lines = (body or "").replace("\r\n", "\n").split("\n")
    i = 0
    while i < len(lines):
        m = REDPROOF_LINE_RE.match(lines[i])
        if not m:
            i += 1
            continue
        chunk = [m.group(1)]
        i += 1
        if not m.group(1).strip():
            while i < len(lines) and lines[i].strip() and not FENCE_RE.match(lines[i]):
                chunk.append(lines[i])
                i += 1
        for piece in chunk:
            for raw in piece.split(";"):
                name = raw.strip().strip("`").strip()
                name = re.sub(r"^[-*]\s+", "", name).strip().strip("`").strip()
                if name:
                    names.append(name)
    seen: set[str] = set()
    unique = []
    for n in names:
        if n not in seen:
            seen.add(n)
            unique.append(n)
    return unique


def redproof_decision(names: list[str]) -> dict:
    if not names:
        raise SelectionError(
            "red-proof PR (branch matches *redproof* or label `red-proof`) but the PR body has no "
            "`RedProofTests:` list. Add a line to the PR description, e.g.\n"
            "    RedProofTests: Fineage.Tests.SomeFixture.Some_test; Fineage.Tests.Other.Case\n"
            "A red-proof run never falls back to the full suite. See AGENTS.md → "
            "\"CI: red-proof and affected tests\"."
        )
    bad = [n for n in names if not TEST_NAME_RE.match(n)]
    if bad:
        raise SelectionError(
            "RedProofTests contains names that are not full test names (letters, digits, `_`, `.`, "
            f"optional `(args)`; no spaces/quotes/shell characters): {bad}"
        )
    return {
        "mode": "redproof",
        "custom_parameters": "-testFilter " + ";".join(names),
        "reason": f"red-proof PR → only {len(names)} named test(s)",
        "selected": names,
    }


# --------------------------------------------------------------------------- asmdef graph

def _read_json(path: Path) -> dict:
    try:
        text = path.read_text(encoding="utf-8-sig")
        return json.loads(text)
    except (OSError, ValueError) as exc:
        raise SelectionError(f"cannot read {path}: {exc}")


def _meta_guid(path: Path) -> str | None:
    meta = Path(str(path) + ".meta")
    try:
        for line in meta.read_text(encoding="utf-8", errors="replace").splitlines():
            if line.startswith("guid:"):
                return line.split(":", 1)[1].strip()
    except OSError:
        return None
    return None


class Graph:
    def __init__(self, repo: Path):
        self.repo = repo
        self.asmdefs: dict[str, dict] = {}   # name -> {dir, refs, auto, editor_only, is_test}
        self.dir_owner: dict[str, str] = {}  # repo-relative dir -> assembly name
        self.deps: dict[str, set[str]] = {}
        self.test_assemblies: set[str] = set()          # EditMode: Editor-only test asmdefs
        self.playmode_test_assemblies: set[str] = set()  # PlayMode: non-Editor-only test asmdefs
        self._load()

    def _load(self) -> None:
        assets = self.repo / ASSETS
        guid_to_name: dict[str, str] = {}
        raw: dict[str, dict] = {}
        for p in sorted(assets.rglob("*.asmdef")):
            data = _read_json(p)
            name = data.get("name")
            if not name:
                raise SelectionError(f"{p}: asmdef without a name")
            rel_dir = p.parent.relative_to(self.repo).as_posix()
            raw[name] = {"data": data, "dir": rel_dir}
            guid = _meta_guid(p)
            if guid:
                guid_to_name[guid] = name
            self.dir_owner[rel_dir] = name
        for p in sorted(assets.rglob("*.asmref")):
            ref = _read_json(p).get("reference", "")
            if ref.startswith("GUID:"):
                target = guid_to_name.get(ref[5:])
            else:
                target = ref
            if not target or target not in raw:
                raise SelectionError(f"{p}: asmref target {ref!r} is not an asmdef in this repo")
            self.dir_owner[p.parent.relative_to(self.repo).as_posix()] = target

        def resolve(ref: str) -> str:
            return guid_to_name.get(ref[5:], ref) if ref.startswith("GUID:") else ref

        for name, info in raw.items():
            d = info["data"]
            platforms = d.get("includePlatforms") or []
            refs = {resolve(r) for r in d.get("references", [])}
            is_test = (
                "TestAssemblies" in (d.get("optionalUnityReferences") or [])
                or bool(refs & TEST_REFS)
                or "UNITY_INCLUDE_TESTS" in (d.get("defineConstraints") or [])
            )
            self.asmdefs[name] = {
                "dir": info["dir"],
                "refs": refs,
                "auto": bool(d.get("autoReferenced", True)),
                "editor_only": platforms == ["Editor"],
                "is_test": is_test,
            }
            if is_test and platforms == ["Editor"]:
                self.test_assemblies.add(name)
            if is_test and platforms != ["Editor"]:
                self.playmode_test_assemblies.add(name)

        # forward dependencies
        self.deps = {n: {r for r in a["refs"] if r in self.asmdefs} for n, a in self.asmdefs.items()}
        auto_runtime = {n for n, a in self.asmdefs.items() if a["auto"] and not a["editor_only"]}
        auto_editor = {n for n, a in self.asmdefs.items() if a["auto"]}
        self.deps["Assembly-CSharp-firstpass"] = set(auto_runtime)
        self.deps["Assembly-CSharp"] = {"Assembly-CSharp-firstpass"} | auto_runtime
        self.deps["Assembly-CSharp-Editor-firstpass"] = {"Assembly-CSharp-firstpass"} | auto_editor
        self.deps["Assembly-CSharp-Editor"] = (
            {"Assembly-CSharp", "Assembly-CSharp-firstpass", "Assembly-CSharp-Editor-firstpass"} | auto_editor
        )

    def owner_of_dir(self, rel_dir: str) -> str | None:
        parts = rel_dir.split("/")
        while parts:
            cur = "/".join(parts)
            if cur in self.dir_owner:
                return self.dir_owner[cur]
            parts.pop()
        return None

    def assembly_of_script(self, rel_path: str) -> str:
        owner = self.owner_of_dir(rel_path.rsplit("/", 1)[0] if "/" in rel_path else "")
        if owner:
            return owner
        rel = rel_path[len(ASSETS) + 1:] if rel_path.startswith(ASSETS + "/") else rel_path
        comps = rel.split("/")[:-1]
        first = comps[0] if comps else ""
        editor = "Editor" in comps
        if first in ("Plugins", "Standard Assets", "Pro Standard Assets"):
            return "Assembly-CSharp-Editor-firstpass" if editor else "Assembly-CSharp-firstpass"
        return "Assembly-CSharp-Editor" if editor else "Assembly-CSharp"

    def dependents_closure(self, changed: set[str]) -> set[str]:
        rev: dict[str, set[str]] = {}
        for a, ds in self.deps.items():
            for d in ds:
                rev.setdefault(d, set()).add(a)
        out = set(changed)
        stack = list(changed)
        while stack:
            cur = stack.pop()
            for nxt in rev.get(cur, ()):
                if nxt not in out:
                    out.add(nxt)
                    stack.append(nxt)
        return out


NUNIT_RE = re.compile(r"\busing\s+NUnit\.Framework\b")
# An import alone is not a test: dead runtime imports exist (RecipeTable.cs). A file counts
# as a test only when it declares tests/fixtures.
TEST_ATTR_RE = re.compile(r"\[(Test|UnityTest|TestFixture|TestCase)\b")
CS_WILDCARD_RE = re.compile(r'"\*\.cs"')
CS_LITERAL_RE = re.compile(r'"([^"\r\n*]*?)\.cs"')


PREDEFINED_TESTS = {
    "editmode": {"Assembly-CSharp-Editor"},
    "playmode": {"Assembly-CSharp", "Assembly-CSharp-firstpass"},
}


def platform_test_roots(graph: Graph, platform: str) -> set[str]:
    """Assemblies whose tests run under `platform` (asmdef-declared, before source scan)."""
    if platform == "playmode":
        return set(graph.playmode_test_assemblies)
    return set(graph.test_assemblies)


def scan_tests(graph: Graph, platform: str = "editmode") -> tuple[set[str], set[str], dict[str, set[str]]]:
    """(test assemblies, assemblies that enumerate '*.cs', {assembly: {named .cs basenames read}}).

    Only files whose assembly runs under `platform` count: for EditMode that is an Editor test
    asmdef or an Editor-folder file of Assembly-CSharp-Editor; for PlayMode a non-Editor-only
    test asmdef or a runtime predefined file (Editor-folder files are Editor-only by Unity rule).
    """
    repo = graph.repo
    roots = platform_test_roots(graph, platform)
    predefined = PREDEFINED_TESTS[platform]
    tests = set(roots)
    wildcard: set[str] = set()
    named: dict[str, set[str]] = {}
    for p in sorted((repo / ASSETS).rglob("*.cs")):
        rel = p.relative_to(repo).as_posix()
        asm = graph.assembly_of_script(rel)
        if asm not in roots and asm not in predefined:
            continue
        try:
            text = p.read_text(encoding="utf-8-sig", errors="replace")
        except OSError:
            continue
        if not TEST_ATTR_RE.search(text):
            continue
        tests.add(asm)
        if CS_WILDCARD_RE.search(text):
            wildcard.add(asm)
        for m in CS_LITERAL_RE.finditer(text):
            named.setdefault(asm, set()).add(m.group(1).replace("\\", "/").rsplit("/", 1)[-1] + ".cs")
    return tests, wildcard, named


CLASS_RE = re.compile(r"\bclass\s+([A-Za-z_][A-Za-z0-9_]*)")


def fixture_platforms(graph: Graph) -> dict[str, set[str]]:
    """Fixture class name -> platforms whose assemblies contain it (for red-proof slicing)."""
    repo = graph.repo
    # Per-file resolution is the honest source: walk sources once, classify by owning assembly.
    edit_roots = platform_test_roots(graph, "editmode") | PREDEFINED_TESTS["editmode"]
    play_roots = platform_test_roots(graph, "playmode") | PREDEFINED_TESTS["playmode"]
    fixtures: dict[str, set[str]] = {}
    edit_fixtures: set[str] = set()
    play_fixtures: set[str] = set()
    for p in sorted((repo / ASSETS).rglob("*.cs")):
        rel = p.relative_to(repo).as_posix()
        asm = graph.assembly_of_script(rel)
        is_edit = asm in edit_roots
        is_play = asm in play_roots
        if not (is_edit or is_play):
            continue
        try:
            text = p.read_text(encoding="utf-8-sig", errors="replace")
        except OSError:
            continue
        if not TEST_ATTR_RE.search(text):
            continue
        for m in CLASS_RE.finditer(text):
            if is_edit:
                edit_fixtures.add(m.group(1))
            if is_play:
                play_fixtures.add(m.group(1))
    for name in edit_fixtures:
        fixtures.setdefault(name, set()).add("editmode")
    for name in play_fixtures:
        fixtures.setdefault(name, set()).add("playmode")
    return fixtures


def split_redproof(names: list[str], graph: Graph) -> tuple[dict[str, list[str]], list[str]]:
    """Slice red-proof names by the fixture's platform; unknown fixtures are returned, not guessed."""
    fixtures = fixture_platforms(graph)
    sliced: dict[str, list[str]] = {"editmode": [], "playmode": []}
    unknown: list[str] = []
    for name in names:
        core = name.split("(", 1)[0]
        segments = [s for s in core.split(".") if s]
        platforms: set[str] = set()
        # Fixture is the segment just before the method (last segment); also accept bare Class.Method.
        for seg in segments[:-1] or segments:
            platforms |= fixtures.get(seg, set())
        if not platforms:
            # Single-segment or unresolved: try every segment (namespace-less fixtures).
            for seg in segments:
                platforms |= fixtures.get(seg, set())
        if not platforms:
            unknown.append(name)
            continue
        for platform in platforms:
            sliced[platform].append(name)
    return sliced, unknown


# --------------------------------------------------------------------------- affected tests

def full(reason: str, **extra) -> dict:
    return {"mode": "full", "custom_parameters": "", "reason": reason, "selected": [], **extra}


def none_decision(reason: str, **extra) -> dict:
    return {"mode": "none", "custom_parameters": "", "reason": reason, "selected": [], **extra}


def affected_decision(repo: Path, changed: list[str] | None, platform: str = "editmode") -> dict:
    # EditMode never skips (legacy law). PlayMode skips only when provably unaffected or
    # when no PlayMode tests exist; unmappable changes still run the full PlayMode suite.
    def unmapped(reason: str, **detail) -> dict:
        return full(reason, **detail)

    def playmode_tests(graph: Graph) -> set[str]:
        tests, _, _ = scan_tests(graph, "playmode")
        return tests

    if changed is None:
        if platform == "playmode" and not playmode_tests(Graph(repo)):
            return none_decision("change set unknown → no PlayMode tests exist, job skips")
        return full("change set unknown → full suite")
    changed = [c for c in changed if c]
    for c in changed:
        if c in WORKFLOW_FULL_TRIGGERS:
            if platform == "playmode" and not playmode_tests(Graph(repo)):
                return none_decision(f"{c} changed → no PlayMode tests exist, job skips")
            return full(f"{c} changed (the selection logic itself) → full suite")
    relevant = [
        c for c in changed
        if c.startswith(UNITY_ROOT + "/") and not c.startswith(UNITY_ROOT + "/docs/") and not c.endswith(".md")
    ]
    if not relevant:
        if platform == "playmode":
            return none_decision("no l2-unity input among the changed files → no PlayMode tests affected, job skips")
        return full("no l2-unity input among the changed files → full suite (nothing to narrow)")

    graph = Graph(repo)
    tests, wildcard, named = scan_tests(graph, platform)
    if not tests:
        if platform == "playmode":
            return none_decision("no PlayMode test assemblies discovered → job skips")
        return full("no test assemblies discovered → full suite")

    changed_asm: set[str] = set()
    cs_changed = False
    changed_basenames: set[str] = set()
    why: list[str] = []
    for p in relevant:
        if p.startswith(UNITY_ROOT + "/ProjectSettings/") or p.startswith(UNITY_ROOT + "/Packages/"):
            return unmapped(f"{p}: ProjectSettings/Packages change affects every assembly → full suite")
        if not p.startswith(ASSETS + "/"):
            return unmapped(f"{p}: l2-unity path outside Assets/ cannot be mapped → full suite")
        base = p[:-5] if p.endswith(".meta") else p
        if base.endswith(".asmdef") or base.endswith(".asmref"):
            return unmapped(f"{p}: asmdef/asmref edit changes the assembly graph → full suite")
        last = base.rsplit("/", 1)[-1]
        if base.endswith(".cs"):
            cs_changed = True
            changed_basenames.add(last)
            asm = graph.assembly_of_script(base)
            changed_asm.add(asm)
            why.append(f"{p} → {asm}")
            continue
        folder_meta = p.endswith(".meta") and "." not in last
        owner = graph.owner_of_dir(base if folder_meta else base.rsplit("/", 1)[0])
        if owner:
            changed_asm.add(owner)
            why.append(f"{p} → {owner} (asset inside the assembly folder)")
            continue
        return unmapped(f"{p}: non-script asset outside any asmdef folder; tests read project data → full suite")

    affected = graph.dependents_closure(changed_asm)
    selected = affected & tests
    keep_scanners = os.environ.get("FINEAGE_SELECTION_KEEP_SOURCE_SCANNERS", "true").strip().lower() != "false"
    for asm in sorted(tests):
        if asm in selected:
            continue
        if not keep_scanners:
            if (cs_changed and asm in wildcard) or (named.get(asm, set()) & changed_basenames):
                why.append(
                    f"{asm}: NOT selected although a test there reads source files "
                    "(FINEAGE_SELECTION_KEEP_SOURCE_SCANNERS=false); the push-to-dev full run covers it"
                )
            continue
        if cs_changed and asm in wildcard:
            selected.add(asm)
            why.append(f"{asm}: kept, a test enumerates \"*.cs\" and a .cs file changed")
        elif named.get(asm, set()) & changed_basenames:
            selected.add(asm)
            why.append(f"{asm}: kept, a test reads {sorted(named[asm] & changed_basenames)}")

    detail = {"platform": platform, "changed_assemblies": sorted(changed_asm), "test_assemblies": sorted(tests), "why": why}
    if not selected:
        if platform == "playmode":
            return none_decision("no PlayMode test assembly can see the change → job skips", **detail)
        return full("no test assembly can see the change → full suite (never skip)", **detail)
    if selected == tests:
        return full(f"all {len(tests)} test assemblies are affected → full suite", **detail)
    names = sorted(selected)
    assert all(ASM_NAME_RE.match(n) for n in names), names
    return {
        "mode": "affected",
        "custom_parameters": "-assemblyNames " + ";".join(names),
        "reason": f"{len(names)} of {len(tests)} test assemblies affected",
        "selected": names,
        **detail,
    }


# --------------------------------------------------------------------------- entry

def decide(repo: Path, event: str, data: dict, platform: str = "editmode") -> dict:
    if event != "pull_request":
        if platform == "playmode" and not scan_tests(Graph(repo), "playmode")[0]:
            return none_decision(f"{event or 'unknown event'} → no PlayMode tests exist, job skips")
        return full(f"{event or 'unknown event'}: push / schedule / dispatch always run the full suite")
    if is_redproof(data.get("head_ref", ""), data.get("labels", [])):
        names = parse_redproof_tests(data.get("body") or "")
        if not names:
            redproof_decision(names)  # raises with guidance
        # Validate the whole list first (unknowns are loud on every job), then slice.
        redproof_decision(names)
        graph = Graph(repo)
        sliced, unknown = split_redproof(names, graph)
        if unknown:
            raise SelectionError(
                "RedProofTests names match no fixture in any test assembly: " + ", ".join(unknown)
                + ". Use the full name from the test's own file (Namespace.Fixture.Test); a name that "
                "matches nothing must never pass as zero tests run."
            )
        mine = sliced.get(platform, [])
        other = sliced.get("playmode" if platform == "editmode" else "editmode", [])
        if not mine:
            # The other platform owns the whole list: this job has nothing to prove and
            # skips cleanly. Its slice is empty by construction, not a missed match.
            return none_decision(
                f"red-proof list has no {platform} tests (other slice: {', '.join(other)}) → job skips"
            )
        d = redproof_decision(mine)
        d["platform"] = platform
        return d
    return affected_decision(repo, data.get("changed"), platform)


def emit(decision: dict, platform: str = "editmode") -> None:
    lines = [
        f"== Unity {platform} test selection ==",
        f"mode:              {decision['mode']}",
        f"reason:            {decision['reason']}",
        f"unity parameters:  {decision['custom_parameters'] or '(none — full suite / skip)'}",
    ]
    for key, label in (("changed_assemblies", "changed assemblies"), ("test_assemblies", "test assemblies")):
        if decision.get(key):
            lines.append(f"{label + ':':18} {', '.join(decision[key])}")
    if decision["mode"] in ("affected", "redproof") and decision.get("selected"):
        lines.append(f"selected:          {'; '.join(decision['selected'])}")
    for w in decision.get("why", [])[:40]:
        lines.append(f"  - {w}")
    if len(decision.get("why", [])) > 40:
        lines.append(f"  … {len(decision['why']) - 40} more")
    text = "\n".join(lines)
    print(text)
    summary = os.environ.get("GITHUB_STEP_SUMMARY")
    if summary:
        with open(summary, "a", encoding="utf-8") as fh:
            fh.write(f"### Unity {platform} test selection\n```\n" + text + "\n```\n")
    out = os.environ.get("GITHUB_OUTPUT")
    if out:
        with open(out, "a", encoding="utf-8") as fh:
            fh.write(f"mode={decision['mode']}\n")
            fh.write(f"custom_parameters={decision['custom_parameters']}\n")
            fh.write(f"platform={platform}\n")


def self_check(repo: Path) -> int:
    graph = Graph(repo)
    ok = True
    for platform in ("editmode", "playmode"):
        tests, wildcard, named = scan_tests(graph, platform)
        if not tests:
            print(f"ci-unity-test-selection --self-check: no {platform} test assemblies found", file=sys.stderr)
            ok = False
            continue
        for t in sorted(tests):
            if t not in graph.deps:
                print(f"ci-unity-test-selection --self-check: test assembly {t} missing from graph", file=sys.stderr)
                ok = False
        print(
            f"ci-unity-test-selection [{platform}]: {len(graph.asmdefs)} asmdefs, test assemblies {sorted(tests)}, "
            f"'*.cs' scanners {sorted(wildcard)}"
        )
    return 0 if ok else 1


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--repo", default=".", help="repository root (default: .)")
    ap.add_argument("--event", default=os.environ.get("GITHUB_EVENT_NAME", ""))
    ap.add_argument("--platform", choices=("editmode", "playmode"), default="editmode",
                    help="which test suite to select for (default editmode, legacy behaviour)")
    ap.add_argument("--input", help="JSON {head_ref, labels, body, changed|null} written by the workflow scope step")
    ap.add_argument("--self-check", action="store_true", help="parse the asmdef graph and exit")
    args = ap.parse_args(argv)
    repo = Path(args.repo).resolve()
    try:
        if args.self_check:
            return self_check(repo)
        data = json.loads(Path(args.input).read_text(encoding="utf-8")) if args.input else {}
        decision = decide(repo, args.event, data, args.platform)
    except SelectionError as exc:
        print(f"::error title=Unity test selection::{exc}".replace("\n", "%0A"))
        print(f"ci-unity-test-selection: {exc}", file=sys.stderr)
        return 1
    emit(decision, args.platform)
    return 0


if __name__ == "__main__":
    sys.exit(main())
