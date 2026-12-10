#!/usr/bin/env python3
"""npcgrp quest lists -> StreamingAssets/Data/Meta/NpcQuestList_interlude.txt (one source of truth).

Retail NpcGrp row carries the quest ids an NPC offers (npcgrp.tsv columns unk1_cnt/unk1_tab).
The engine's IsShowQuestMark (Engine.dll 0x1062ae30) walks exactly that list. Fineage's runtime
Npcgrp_Classic.txt has no quest column, so this generator writes the list next to questname and
CI (--check) fails when the generated file drifts from npcgrp.tsv.

Quest id 0 entries are the retail "no quest" filler (gremlin 20001 has [0]); they are not
written. Every other id must exist as a questname step-1 row, or the generator fails naming it.
"""
import argparse
import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
NPCGRP = os.path.join(ROOT, "l2-unity/docs/interlude-ref/dats/npcgrp.tsv")
QUESTNAME = os.path.join(ROOT, "l2-unity/Assets/StreamingAssets/Data/Meta/Questname-e_interlude.txt")
OUT = os.path.join(ROOT, "l2-unity/Assets/StreamingAssets/Data/Meta/NpcQuestList_interlude.txt")
HEADER = "npc_id\tquest_ids"


def parse_list(raw, npc_id):
    raw = raw.strip()
    if not (raw.startswith("[") and raw.endswith("]")):
        raise SystemExit(f"npcgrp {npc_id}: unk1_tab is not a list: {raw!r}")
    body = raw[1:-1].strip()
    return [int(x) for x in body.split(",")] if body else []


def questname_step1_ids():
    ids = set()
    with open(QUESTNAME, encoding="utf-8-sig") as f:
        next(f)
        for line in f:
            cols = line.rstrip("\n").split("\t")
            if cols[2] == "1":
                ids.add(int(cols[1]))
    return ids


def build():
    known = questname_step1_ids()
    out = [HEADER]
    with open(NPCGRP, encoding="utf-8") as f:
        header = f.readline().rstrip("\n").split("\t")
        cnt_col = header.index("unk1_cnt")
        tab_col = cnt_col + 1
        if header[tab_col] != "unk1_tab":
            raise SystemExit(f"{NPCGRP}: expected unk1_tab after unk1_cnt, got {header[tab_col]!r}")
        for line in f:
            cols = line.rstrip("\n").split("\t")
            npc_id = int(cols[0])
            quests = parse_list(cols[tab_col], npc_id)
            if len(quests) != int(cols[cnt_col]):
                raise SystemExit(f"npcgrp {npc_id}: unk1_cnt={cols[cnt_col]} but unk1_tab has {len(quests)} ids")
            quests = [q for q in quests if q != 0]
            if not quests:
                continue
            for q in quests:
                if q not in known:
                    raise SystemExit(f"npcgrp {npc_id}: quest {q} has no questname step-1 row in {QUESTNAME}")
            out.append(f"{npc_id}\t{','.join(str(q) for q in quests)}")
    return "\n".join(out) + "\n"


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--check", action="store_true")
    a = ap.parse_args()
    text = build()
    if a.check:
        cur = open(OUT, encoding="utf-8").read() if os.path.exists(OUT) else None
        if cur != text:
            print(f"{OUT} is stale or missing; run: python3 scripts/gen-npc-quest-list.py", file=sys.stderr)
            return 1
        print(f"ok: {OUT} matches npcgrp.tsv ({text.count(chr(10)) - 1} NPCs)")
        return 0
    with open(OUT, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)
    print(f"wrote {OUT} ({text.count(chr(10)) - 1} NPCs)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
