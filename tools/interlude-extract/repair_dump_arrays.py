#!/usr/bin/env python3
"""Fill dynamic-array payloads that the Cruma dump drops, from the original package bytes.

ExportPackageProperties.java writes `array_size` for every Array property but only writes
`object_array`/`int_array` when Cruma's extractor typed the array (Emitters, Skins). Every other
non-empty array (SceneManager.Actions, Actor.Touching, TerrainInfo bitmaps, ...) loses its elements.

This reads the decrypted .unr with ue2_props, takes the element type from the UnrealScript
declaration in the committed .uc dump (walking `extends`), and writes:
  - object element  -> "object_array": [{"index", "ref"}]   (same text as the Java dumper)
  - int element     -> "int_array": [...]
  - struct/other    -> "array_elements": "undecoded", "array_inner_type": T, "array_payload_bytes": N
and "array_decoder": "repair_dump_arrays.py" on every array it touched. Arrays that Cruma already
filled are re-decoded and must match, else this exits 1. A property with no declaration exits 1.

Usage (Mac, original client present):
  python3 tools/interlude-extract/repair_dump_arrays.py \
      --package "$HOME/Downloads/L2_Interlude_Client/Lineage II/maps/Lobby.unr" \
      --dump l2-unity/docs/interlude-ref/world/env/Lobby.unr.json.gz [--check]
"""
from __future__ import annotations

import argparse
import gzip
import json
import re
import struct
import sys
from collections import Counter
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import decrypt  # noqa: E402
import ue2_props  # noqa: E402

REPO = Path(__file__).resolve().parents[2]
SCRIPTS = REPO / "l2-unity/docs/interlude-ref/scripts"
DECODER = "repair_dump_arrays.py"
_CLASS_RE = re.compile(r"^class\s+(\w+)\s+extends\s+(\w+)", re.M)
_ARRAY_RE = re.compile(r"^\s*var(?:\([^)]*\))?[^;]*?\barray<\s*(?:export\s+)?(?:editinline\s+)?(\w+)\s*>\s+(\w+)\s*;", re.M)


class RawNumber(float):
    """Float that re-serialises with the dumper's exact text."""

    def __new__(cls, text: str):
        obj = super().__new__(cls, float(text))
        obj.text = text
        return obj


def load_json_text(text: str):
    return json.loads(text, parse_float=RawNumber)


def dump_json(v) -> str:
    """The Java dumper's layout: `{"k": v,"k2": v2}` / `[a,b]`, no trailing newline in the body."""
    if isinstance(v, dict):
        return "{" + ",".join(json.dumps(k, ensure_ascii=False) + ": " + dump_json(x) for k, x in v.items()) + "}"
    if isinstance(v, list):
        return "[" + ",".join(dump_json(x) for x in v) + "]"
    if isinstance(v, RawNumber):
        return v.text
    if isinstance(v, bool) or v is None or isinstance(v, (int, str)):
        return json.dumps(v, ensure_ascii=False)
    if isinstance(v, float):
        return repr(v)
    raise TypeError(type(v))


def load_script_types(root: Path) -> tuple[set[str], dict[str, str], dict[str, dict[str, str]]]:
    classes: set[str] = set()
    for f in root.glob("*.classes.txt"):
        classes.update(x.strip() for x in f.read_text(encoding="utf-8", errors="replace").splitlines() if x.strip())
    parent: dict[str, str] = {}
    arrays: dict[str, dict[str, str]] = {}
    for uc in root.glob("*.u/*.uc"):
        text = uc.read_text(encoding="utf-8", errors="replace")
        m = _CLASS_RE.search(text)
        if not m:
            continue
        parent[m.group(1)] = m.group(2)
        classes.add(m.group(1))
        arrays[m.group(1)] = {name: inner for inner, name in _ARRAY_RE.findall(text)}
    return classes, parent, arrays


def inner_type(cls: str, prop: str, parent: dict[str, str], arrays: dict[str, dict[str, str]]) -> str | None:
    seen = set()
    while cls and cls not in seen:
        seen.add(cls)
        t = arrays.get(cls, {}).get(prop)
        if t:
            return t
        cls = parent.get(cls, "")
    return None


