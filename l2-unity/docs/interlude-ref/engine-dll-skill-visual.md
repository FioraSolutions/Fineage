# Engine.dll skill visual — native fallback research (Interlude)

[agent-3] Research only. No game code changed, no binaries committed (the DLL,
its unpacked copy and any dump stay outside git). Sources: our local Interlude
client `ref/l2-interlude-client/Lineage II/system/engine.dll` (read-only),
static PE analysis of that exact file, and `x86rc/unthemidator` v0.1.5 run
**statically** on a copy in `/tmp` (the binary was never executed — unthemidator
does not run the target). Prior catalog work in the same directory
(`skill-fly-effects.md` / `.csv`, agent-4) is referenced, not modified.

Question: for skills with an empty `skillgrp.desc` (e.g. 6 Sonic Blaster, 7, 35,
54) the retail client still shows a visual. Forum reports (mmo-dev thread 32007,
MaxCheaters 222644) claim the skill_id → visual binding is hardcoded natively in
`Engine.dll`. This doc records what our copy of `engine.dll` actually contains
and what could/could not be extracted statically.

## 1. Packing verdict — Themida v3.0–v3.1.9.0

`engine.dll` (30,359,572 bytes, PE32, machine 0x14c) as shipped:

| Section | RVA | Virtual size | Raw size | Raw ptr | Entropy | Chars |
|---|---|---|---|---|---|---|
| (unnamed, code) | 0x00001000 | 0x01A89000 | 0x01A89000 @0x1000 | — | 3.780 | 0xC0000040 |
| `.rsrc` | 0x01A8A000 | 0x326 | 0x1000 @0x1A8A000 | — | 0.450 | 0xC0000040 |
| `.idata` | 0x01A8B000 | 0x1000 | 0x1000 @0x1A8B000 | — | 0.265 | 0xC0000040 |
| `Themida` | 0x01A8C000 | 0x268000 | 0x268000 @0x1A8C000 | — | 7.524 | 0xE0000040 |

- Address of entry point RVA `0x1A8C014` — **inside the `Themida` section**
  (0x1A8C000 + 0x268000). The real entry is reached only after the protector stub.
- Image base `0x10300000`.
- Literal `Themida` names the section header (file offset 0x280); no `WinLicense`
  marker string anywhere (license system not linked into this build, or stripped).
- Entropy of the code section is low (3.78) — the *code is not compressed*; the
  protector section alone is high-entropy (7.52).

Unthemidator (static, no execution) on a copy:

```
[unthemidator][decompressor] binary is not compressed
[unthemidator][startup] starting Themida runtime...
[unthemidator] no themida runtime was found
[unthemidator][vm decompressor] decompressed 0 VMs
Detected Themida version: v3.0 - v3.1.9.0
```

It rebuilt a PE (added a `.tls` section) but the code section is byte-identical
in layout and entropy (3.780) — unthemidator removed the boot shell only; any
virtualized/encrypted regions remain as-is. **Verdict: packed with Themida
3.0–3.1.9.0, not compressed, no VM entry points were recoverable statically
(0 VMs).**

## 2. What is (and is not) in the unpacked image

String scan over both the original and the unthemidator-rebuilt image
(ASCII and UTF-16LE):

| Needle | Original | Unpacked |
|---|---|---|
| `skill.py` | absent | absent |
| `skill.wh` | absent | absent |
| `at_sonic_blast` / `at_*` (any) | absent (0 hits) | absent (0 hits) |
| `SkillVisualEffect` | 6 hits, fileoff `0x1C79B2D`… | same |
| `L2SkillEffect` | absent | absent |
| `GetMSData` | `0x1C9E226` | same |
| `SetMagicInfo` | `0x1CC3AF8` | same |
| `NMagicInfo` | 6 hits, first `0x1C764A4` | same |
| `4573` (UTF-16LE) | absent | absent |

Context of the found strings shows they are **mangled C++ symbol names** in the
export/name tables, not code literals, e.g.:

