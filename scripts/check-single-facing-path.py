#!/usr/bin/env python3
"""One facing path (#2067): a pawn turns toward another pawn only through PawnFacingTracker.

Mobius turns a creature toward its target only inside the action (Creature.doAttack / doCast ->
setHeading(calculateHeadingFrom(this, target))). Selecting a target never turns anybody. The client mirrors that:

* the legacy per-controller flags that kept turning the hero after the action ended are gone for good;
* BeginFollow / TurnOnce on CombatFacingService are called only from action owners (allowlist below);
* target selection code (TargetManager*, TargetData) never writes rotation or registers facing.
"""

from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SCRIPTS = ROOT / "l2-unity" / "Assets" / "Scripts"
# Editor tools and EditMode tests can hold the same dead code (a test double implemented AddRotate/CancelRotate).
SCAN_ROOTS = (SCRIPTS, ROOT / "l2-unity" / "Assets" / "Editor", ROOT / "l2-unity" / "Assets" / "Tests")

REMOVED = re.compile(
    r"\b(RotateToAttacker|TurnTowardsAttacker|IsFacingAttacker|_isRotateAttacker|_attackerPosition|"
    r"StartRotateFollow|UpdateFinalAngleToLookAt|FaceTowards|"
    # dead MoveAllCharacters rotate dict (monster slerp toward target), deleted after #2067
    r"RotateData|_rotateDict|_removeListRotate|AddRotate|CancelRotate|StepRotatesBurst|RemoveFinishKeyRotate|"
    r"PawnRotateStepBurstJob|PawnRotateStepResult|MoveBurstRotate)\b"
)

FACING_CALL = re.compile(r"\.(BeginFollow|TurnOnce)\(")
FACING_OWNERS = {
    # the service and the tracker themselves
    "Service/CombatFacingService.Facing.Core.cs",
    "Fineage.Controller/EntityAction/PawnFacingTracker.cs",
    # local hero actions (intentions)
    "Controller/StateMachine/Intention/NewIntention/NewAttackIntention.Core.cs",
    "Controller/StateMachine/Intention/NewIntention/NewPhysicalSkillsIntention.Core.cs",
    "Controller/StateMachine/Intention/NewIntention/NewMagicAttackIntention.cs",
    # remote pawn actions (packets)
    "Controller/EntityAction/EntityActionAttack.Helpers.cs",
    "Controller/EntityAction/EntityActionSkill.Cast.cs",
    # NPC dialog: the shop NPC faces the buyer until the window closes
    "Networking/Net/NetSession.ZoneApply.Shop.Buy.cs",
}

SELECTION_ROOT = SCRIPTS / "Combat"
SELECTION_GLOBS = ("TargetManager*.cs", "TargetData*.cs")
ROTATION_WRITE = re.compile(
    r"\.rotation\s*=|\.eulerAngles\s*=|\.forward\s*=|LookAt|LookRotation|RequestLook|RequestYaw|"
    r"TurnOnce|BeginFollow|RotateTowards|Slerp"
)


def code(line: str) -> str:
    stripped = line.lstrip()
    if stripped.startswith("//") or stripped.startswith("*"):
        return ""
    if "//" in line:
        line = line[: line.index("//")]
    return re.sub(r'"[^"\\]*(?:\\.[^"\\]*)*"', '""', line)


def main() -> int:
    errors: list[str] = []
    for root in SCAN_ROOTS:
        if not root.is_dir():
            continue
        for path in sorted(root.rglob("*.cs")):
            rel = path.relative_to(ROOT / "l2-unity" / "Assets").as_posix()
            text = path.read_text(encoding="utf-8-sig", errors="replace")
            for n, line in enumerate(text.splitlines(), 1):
                c = code(line)
                if REMOVED.search(c):
                    errors.append(f"{rel}:{n}: removed second facing path resurfaced: {line.strip()}")

    for path in sorted(SCRIPTS.rglob("*.cs")):
        rel = path.relative_to(SCRIPTS).as_posix()
        text = path.read_text(encoding="utf-8-sig", errors="replace")
        for n, line in enumerate(text.splitlines(), 1):
            c = code(line)
            if FACING_CALL.search(c) and rel not in FACING_OWNERS:
                errors.append(
                    f"{rel}:{n}: BeginFollow/TurnOnce outside an action owner "
                    "(add the owner to FACING_OWNERS in scripts/check-single-facing-path.py only if it is an action)"
                )

    for pattern in SELECTION_GLOBS:
        for path in sorted(SELECTION_ROOT.glob(pattern)):
            rel = path.relative_to(SCRIPTS).as_posix()
            text = path.read_text(encoding="utf-8-sig", errors="replace")
            for n, line in enumerate(text.splitlines(), 1):
                if ROTATION_WRITE.search(code(line)):
                    errors.append(f"{rel}:{n}: target selection must never turn a pawn: {line.strip()}")

    for name in FACING_OWNERS:
        if not (SCRIPTS / name).is_file():
            errors.append(f"FACING_OWNERS lists a missing file: {name}")

    if errors:
        print("check-single-facing-path: FAIL")
        for e in errors:
            print("  " + e)
        return 1
    print("check-single-facing-path: OK")
    return 0


if __name__ == "__main__":
    sys.exit(main())