def repair(pkg: ue2_props.Package, doc: dict, classes, parent, arrays) -> Counter:
    stats: Counter = Counter()
    if doc.get("export_count") != len(pkg.exports):
        raise SystemExit(f"ERROR dump has {doc.get('export_count')} exports, {pkg.name} has {len(pkg.exports)}")
    for exp in doc["exports"]:
        i = exp["export_index"]
        e = pkg.exports[i]
        if e.name != exp["name"] or pkg.class_name(e) != exp["class"]:
            raise SystemExit(f"ERROR export {i}: dump {exp['class']} {exp['name']} != package {pkg.class_name(e)} {e.name}")
        arr_props = [p for p in exp.get("properties") or [] if p.get("type") == "Array"]
        if not arr_props:
            continue
        binp = {(p.name, p.array_index): p for p in pkg.read_props(i).props if p.type == "Array"}
        for p in arr_props:
            where = f"{pkg.name} export {i} {exp['class']} {exp['name']}.{p['name']}"
            b = binp.get((p["name"], int(p.get("array_index") or 0)))
            if b is None:
                raise SystemExit(f"ERROR {where}: Array in dump, not in the package property stream")
            n = ue2_props.array_count(pkg, b.payload)
            if n != p.get("array_size"):
                raise SystemExit(f"ERROR {where}: package count {n} != dump array_size {p.get('array_size')}")
            if n == 0:
                continue
            t = inner_type(exp["class"], p["name"], parent, arrays)
            if t is None:
                raise SystemExit(f"ERROR {where}: no `array<...> {p['name']}` declaration in {exp['class']} or its parents under {SCRIPTS}")
            if t in classes:
                refs = ue2_props.decode_object_array(pkg, b.payload)
                got = [{"index": r, "ref": pkg.ref(r)} for r in refs]
                if p.get("object_array"):
                    if [x["index"] for x in p["object_array"]] != refs:
                        raise SystemExit(f"ERROR {where}: Cruma object_array {p['object_array']} != package {got}")
                    stats["object_array_already_present_and_equal"] += 1
                    continue
                p["object_array"] = got
                p["array_decoder"] = DECODER
                stats[f"object_array_filled:{exp['class']}.{p['name']}"] += 1
            elif t.lower() == "int":
                _, q = ue2_props.read_index(b.payload, 0, pkg.version)
                if len(b.payload) - q != 4 * n:
                    raise SystemExit(f"ERROR {where}: array<int> of {n} has {len(b.payload) - q} payload bytes")
                vals = list(struct.unpack_from(f"<{n}i", b.payload, q))
                if p.get("int_array"):
                    if p["int_array"] != vals:
                        raise SystemExit(f"ERROR {where}: Cruma int_array differs from package")
                    stats["int_array_already_present_and_equal"] += 1
                    continue
                p["int_array"] = vals
                p["array_decoder"] = DECODER
                stats[f"int_array_filled:{exp['class']}.{p['name']}"] += 1
            else:
                if p.get("object_array") or p.get("int_array"):
                    raise SystemExit(f"ERROR {where}: Cruma wrote elements for array<{t}>, which is not an object/int array")
                p["array_elements"] = "undecoded"
                p["array_inner_type"] = t
                p["array_payload_bytes"] = len(b.payload)
                p["array_decoder"] = DECODER
                stats[f"undecoded_struct:{exp['class']}.{p['name']}<{t}>"] += 1
    return stats


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--package", type=Path, required=True, help="original (encrypted) .unr from the client")
    ap.add_argument("--dump", type=Path, required=True, help=".unr.json.gz or .json written by ExportPackageProperties.java")
    ap.add_argument("--scripts", type=Path, default=SCRIPTS)
    ap.add_argument("--check", action="store_true", help="exit 1 when the dump is not already repaired")
    args = ap.parse_args(argv)

    raw = args.package.read_bytes()
    data = raw if decrypt.is_upackage(raw) else decrypt.decrypt_xor_package(raw, args.package.name)
    pkg = ue2_props.Package(data, args.package.name)
    gz = args.dump.name.endswith(".gz")
    text = (gzip.decompress(args.dump.read_bytes()) if gz else args.dump.read_bytes()).decode("utf-8")
    body = text.rstrip("\n")
    trailer = text[len(body):]
    doc = load_json_text(body)
    if dump_json(doc) != body:
        raise SystemExit(f"ERROR {args.dump}: cannot re-serialise byte-identically before repair; refusing to rewrite")
    classes, parent, arrays = load_script_types(args.scripts)
    if not arrays:
        raise SystemExit(f"ERROR no .uc declarations under {args.scripts}")
    stats = repair(pkg, doc, classes, parent, arrays)
    out = dump_json(doc) + trailer
    for k, v in sorted(stats.items()):
        print(f"[repair_dump_arrays] {args.dump.name} {k}: {v}")
    if out == text:
        print(f"[repair_dump_arrays] {args.dump} already carries every decodable array element")
        return 0
    if args.check:
        print(f"ERROR {args.dump} is missing array elements; run without --check", file=sys.stderr)
        return 1
    blob = out.encode("utf-8")
    args.dump.write_bytes(gzip.compress(blob, mtime=0) if gz else blob)
    print(f"[repair_dump_arrays] wrote {args.dump}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