- fileoff `0x1C9E226`: `?GetMSData@FL2GameData@@QAEPAUFL2MagicSkillData@@HH@Z`
  (`FL2GameData::GetMSData(int,int)`), adjacent to
  `?GetMagicFriendAnimName@APa…`.
- fileoff `0x1CC3AF8`: `?SetMagicInfo@APawn@@QAEHHHMMPAVAActor@@MPAUFL2MagicSkillData@@@Z`
  (`APawn::SetMagicInfo(...)`).
- fileoff `0x1C79B2D`: `??0USkillVisualEffect@@QAE@ABV0@@Z` (copy ctor).

No direct 4-byte VA references to any of these string addresses exist anywhere
in the image (searched for `image_base + fileoff` patterns) — nobody pushes
these literals in code; they are name-table entries only.

Ghidra headless 11.4.2 was installed locally for xref analysis, but the custom
Java script did not load in this environment (JDK 25 vs required 21) and the
manual xref equivalent above (VA-pointer search) found zero code references,
so no function-level chain could be extracted from this copy.

## 3. Conclusion for the native table

For **this** `engine.dll` copy, a hardcoded `skill_id → visual_key` string table
is **not statically present**: no `skill.py.*`, `at_*`, or `4573` strings exist
in either encoding, in the original or in the statically rebuilt image. The
binding the retail client uses for empty-`desc` skills must therefore live in
one of:

1. virtualized/encrypted Themida regions that unthemidator's static pass does
   not devirtualize (0 VMs recovered), or
2. the UnrealScript/Python layer of the client packages (`.u` bytecode), which
   is where `skill.py.<id>` keys are consumed — `lineageeffect.u` / `Engine.u`
   contain the effect classes but their bytecode strings are not readable with
   plain `strings`.

Either way, extracting the table needs a runtime dump on Windows (Themida
unpacked in memory after reaching the real OEP) or a full `.u` decompile — a
static pass over this file cannot produce it. This matches the forum reports
only in the weak sense (the fallback exists in retail; see
`skill-fly-effects.md` §1.6 for the retail-capture evidence and the
`skill.py.4573` binding for skill 6); the table bytes themselves are not in the
clear in our DLL.

## 4. Resolution chain (what is proven, with sources)

1. `skillgrp.desc` empty for skill 6 (all levels) → no `desc` route
   (`skill-fly-effects.md`, `skillgrp.tsv`).
2. `skill.usk` has no `SkillVisualEffect` named `6`/`7`/`35`/`54`
   (`skill-visuals.tsv`, `skills-without-unique-effect.tsv`).
3. Retail shows cast `at_fatal_strike_ca` + flying `at_sonic_blast_fl` +
   impact `at_sonic_blast_ta` = authored visual `skill.py.4573`
   (user retail captures; `skill-fly-effects.md` §1.0–§1.6).
4. NPC ids 4573/5043 carry `desc=skill.py.4573` in `skillgrp` — the only
   data-file route to the same visual.
5. Player skill 6 reaches `skill.py.4573` through a native fallback in the
   retail client (MaxCheaters 222644; `FL2GameData` symbols exist in our DLL —
   `GetMSData` @fileoff `0x1C9E226`), but the table itself is not in the clear
   in this Themida 3.0–3.1.9.0 build (§2–§3). Skills 7/35/54 are the same
   empty-desc cast family, uncaptured in retail data
   (`skill-fly-effects.csv` rows `7`, `35`, `54`).

## 5. CSV

`engine-dll-skill-visual.csv` contains only ID rows that are confirmed by the
catalog chain above, with an empty `rva` where no DLL address exists. No rows
were invented from the binary, because none could be read from it.

## 6. What is needed next (if the table is required)

- A **memory dump on Windows**: run the Interlude client until a skill cast
  initializes `FL2GameData`, dump `engine.dll` from process memory, then map
  RVAs back to this file's image base (`0x10300000`). Static unpacking alone
  will not devirtualize the protected regions.
- Or a **`.u` decompile** of the client packages to check whether the fallback
  table actually lives in UnrealScript (the `skill.py` keys are consumed there).
