#!/usr/bin/env python3
"""Emitters whose baked burst/rate would change under #2906 generator rule (report only)."""
from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
EFFECTS = ROOT / "l2-unity/Assets/Resources/Data/Effects"
BURST = 100.0


def parse_uc(path: Path) -> list[dict]:
    text = path.read_text(encoding="utf-8", errors="replace")
    blocks = re.split(r"\s+Begin Object Class=(?:Sprite|Mesh)Emitter", text)
    out: list[dict] = []
    for block in blocks[1:]:
        name_m = re.search(r'Name=(\w+)', block)
        if not name_m:
            continue
        name = name_m.group(1)

        def f(pat: str, default: float | None = None) -> float | None:
            m = re.search(pat, block, re.I)
            return float(m.group(1)) if m else default

        def b(pat: str, default: bool) -> bool:
            m = re.search(pat, block, re.I)
            if not m:
                return default
            return m.group(1).lower() == "true"

        max_p = int(f(r"MaxParticles=([\d.]+)", 10) or 10)
        ips = f(r"InitialParticlesPerSecond=([\d.]+)")
        lm = re.search(r"LifetimeRange=\(Min=[\d.]+,Max=([\d.]+)\)", block, re.I)
        life_max = float(lm.group(1)) if lm else 0.0
        ais = b(r"AutomaticInitialSpawning=(\w+)", True)
        out.append(
            {
                "emitter": name,
                "max": max_p,
                "ips": ips,
                "ais": ais,
                "life_max": life_max,
            }
        )
    return out


def would_change(e: dict) -> bool:
    if not e["ips"] or e["ips"] < BURST:
        return False
    if not e["ais"]:
        return False
    return True


def main() -> int:
    changed: list[str] = []
    for uc in sorted(EFFECTS.rglob("*.uc")):
        rel = uc.relative_to(ROOT / "l2-unity/Assets/Resources").as_posix()
        for e in parse_uc(uc):
            if would_change(e):
                new_rate = e["max"] / e["life_max"] if e["life_max"] > 0 else 0
                changed.append(
                    f"{rel}\t{e['emitter']}\tburst:1->0\tcps:{e['ips']:.0f}->{new_rate:.3g}"
                )
    print(f"# Prefab emitters affected when rebaked ({len(changed)} emitter rows)")
    for line in changed:
        print(line)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())