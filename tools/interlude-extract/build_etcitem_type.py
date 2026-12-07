#!/usr/bin/env python3
"""The one source of the etc-item kind: the Mobius CT 0 Interlude server templates.

Interlude's `etcitemgrp.dat` has no `etcitem_type`. The kind is a server rule (Mobius
`dist/game/data/stats/items/*.xml`, `<set name="etcitem_type" val="...">`), so the client
reads it from a generated table instead of guessing it from drop art, drop sound or an icon:

  l2-unity/Assets/StreamingAssets/Data/Meta/EtcItemType_Interlude.tsv
  id <TAB> kind <TAB> source

`kind` is Mobius `EtcItemType` as lowercase text (`scrl_enchant_wp`, `elixir`, `soul_shot`, ...).
When the XML names no kind, the row records the server's default instead of an empty cell:

  none       the item has no etcitem_type (Mobius EtcItemType.NONE)
  soul_shot  Mobius types shots by `default_action` SOULSHOT/SPIRITSHOT/FISHINGSHOT and the
             `*Shot(s)` handler, not by etcitem_type. That is the same server rule the zone
             uses (`ShotRules` / `ZoneWorldShots.IsShot`), so the client reads it here.

`source` is `mobius` for an `etcitem_type` and `mobius:action:<DEFAULT_ACTION>` for the
action default. A few ids exist in the client `etcitemgrp` and not in the pinned CT 0
datapack (the `Rune of ...` set 9210-9215 and the `10001..10030` scroll set); their kind is
taken from the server row they are a duplicate of, matched on the whole `etcitemgrp` row —
every column except `id`/`tag` must be byte-identical to a row the datapack describes:

  source = `client:row-identical-to:<server ids>`

That is evidence, not a guess: the blessed scrolls 10021-10030 are identical to 6569-6578,
so they come out `bless_scrl_enchant_wp/am`, while 10001-10020 are identical to the plain
729-962 scrolls and come out `scrl_enchant_wp/am`. An id with no identical server row, or
with identical rows that disagree on the kind, is a hard error naming the id and its name —
nothing is defaulted and nothing is read from the item's art, sound or name.

  python3 tools/interlude-extract/build_etcitem_type.py \\
      --mobius ref/mobius-ct0-interlude --items l2-unity/Assets/StreamingAssets/Data/Meta/EtcItemgrp_interlude.txt
  python3 tools/interlude-extract/build_etcitem_type.py ... --check
"""
from __future__ import annotations

import argparse
import csv
import sys
import xml.etree.ElementTree as ET
from collections import defaultdict
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
OUT = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/EtcItemType_Interlude.tsv"
PIN = Path("/Users/nikitarakitin/Projects/Fineage-Backend/tools")

SHOT_ACTIONS = {"SOULSHOT", "SPIRITSHOT", "FISHINGSHOT", "SUMMON_SOULSHOT", "SUMMON_SPIRITSHOT"}
DEFAULT = "none"

# Columns an `etcitemgrp` row carries besides the id: two items are duplicates of each other
# only when every one of them matches. `tag` is the dump's row marker, not item data.
ROW_KEY_COLUMNS = ("tag", "id")


def mobius_rows(items_dir: Path) -> dict[int, tuple[str, str]]:
    """id -> (kind, source) for every EtcItem of the datapack."""
    out: dict[int, tuple[str, str]] = {}
    builder = lambda: ET.XMLParser(target=ET.TreeBuilder(insert_comments=True))  # noqa: E731
    for xml in sorted(items_dir.glob("*.xml")):
        for item in ET.parse(xml, parser=builder()).getroot().iter("item"):
            if item.get("type") != "EtcItem":
                continue
            item_id = int(item.get("id"))
            sets = {s.get("name"): s.get("val") for s in item.findall("set")}
            etc_type = (sets.get("etcitem_type") or "").strip().lower()
            action = (sets.get("default_action") or "").strip().upper()
            if etc_type:
                out[item_id] = (etc_type, "mobius")
            elif action in SHOT_ACTIONS:
                # The server's shot rule: an action of *SHOT, the zone then picks the charge kind.
                out[item_id] = ("soul_shot", f"mobius:action:{action}")
            else:
                out[item_id] = (DEFAULT, "mobius")
    return out


def client_rows(items_txt: Path) -> dict[int, dict[str, str]]:
    """id -> the whole client `etcitemgrp` row, as the dump wrote it."""
    with items_txt.open(encoding="utf-8-sig", errors="replace") as handle:
        reader = csv.DictReader(handle, delimiter="\t", quoting=csv.QUOTE_NONE)
        if reader.fieldnames is None or "id" not in reader.fieldnames:
            raise SystemExit(f"{items_txt}: no id column")
        rows: dict[int, dict[str, str]] = {}
        for row in reader:
            raw = row.get("id", "")
            if raw.isdigit():
                rows[int(raw)] = row
    if not rows:
        raise SystemExit(f"{items_txt}: no item rows")
    return rows


