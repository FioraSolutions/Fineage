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

`source` is `mobius` for an `etcitem_type`, `mobius:action:<DEFAULT_ACTION>` for the action
default and `client` for the 36 ids the Interlude client has and the pinned CT 0 datapack does
not (the `Rune of ...` set 9210-9215 and the `10001..10030` scroll set, which is the grade-variant
duplicate of the same enchant scrolls). Those rows are `scrl_enchant_wp`/`scrl_enchant_am`
because their own `Itemname-e` name says so; a client-only id whose name does not name a kind and
that the server does not type is a hard error, never a `none` guess.

Nothing in the client derives a kind from columns again: `InterludeEtcItemType` now only looks the
id up here, and an id that is missing from this table is logged with the item id.

  python3 tools/interlude-extract/build_etcitem_type.py \\
      --mobius ref/mobius-ct0-interlude --items l2-unity/Assets/StreamingAssets/Data/Meta/EtcItemgrp_interlude.txt
  python3 tools/interlude-extract/build_etcitem_type.py ... --check
"""
from __future__ import annotations

import argparse
import csv
import re
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
OUT = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/EtcItemType_Interlude.tsv"
NAME_TABLE = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Itemname-e_interlude.txt"
PIN = Path("/Users/nikitarakitin/Projects/Fineage-Backend/tools")

SHOT_ACTIONS = {"SOULSHOT", "SPIRITSHOT", "FISHINGSHOT", "SUMMON_SOULSHOT", "SUMMON_SPIRITSHOT"}
DEFAULT = "none"

# Client-only ids (the pinned CT 0 datapack does not have them) whose own item name names the
# kind. The name is the evidence, so this maps a name pattern, not "any client-only id".
CLIENT_ONLY_BY_NAME = (
    (re.compile(r"^(Blessed )?(Crystal )?Scroll: Enchant Weapon", re.IGNORECASE), "scrl_enchant_wp"),
    (re.compile(r"^(Blessed )?(Crystal )?Scroll: Enchant Armor", re.IGNORECASE), "scrl_enchant_am"),
)

# The `Rune of ...` set (9210-9215) is absent from the datapack; no name pattern can say which
# etcitem_type it would get, so it is listed with the client row it takes its `family` from.
CLIENT_ONLY_EXPLICIT = {
    9210: ("scroll", "client:9210-9215 family=scroll, absent from CT 0 datapack"),
    9211: ("scroll", "client:9210-9215 family=scroll, absent from CT 0 datapack"),
    9212: ("scroll", "client:9210-9215 family=scroll, absent from CT 0 datapack"),
    9213: ("scroll", "client:9210-9215 family=scroll, absent from CT 0 datapack"),
    9214: ("scroll", "client:9210-9215 family=scroll, absent from CT 0 datapack"),
    9215: ("scroll", "client:9210-9215 family=scroll, absent from CT 0 datapack"),
}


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


def client_ids(items_txt: Path) -> list[int]:
    rows = list(csv.DictReader(items_txt.open(encoding="utf-8-sig"), delimiter="\t", quoting=csv.QUOTE_NONE))
    if not rows or "id" not in rows[0]:
        raise SystemExit(f"{items_txt}: no id column")
    return [int(r["id"]) for r in rows if r.get("id", "").isdigit()]


def item_names(name_txt: Path) -> dict[int, str]:
    rows = list(csv.DictReader(name_txt.open(encoding="utf-8-sig"), delimiter="\t", quoting=csv.QUOTE_NONE))
    return {int(r["id"]): r.get("name", "") for r in rows if r.get("id", "").isdigit()}


def table(mobius: dict[int, tuple[str, str]], ids: list[int], names: dict[int, str]) -> list[str]:
    rows: list[str] = []
    for item_id in sorted(ids):
        if item_id in mobius:
            kind, source = mobius[item_id]
        elif item_id in CLIENT_ONLY_EXPLICIT:
            kind, source = CLIENT_ONLY_EXPLICIT[item_id]
        else:
            name = names.get(item_id, "")
            kind = next((k for pattern, k in CLIENT_ONLY_BY_NAME if pattern.search(name)), None)
            if kind is None:
                raise SystemExit(
                    f"item {item_id} {name!r}: absent from the pinned CT 0 datapack and its name does not"
                    " name a kind; extend CLIENT_ONLY_BY_NAME/CLIENT_ONLY_EXPLICIT with the evidence,"
                    " do not default it")
            source = "client"
        rows.append(f"{item_id}\t{kind}\t{source}")
    return rows


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--mobius", required=True, type=Path,
                    help="L2J_Mobius_CT_0_Interlude checkout (tools/mobius_pin.py refuses other chronicles)")
    ap.add_argument("--items", required=True, type=Path,
                    help="the client EtcItemgrp table the ids must be generated for")
    ap.add_argument("--check", action="store_true", help="exit 1 when the committed table differs; write nothing")
    args = ap.parse_args(argv)

    items_dir = args.mobius / "dist/game/data/stats/items"
    if not items_dir.is_dir():
        raise SystemExit(f"{args.mobius}: no dist/game/data/stats/items; point --mobius at the CT 0 checkout")
    if PIN.is_dir():
        sys.path.insert(0, str(PIN))
        import mobius_pin  # noqa: PLC0415
        mobius_pin.require_pinned_ct0(items_dir, "dist/game/data/stats/items")

    mobius = mobius_rows(items_dir)
    rows = table(mobius, client_ids(args.items), item_names(NAME_TABLE))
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
