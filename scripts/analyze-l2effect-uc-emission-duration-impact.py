#!/usr/bin/env python3
"""List UC emitters whose baked emission duration changes with #2941 manual-rate formula."""
from __future__ import annotations

import os
import re
import sys
from dataclasses import dataclass

BURST_THRESHOLD = 100.0
DEFAULT_LIFETIME = 4.0
EFFECTS_ROOT = os.path.join(
    os.path.dirname(__file__), "..", "l2-unity", "Assets", "Resources", "Data", "Effects"
)


@dataclass
class EmitterBlock:
    effect_path: str
    emitter_name: str
    max_particles: int = 10
    ips: float | None = None
    auto_spawn: bool | None = None
    respawn: bool = True
    life_min: float | None = None
    life_max: float | None = None
    delay_min: float | None = None
    delay_max: float | None = None

    def lifetime(self) -> float:
        if self.life_min is not None or self.life_max is not None:
            return max(self.life_min or 0.0, self.life_max or 0.0)
        return DEFAULT_LIFETIME

    def delay(self) -> float:
        return max(self.delay_min or 0.0, self.delay_max or 0.0)

    def uses_manual_rate(self) -> bool:
        if self.auto_spawn is not False:
            return False
        if self.ips is None or self.ips <= 0 or self.max_particles <= 0 or self.respawn:
            return False
        return self.ips < BURST_THRESHOLD

    def new_duration(self) -> float:
        d = self.delay()
        if self.uses_manual_rate():
            return d + self.max_particles / float(self.ips)
        return d + self.lifetime()

    def legacy_duration(self) -> float:
        return self.delay() + self.lifetime()


def parse_uc(path: str) -> list[EmitterBlock]:
    rel = os.path.relpath(path, EFFECTS_ROOT).replace("\\", "/")
    text = open(path, encoding="utf-8", errors="ignore").read()
    emitters: list[EmitterBlock] = []
    current: EmitterBlock | None = None
    for raw in text.splitlines():
        line = raw.strip()
        if line.startswith("Begin Object Class="):
            m = re.search(r"Name=(\w+)", line)
            current = EmitterBlock(rel, m.group(1) if m else "?")
            continue
        if line == "End Object" and current is not None:
            emitters.append(current)
            current = None
            continue
        if current is None:
            continue
        if line.startswith("MaxParticles="):
            current.max_particles = int(float(line.split("=", 1)[1]))
        elif line.startswith("InitialParticlesPerSecond="):
            current.ips = float(line.split("=", 1)[1])
        elif line.startswith("AutomaticInitialSpawning="):
            current.auto_spawn = line.split("=", 1)[1].lower() == "true"
        elif line.startswith("RespawnDeadParticles="):
            current.respawn = line.split("=", 1)[1].lower() == "true"
        elif line.startswith("LifetimeRange="):
            nums = re.findall(r"Min=([-\d.]+)|Max=([-\d.]+)", line)
            mins = [float(a) for a, b in nums if a]
            maxs = [float(b) for a, b in nums if b]
            if mins:
                current.life_min = mins[0]
            if maxs:
                current.life_max = maxs[0]
        elif line.startswith("InitialDelayRange="):
            nums = re.findall(r"Min=([-\d.]+)|Max=([-\d.]+)", line)
            mins = [float(a) for a, b in nums if a]
            maxs = [float(b) for a, b in nums if b]
            if mins:
                current.delay_min = mins[0]
            if maxs:
                current.delay_max = maxs[0]
    return emitters


def main() -> int:
    changed: list[tuple[EmitterBlock, float, float]] = []
    for dirpath, _, files in os.walk(EFFECTS_ROOT):
        for name in files:
            if not name.endswith(".uc"):
                continue
            path = os.path.join(dirpath, name)
            for em in parse_uc(path):
                old = em.legacy_duration()
                new = em.new_duration()
                if abs(old - new) > 0.001:
                    changed.append((em, old, new))

    changed.sort(key=lambda t: (t[0].effect_path, t[0].emitter_name))
    out_path = os.path.join(
        os.path.dirname(__file__),
        "..",
        "l2-unity",
        "Assets",
        "Editor",
        "EditModeTests",
        "l2effect_uc_emission_duration_impact_2941.txt",
    )
    out_path = os.path.normpath(out_path)
    with open(out_path, "w", encoding="utf-8") as f:
        f.write(f"# Emitters with duration delta > 1ms ({len(changed)} rows). Refs #2941 PR B.\n")
        for em, old, new in changed:
            f.write(
                f"{em.effect_path}\t{em.emitter_name}\tlegacy={old:.4f}\tnew={new:.4f}\tdelta={new-old:.4f}\n"
            )
    print(f"Wrote {len(changed)} changed emitters to {out_path}")
    return 0


if __name__ == "__main__":
    sys.exit(main())