def item_names(name_txt: Path) -> dict[int, str]:
    with name_txt.open(encoding="utf-8-sig", errors="replace") as handle:
        reader = csv.DictReader(handle, delimiter="\t", quoting=csv.QUOTE_NONE)
        return {int(r["id"]): r.get("name", "") for r in reader if r.get("id", "").isdigit()}


def row_signature(row: dict[str, str]) -> tuple[tuple[str, str], ...]:
    """Every `etcitemgrp` column of the row except the id and the dump's `tag` marker."""
    return tuple(sorted((k, (v or "").strip()) for k, v in row.items() if k not in ROW_KEY_COLUMNS))


def table(mobius: dict[int, tuple[str, str]], rows: dict[int, dict[str, str]],
          names: dict[int, str]) -> list[str]:
    by_signature: dict[tuple[tuple[str, str], ...], list[int]] = defaultdict(list)
    for item_id, (_, _source) in mobius.items():
        row = rows.get(item_id)
        if row is not None:
            by_signature[row_signature(row)].append(item_id)

    out: list[str] = []
    for item_id in sorted(rows):
        if item_id in mobius:
            kind, source = mobius[item_id]
        else:
            name = names.get(item_id, "")
            # Same `etcitemgrp` row in every column: the server describes this item, only under
            # its original id. The kind comes from that row, never from the art, sound or name.
            peers = sorted(by_signature.get(row_signature(rows[item_id]), []))
            kinds = {mobius[p][0] for p in peers}
            if not peers:
                raise SystemExit(
                    f"item {item_id} {name!r}: absent from the pinned CT 0 datapack and no "
                    "etcitemgrp row of the table is identical to it; the kind has no server "
                    "source, so it is not defaulted — add the server row it duplicates")
            if len(kinds) != 1:
                raise SystemExit(
                    f"item {item_id} {name!r}: the identical server rows {peers} disagree on the "
                    f"kind ({sorted(kinds)}); the duplicate is not a single item")
            kind = kinds.pop()
            source = "client:row-identical-to:" + ",".join(str(p) for p in peers[:8])
        out.append(f"{item_id}\t{kind}\t{source}")
    return out


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--mobius", required=True, type=Path,
                    help="L2J_Mobius_CT_0_Interlude checkout (tools/mobius_pin.py refuses other chronicles)")
    ap.add_argument("--items", required=True, type=Path,
                    help="the client EtcItemgrp table the ids must be generated for")
    ap.add_argument("--names", type=Path, default=REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Itemname-e_interlude.txt",
                    help="client item names, used only to name an id in an error")
    ap.add_argument("--check", action="store_true", help="exit 1 when the committed table differs; write nothing")
    ap.add_argument("--allow-unpinned", action="store_true",
                    help="accept a CT 0 checkout that is not the pinned commit (still refuses other chronicles)")
    args = ap.parse_args(argv)

    items_dir = args.mobius / "dist/game/data/stats/items"
    if not items_dir.is_dir():
        raise SystemExit(f"{args.mobius}: no dist/game/data/stats/items; point --mobius at the CT 0 checkout")
    if PIN.is_dir():
        sys.path.insert(0, str(PIN))
        import mobius_pin  # noqa: PLC0415
        mobius_pin.require_pinned_ct0(items_dir, "dist/game/data/stats/items",
                                      allow_unpinned=args.allow_unpinned)

    mobius = mobius_rows(items_dir)
    rows = table(mobius, client_rows(args.items), item_names(args.names))
    text = "id\tkind\tsource\n" + "\n".join(rows) + "\n"

    if args.check:
        current = OUT.read_text(encoding="utf-8") if OUT.is_file() else ""
        if current != text:
            have = set(current.splitlines()) - {"id\tkind\tsource"}
            want = set(text.splitlines()) - {"id\tkind\tsource"}
            for row in sorted(want - have)[:20]:
                print(f"missing row: {row}", file=sys.stderr)
            for row in sorted(have - want)[:20]:
                print(f"stale row: {row}", file=sys.stderr)
            print(f"EtcItemType_Interlude.tsv is stale: {len(want - have)} missing, {len(have - want)} stale",
                  file=sys.stderr)
            return 1
        print(f"EtcItemType_Interlude.tsv matches {len(rows)} items")
        return 0

    OUT.write_text(text, encoding="utf-8")
    kinds: dict[str, int] = {}
    for row in rows:
        kind = row.split("\t")[1]
        kinds[kind] = kinds.get(kind, 0) + 1
    print(f"wrote {len(rows)} rows to {OUT.relative_to(REPO)}")
    for kind, count in sorted(kinds.items(), key=lambda kv: (-kv[1], kv[0])):
        print(f"  {kind}: {count}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
