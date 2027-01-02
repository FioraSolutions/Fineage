#!/usr/bin/env python3
"""Material *.props.txt from the lossless UE2 property dump.

umodel only registers the classes in REGISTER_MATERIAL_CLASSES
(UE Viewer UnMaterial2.h): ConstantColor, BitmapMaterial, Palette, Shader,
Combiner, Texture, Cubemap, FinalBlend, TexEnvMap, TexOscillator, TexPanner,
TexRotator, TexScaler. ColorModifier and the other Modifier subclasses are
not in that list, so umodel reports "Unknown class" and writes no props.

Every Material subclass is rendered from an ExportPackageProperties dump
(the same reader that writes docs/interlude-ref). Object references use the
committed props form Class'Package.Group.Name' (export outer chain) or the
import package chain from qualified_ref / import table; ungrouped exports use
Class'Package.Name'. umodel is not called. Base Texture
pixels stay on ExportNamedTextures.
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from collections import Counter
from pathlib import Path

from brush_face_class import KIND_MATERIAL, ExportIndex, Face, index

REPO = Path(__file__).resolve().parents[2]
ENV_DUMPS = REPO / "l2-unity" / "docs" / "interlude-ref" / "world" / "env"
TEX_ASSETS = REPO / "l2-unity" / "Assets" / "Resources" / "Data" / "Textures"
STATIC_MESHES = REPO / "l2-unity" / "Assets" / "Resources" / "Data" / "StaticMeshes"
LOBBY_JSON = ENV_DUMPS / "Lobby.json"
BRUSHES_JSON = (
    REPO / "l2-unity" / "Assets" / "Resources" / "Data" / "Maps" / "l2_lobby" / "Meta" / "Brushes.json"
)

# gildor2/UEViewer Unreal/UnrealMaterial/UnMaterial2.h REGISTER_MATERIAL_CLASSES,
# with the leading U stripped. This is the set umodel can export. It is the
# audit comparison, not a filter on what this module will render.
UMODEL_SUPPORTED_MATERIAL_CLASSES = frozenset({
    "ConstantColor",
    "BitmapMaterial",
    "Palette",
    "Shader",
    "Combiner",
    "Texture",
    "Cubemap",
    "FinalBlend",
    "TexEnvMap",
    "TexOscillator",
    "TexPanner",
    "TexRotator",
    "TexScaler",
})

_EXPORT_REF = re.compile(r"^export:([^:]+):(\d+):([^:]+):(.*)$")
_IMPORT_REF = re.compile(r"^import:([^:]*):([^:]+):(.*)$")
_SKIN_REF = re.compile(r"([A-Za-z_][A-Za-z0-9_]*)'[^']+'")
_PROPS_OBJ_REF = re.compile(r"([A-Za-z_][A-Za-z0-9_]*)'([^']+)'")
PROPS_INDEX = (
    REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/ue2-props-index.tsv"
)
UTX_DUMP_DIRS = (
    ENV_DUMPS,
    REPO / "l2-unity/docs/interlude-ref/packages/run8-utx-dumps",
)
CHAIN_SKIP_KINDS = frozenset({"staticmesh", "materials"})

_COMBINE_OP = {
    0: "CO_Use_Color_From_Material1",
    1: "CO_Use_Color_From_Material2",
    2: "CO_Multiply",
    3: "CO_Add",
    4: "CO_Subtract",
    5: "CO_AlphaBlend_With_Mask",
    6: "CO_Add_With_Mask_Modulation",
    7: "CO_Use_Color_From_Mask",
}
_ALPHA_OP = {
    0: "AO_Use_Mask",
    1: "AO_Multiply",
    2: "AO_Add",
    3: "AO_Use_Alpha_From_Material1",
    4: "AO_Use_Alpha_From_Material2",
}
_FADE_TYPE = {0: "FC_Linear", 1: "FC_Sinusoidal"}

_COMBINER_DEFAULTS: dict[str, str] = {
    "CombineOperation": "CO_Use_Color_From_Material1 (0)",
    "AlphaOperation": "AO_Use_Mask (0)",
    "Material1": "None",
    "Material2": "None",
    "Mask": "None",
    "InvertMask": "false",
    "Modulate2X": "false",
    "Modulate4X": "false",
}
_COMBINER_ORDER = [
    "CombineOperation",
    "AlphaOperation",
    "Material1",
    "Material2",
    "Mask",
    "InvertMask",
    "Modulate2X",
    "Modulate4X",
]
_MATERIAL_TAIL = [
    "FallbackMaterial = None",
    "DefaultMaterial = None",
    "SurfaceType = 0",
    "bUseTextureAsHeat = false",
    "HeatMaterial = None",
]
_FADECOLOR_DEFAULTS: dict[str, str] = {
    "Color1": "(B=255,G=255,R=255,A=255)",
    "Color2": "(B=255,G=255,R=255,A=255)",
    "FadePeriod": "1",
    "FadePhase": "0",
    "ColorFadeType": "FC_Linear (0)",
    "FallbackMaterial": "None",
    "DefaultMaterial": "None",
    "SurfaceType": "0",
    "bUseTextureAsHeat": "false",
    "HeatMaterial": "None",
}
# Native/matrix fields in a lossless TexModifier dump — not authorship props.
_TEX_MODIFIER_DUMP_SKIP = frozenset({"M", "CurrentVJitter"})

_OSC_TYPE = {
    0: "OT_Pan",
    1: "OT_Stretch",
    2: "OT_StretchRepeat",
    3: "OT_Jitter",
}

_FADECOLOR_ORDER = [
    "Color1",
    "Color2",
    "FadePeriod",
    "FadePhase",
    "ColorFadeType",
    "FallbackMaterial",
    "DefaultMaterial",
    "SurfaceType",
    "bUseTextureAsHeat",
    "HeatMaterial",
]


def ubyte(value: int) -> int:
    return int(value) & 0xFF


def fmt_float(value: float) -> str:
    return format(float(value), ".9g")


class Dump:
    """One ExportPackageProperties JSON document."""

    def __init__(self, doc: dict, path: Path) -> None:
        self.path = path
        self.package = str(doc.get("package") or path.stem)
        self.exports: list[dict] = list(doc.get("exports") or [])
        self.imports: list[dict] = list(doc.get("imports") or [])
        self.by_index: dict[int, dict] = {}
        for exp in self.exports:
            self.by_index[int(exp["export_index"])] = exp
        self.import_by_slot: dict[int, dict] = {}
        for imp in self.imports:
            self.import_by_slot[int(imp["import_index"])] = imp

    @classmethod
    def load(cls, path: Path) -> "Dump":
        return cls(json.loads(path.read_text(encoding="utf-8")), path)

    def group_of(self, exp: dict) -> str:
        """Immediate outer Package name. That is the UE2 group in Class'Group.Name'."""
        seen: set[int] = set()
        current = exp
        while current is not None:
            idx = int(current["export_index"])
            if idx in seen:
                break
            seen.add(idx)
            outer = current.get("outer") or "none"
            match = _EXPORT_REF.match(outer)
            if not match:
                return ""
            parent = self.by_index.get(int(match.group(2)))
            if parent is None:
                return ""
            if parent.get("class") == "Package":
                return str(parent.get("name") or "")
            current = parent
        return ""

    def find(self, name: str, ue_class: str, group: str) -> dict | None:
        hits = [
            exp for exp in self.exports
            if str(exp.get("name", "")).lower() == name.lower()
            and str(exp.get("class", "")).lower() == ue_class.lower()
        ]
        if group:
            hits = [exp for exp in hits if self.group_of(exp).lower() == group.lower()]
        if len(hits) != 1:
            return None
        return hits[0]

    def _parent_export(self, exp: dict) -> dict | None:
        outer_idx = exp.get("outer_index")
        if outer_idx is not None and int(outer_idx) > 0:
            return self.by_index.get(int(outer_idx) - 1)
        outer = exp.get("outer") or "none"
        match = _EXPORT_REF.match(outer)
        if match:
            return self.by_index.get(int(match.group(2)))
        return None

    def qualified_export_path(self, exp: dict) -> str:
        """Package.Group.Name from export outer chain (same idea as terrain_map_ref._object_path)."""
        groups: list[str] = []
        seen: set[int] = set()
        parent = self._parent_export(exp)
        while parent is not None:
            idx = int(parent["export_index"])
            if idx in seen:
                break
            seen.add(idx)
            name = str(parent.get("name") or "")
            if name:
                groups.insert(0, name)
            if (parent.get("outer") or "none") == "none" and int(parent.get("outer_index") or 0) == 0:
                break
            parent = self._parent_export(parent)
        tail = [g for g in groups if g] + [str(exp.get("name") or "")]
        pkg = canonical_package_name(self.package)
        return ".".join([p for p in [pkg, *tail] if p])

    def qualified_import_path(self, class_package: str, cls: str, name: str) -> str:
        hits = [
            imp for imp in self.imports
            if imp.get("class_package") == class_package
            and imp.get("class_name") == cls
            and imp.get("object_name") == name
        ]
        if len(hits) != 1:
            return ""
        parts: list[str] = []
        seen: set[int] = set()
        current = hits[0]
        for _ in range(32):
            slot = int(current["import_index"])
            if slot in seen:
                break
            seen.add(slot)
            parts.insert(0, str(current.get("object_name") or ""))
            pkg_idx = int(current.get("package_index") or 0)
            if pkg_idx == 0:
                break
            if pkg_idx > 0:
                raise ValueError(f"import outer {pkg_idx} is export in {self.package}")
            current = self.import_by_slot[-pkg_idx - 1]
        if not parts:
            return ""
        parts[0] = canonical_package_name(parts[0])
        return ".".join(p for p in parts if p)

    def object_token(self, ref: str, prop: dict | None = None) -> str:
        if not ref or ref == "none":
            return "None"
        if prop is not None:
            qualified = prop.get("qualified_ref")
            if qualified:
                imported = _IMPORT_REF.match(ref)
                if imported:
                    cls = imported.group(2)
                    return f"{cls}'{qualified}'"
        export = _EXPORT_REF.match(ref)
        if export:
            _pkg, idx, cls, name = export.groups()
            target = self.by_index.get(int(idx))
            if target is not None:
                return f"{cls}'{self.qualified_export_path(target)}'"
            return f"{cls}'{name}'"
        imported = _IMPORT_REF.match(ref)
        if imported:
            class_package, cls, name = imported.groups()
            qualified = self.qualified_import_path(class_package, cls, name)
            if qualified:
                return f"{cls}'{qualified}'"
            group = self._import_group(class_package, cls, name)
            pkg = asset_package_name(class_package)
            if group:
                return f"{cls}'{pkg}.{group}.{name}'"
            return f"{cls}'{pkg}.{name}'"
        raise ValueError(f"unparsed object ref {ref} in package {self.package}")

    def _import_group(self, class_package: str, cls: str, name: str) -> str:
        hits = [
            imp for imp in self.imports
            if imp.get("class_package") == class_package
            and imp.get("class_name") == cls
            and imp.get("object_name") == name
        ]
        if len(hits) != 1:
            raise ValueError(
                f"package {self.package}: import {class_package}.{cls}.{name} "
                f"matches {len(hits)} import rows; cannot resolve group from import table"
            )
        outer = str(hits[0].get("package") or "")
        match = _IMPORT_REF.match(outer)
        if match and match.group(2) == "Package":
            return match.group(3)
        raise ValueError(
            f"package {self.package}: import {class_package}.{cls}.{name} "
            f"outer {outer!r} is not import:…:Package:Group"
        )

    def format_value(self, prop: dict, ue_class: str = "") -> str:
        kind = prop.get("type")
        name = str(prop.get("name") or "")
        if kind == "Bool":
            return "true" if prop.get("value") else "false"
        if kind == "Float":
            return fmt_float(prop["value"])
        if kind in ("Int", "Byte"):
            value = int(prop["value"])
            if name in ("UOscillationType", "VOscillationType") and value in _OSC_TYPE:
                return f"{_OSC_TYPE[value]} ({value})"
            if ue_class == "Combiner" and name == "CombineOperation" and value in _COMBINE_OP:
                return f"{_COMBINE_OP[value]} ({value})"
            if ue_class == "Combiner" and name == "AlphaOperation" and value in _ALPHA_OP:
                return f"{_ALPHA_OP[value]} ({value})"
            if ue_class == "FadeColor" and name == "ColorFadeType" and value in _FADE_TYPE:
                return f"{_FADE_TYPE[value]} ({value})"
            return str(value)
        if kind in ("Name", "Str", "Class"):
            value = prop.get("value")
            if value is None:
                raise ValueError(f"property {prop.get('name')} has no value")
            return str(value)
        if kind == "Object":
            return self.object_token(str(prop.get("ref") or "none"), prop)
        if kind == "Vector" or (kind == "Struct" and prop.get("vector")):
            vec = prop.get("vector") or prop.get("value") or {}
            return "(X={x},Y={y},Z={z})".format(**{k: fmt_float(vec[k]) for k in ("x", "y", "z")})
        if kind == "Rotator" or (kind == "Struct" and prop.get("rotator")):
            rot = prop.get("rotator") or prop.get("value") or {}
            return "{{ Yaw={yaw}, Pitch={pitch}, Roll={roll} }}".format(
                yaw=int(rot["yaw"]), pitch=int(rot["pitch"]), roll=int(rot["roll"]),
            )
        if kind == "Struct" and prop.get("color"):
            color = prop["color"]
            return "(B={b},G={g},R={r},A={a})".format(
                b=ubyte(color["b"]),
                g=ubyte(color["g"]),
                r=ubyte(color["r"]),
                a=ubyte(color["a"]),
            )
        if kind == "Struct":
            struct = prop.get("struct") or "Struct"
            return f"(struct {struct})"
        if kind in ("Array", "FixedArray"):
            return self._format_array(prop)
        raise ValueError(
            f"property {prop.get('name')} type {kind} is not rendered "
            "(the property dump has no value this writer knows)"
        )

    def _format_array(self, prop: dict) -> str:
        objects = prop.get("object_array") or []
        ints = prop.get("int_array") or []
        if objects:
            tokens = [self.object_token(str(item.get("ref") or "none"), item) for item in objects]
            return "( " + ", ".join(tokens) + " )"
        if ints:
            return "( " + ", ".join(str(int(v)) for v in ints) + " )"
        size = prop.get("array_size", 0)
        return f"(array size={size}; elements not stored in the property dump)"

    def _props_map(self, exp: dict) -> dict[str, str]:
        ue_class = str(exp.get("class") or "")
        out: dict[str, str] = {}
        for prop in exp.get("properties") or []:
            name = str(prop["name"])
            if name in _TEX_MODIFIER_DUMP_SKIP:
                continue
            if "array_index" in prop and int(prop["array_index"]) == 0:
                # UE2 stores Modulate2X on some combiners as a single-element array.
                pass
            elif "array_index" in prop:
                name = f"{name}[{int(prop['array_index'])}]"
            out[name] = self.format_value(prop, ue_class)
            if "array_index" in prop and int(prop["array_index"]) == 0:
                out[str(prop["name"])] = out[name]
        return out

    def render(self, exp: dict) -> str:
        ue_class = str(exp.get("class") or "")
        if ue_class == "Combiner":
            merged = dict(_COMBINER_DEFAULTS)
            merged.update(self._props_map(exp))
            lines = [f"{key} = {merged[key]}" for key in _COMBINER_ORDER if key in merged]
            lines.extend(_MATERIAL_TAIL)
            return "\n".join(lines) + "\n"
        if ue_class == "FadeColor":
            merged = dict(_FADECOLOR_DEFAULTS)
            merged.update(self._props_map(exp))
            lines = [f"{key} = {merged[key]}" for key in _FADECOLOR_ORDER]
            return "\n".join(lines) + "\n"
        lines: list[str] = []
        for prop in exp.get("properties") or []:
            name = str(prop["name"])
            if name in _TEX_MODIFIER_DUMP_SKIP:
                continue
            if "array_index" in prop:
                name = f"{name}[{int(prop['array_index'])}]"
            lines.append(f"{name} = {self.format_value(prop, ue_class)}")
        return "\n".join(lines) + ("\n" if lines else "")


def dump_filename_matches(path: Path, package: str) -> bool:
    stem = package.lower()
    name = path.name.lower()
    return name in (f"{stem}.json", f"{stem}.utx.json")


def find_dump_file(package: str, extra_dirs: list[Path] | None = None) -> Path | None:
    dirs = list(extra_dirs or [])
    for d in UTX_DUMP_DIRS:
        if d not in dirs:
            dirs.append(d)
    for folder in dirs:
        if not folder.is_dir():
            continue
        for path in folder.iterdir():
            if path.is_file() and path.suffix.lower() == ".json" and dump_filename_matches(path, package):
                return path
    return None


def load_dump(package: str, extra_dirs: list[Path] | None = None) -> Dump | None:
    path = find_dump_file(package, extra_dirs)
    if path is None:
        return None
    return Dump.load(path)


class _IndexRow:
    __slots__ = ("package", "name", "kind", "group")

    def __init__(self, package: str, name: str, kind: str, group: str) -> None:
        self.package = package
        self.name = name
        self.kind = kind
        self.group = group

    def chain_keys(self) -> list[str]:
        keys = [f"{self.package}.{self.name}"]
        if self.group:
            keys.append(f"{self.package}.{self.group}.{self.name}")
        return keys


class PropsRefCatalog:
    """Committed props index + chain key aliases for qualifying object references."""

    def __init__(self) -> None:
        self._packages: dict[str, str] = {}
        self._chain_key_canonical: dict[str, str] = {}
        self._by_pkg_name: dict[tuple[str, str], list[_IndexRow]] = {}
        self._by_pkg_group_name: dict[tuple[str, str, str], _IndexRow] = {}

    @classmethod
    def load(cls, index_path: Path = PROPS_INDEX) -> "PropsRefCatalog":
        cat = cls()
        if not index_path.is_file():
            raise SystemExit(f"props index missing: {index_path}")
        for line in index_path.read_text(encoding="utf-8").splitlines()[1:]:
            if not line.strip():
                continue
            cells = line.split("\t")
            if len(cells) < 6:
                continue
            row = _IndexRow(cells[0], cells[1], cells[2], cells[3])
            cat._packages[row.package.lower()] = row.package
            if row.kind.lower() in CHAIN_SKIP_KINDS:
                continue
            for key in row.chain_keys():
                cat._chain_key_canonical.setdefault(key.lower(), key)
            pn = (row.package.lower(), row.name.lower())
            cat._by_pkg_name.setdefault(pn, []).append(row)
            if row.group:
                cat._by_pkg_group_name[(row.package.lower(), row.group.lower(), row.name.lower())] = row
        return cat

    def package_display(self, package: str) -> str:
        return self._packages.get(package.lower(), package)

    def is_known_package(self, head: str) -> bool:
        return head.lower() in self._packages

    def qualify_path(self, owner_package: str, path: str) -> str:
        if not path or path.startswith("export:"):
            return path
        key = path.lower()
        if key in self._chain_key_canonical:
            return self._chain_key_canonical[key]
        parts = [p for p in path.split(".") if p]
        if not parts:
            raise ValueError(f"empty object reference in {owner_package}")
        owner = self.package_display(owner_package)
        owner_l = owner.lower()
        if len(parts) == 1:
            return f"{owner}.{parts[0]}"
        if parts[0].lower() == owner_l:
            canonical = self._chain_key_canonical.get(key)
            if canonical is not None:
                return canonical
            return path
        if self.is_known_package(parts[0]):
            canonical = self._chain_key_canonical.get(key)
            if canonical is not None:
                return canonical
            return path
        if len(parts) == 2:
            group_l, name_l = parts[0].lower(), parts[1].lower()
            row = self._by_pkg_group_name.get((owner_l, group_l, name_l))
            if row:
                return f"{row.package}.{row.group}.{row.name}"
            # Textures and other exports are not in the props index; same-package refs
            # print as Group.Name and qualify to Owner.Group.Name (brush_face_class parity).
            qualified = f"{owner}.{parts[0]}.{parts[1]}"
            canonical = self._chain_key_canonical.get(qualified.lower())
            if canonical is not None:
                return canonical
            return qualified
        qualified = f"{owner}." + ".".join(parts)
        canonical = self._chain_key_canonical.get(qualified.lower())
        if canonical is not None:
            return canonical
        return qualified

    def qualify_props_text(self, owner_package: str, text: str) -> tuple[str, int]:
        changes = 0

        def sub(match: re.Match[str]) -> str:
            nonlocal changes
            cls, inner = match.group(1), match.group(2)
            new_inner = self.qualify_path(owner_package, inner)
            if new_inner != inner:
                changes += 1
            return f"{cls}'{new_inner}'"

        return _PROPS_OBJ_REF.sub(sub, text), changes


def owner_package_from_props_path(rel: Path) -> str | None:
    """Relative to Resources/Data: Textures/<package>/…"""
    parts = rel.parts
    if len(parts) < 3 or parts[0] not in ("Textures", "SysTextures", "StaticMeshes"):
        return None
    return parts[1]


def qualify_all_committed_props(*, dry_run: bool = False) -> int:
    cat = PropsRefCatalog.load()
    total = 0
    data_root = REPO / "l2-unity/Assets/Resources/Data"
    search_roots = (
        data_root / "Textures",
        data_root / "SysTextures",
        data_root / "StaticMeshes",
    )
    for base in search_roots:
        if not base.is_dir():
            continue
        for path in base.rglob("*.props.txt"):
            if path.name.startswith("._"):
                continue
            owner = owner_package_from_props_path(path.relative_to(data_root))
            if owner is None:
                raise SystemExit(f"cannot determine owner package for {path}")
            text = path.read_text(encoding="utf-8", errors="replace")
            new_text, n = cat.qualify_props_text(owner, text)
            if n:
                total += n
                if not dry_run:
                    path.write_text(new_text, encoding="utf-8")
    return total


def reexport_packages_from_dumps(
    *, overwrite: bool = False, only_packages: frozenset[str] | None = None,
) -> int:
    seen: set[str] = set()
    written_files = 0
    existing = [TEX_ASSETS]
    want = {p.lower() for p in only_packages} if only_packages else None
    for folder in UTX_DUMP_DIRS:
        if not folder.is_dir():
            continue
        for dump_path in sorted(folder.glob("*.json")):
            doc = json.loads(dump_path.read_text(encoding="utf-8"))
            package = str(doc.get("package") or dump_path.stem.replace(".utx", ""))
            if want is not None and package.lower() not in want:
                continue
            if package.lower() in seen:
                continue
            seen.add(package.lower())
            dump = Dump.load(dump_path)
            try:
                paths = write_package(dump, TEX_ASSETS, existing, overwrite=overwrite)
            except SystemExit as exc:
                print(f"skip reexport {package}: {exc}", file=sys.stderr)
                continue
            written_files += len(paths)
    return written_files


def asset_package_name(package: str, root: Path = TEX_ASSETS) -> str:
    """Folder name already on disk for this package, preserving its case."""
    if root.is_dir():
        for child in root.iterdir():
            if child.is_dir() and child.name.lower() == package.lower():
                return child.name
    return package


def canonical_package_name(package: str, root: Path = TEX_ASSETS) -> str:
    """Committed Resources package segment for object paths (matches on-disk folder case)."""
    return asset_package_name(package, root)


def props_dest(
    root: Path, package: str, ue_class: str, name: str, group: str = "", *, use_group_folder: bool = True,
) -> Path:
    # Match the folder case already committed under Textures/, so a
    # case-sensitive checkout does not grow a second L2_Skies next to l2_skies.
    # Committed props use <package>/<Class>/<Name>.props.txt so ue2-props-index kind
    # matches the UE2 class. A group subfolder is only for name collisions (two
    # TexPanner0 exports); see write_package copy into class/group/name.
    dest = root / asset_package_name(package) / ue_class
    if group and use_group_folder:
        dest = dest / group
    return dest / f"{name}.props.txt"


def iter_named(roots: list[Path], package: str, filename: str):
    want = filename.lower()
    pkg = package.lower()
    for root in roots:
        if not root.is_dir():
            continue
        for path in root.rglob("*"):
            if not path.is_file() or path.name.lower() != want:
                continue
            if pkg in {part.lower() for part in path.parts}:
                yield path


def find_named(roots: list[Path], package: str, filename: str) -> Path | None:
    return next(iter_named(roots, package, filename), None)


def _in_group(path: Path, group: str) -> bool:
    return group.lower() in {part.lower() for part in path.parts}


def _shallowest_same(paths: list[Path]) -> Path | None:
    """One file, or the shortest path when every copy has the same bytes.

    l2_skies/l2_skies/ is a nested duplicate of the real package tree.
    Two different exports that share a name (the two TexPanner0s) do not.
    """
    if not paths:
        return None
    if len(paths) == 1:
        return paths[0]
    first = paths[0].read_bytes()
    if any(path.read_bytes() != first for path in paths[1:]):
        return None
    return min(paths, key=lambda path: len(path.parts))


def find_props_file(roots: list[Path], package: str, name: str, group: str = "") -> Path | None:
    """Props for package+group+name.

    A file in a directory named group wins. Identical group-less copies still
    satisfy a grouped reference. Two different files with the same name do not.
    """
    matches = list(iter_named(roots, package, name + ".props.txt"))
    if group:
        grouped = [path for path in matches if _in_group(path, group)]
        chosen = _shallowest_same(grouped)
        if chosen is not None:
            return chosen
        return _shallowest_same(matches)
    return _shallowest_same(matches)


_OBJ_REF = re.compile(r"[A-Za-z_][A-Za-z0-9_]*'[^']+'")


def props_satisfied(
    roots: list[Path], package: str, name: str, group: str, rendered: str,
) -> Path | None:
    """The file that already holds this export, or None.

    Object references are the identity. Enum and float formatting from umodel
    still satisfies the dump render. The moon TexPanner0 file does not
    satisfy the Shaders TexPanner0 export, because the texture ref differs.
    """
    path = find_props_file(roots, package, name, group)
    if path is None:
        return None
    text = path.read_text(encoding="utf-8", errors="replace")
    for ref in _OBJ_REF.findall(rendered):
        if ref not in text:
            return None
    return path


def render_face(dump: Dump, face: Face) -> str | None:
    exp = dump.find(face.name, face.ue_class, face.group)
    if exp is None:
        return None
    return dump.render(exp)


def write_rendered(path: Path, text: str, *, overwrite: bool = False) -> None:
    if path.is_file():
        existing = path.read_text(encoding="utf-8")
        if existing != text:
            if not overwrite:
                raise SystemExit(
                    f"{path} already exists and differs from the property dump; not overwritten"
                )
        else:
            return
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(text, encoding="utf-8")


def material_name_collision_keys(dump: Dump) -> set[tuple[str, str]]:
    """(ue_class, name) keys shared by more than one material export in the package."""
    buckets: dict[tuple[str, str], int] = {}
    for exp in material_exports(dump):
        key = (str(exp["class"]), str(exp["name"]).lower())
        buckets[key] = buckets.get(key, 0) + 1
    return {key for key, count in buckets.items() if count > 1}


def props_path_for_export(
    props_out: Path, dump: Dump, exp: dict, collision_keys: set[tuple[str, str]],
) -> Path:
    name = str(exp["name"])
    ue_class = str(exp["class"])
    group = dump.group_of(exp)
    key = (ue_class, name.lower())
    use_group = key in collision_keys and bool(group)
    return props_dest(props_out, dump.package, ue_class, name, group, use_group_folder=use_group)


def material_exports(dump: Dump, idx: ExportIndex | None = None) -> list[dict]:
    idx = idx or index()
    out: list[dict] = []
    for exp in dump.exports:
        ue_class = str(exp.get("class") or "")
        if idx.kind_of(ue_class) == KIND_MATERIAL:
            out.append(exp)
    return out


def write_package(
    dump: Dump, props_out: Path, existing_roots: list[Path], *, overwrite: bool = False,
) -> list[Path]:
    """Write props for every Material subclass that is not already on disk.

    Unique names land at ``<package>/<Class>/<Name>.props.txt``. Colliding names in
    different groups land at ``<package>/<Class>/<Group>/<Name>.props.txt`` with each
    export's own rendered text.
    """
    written: list[Path] = []
    rendered_at: dict[Path, str] = {}
    incomplete: list[str] = []
    roots = list(existing_roots) + [props_out]
    collision_keys = material_name_collision_keys(dump)
    for exp in material_exports(dump):
        name = str(exp["name"])
        ue_class = str(exp["class"])
        group = dump.group_of(exp)
        text = dump.render(exp)
        if "elements not stored in the property dump" in text:
            incomplete.append(
                f"package={dump.package} group={group} name={name} class={ue_class} "
                "property dump has an array size and no elements"
            )
            continue
        dest = props_path_for_export(props_out, dump, exp, collision_keys)
        have = props_satisfied(roots, dump.package, name, group, text)
        if have is not None and have.resolve() == dest.resolve():
            continue
        prior = rendered_at.get(dest)
        if prior is not None and prior != text:
            raise SystemExit(
                f"package={dump.package} group={group} name={name} class={ue_class} "
                f"shares {dest} with another export whose props differ; not overwritten"
            )
        rendered_at[dest] = text
        before = dest.is_file()
        write_rendered(dest, text, overwrite=overwrite)
        if not before or overwrite:
            written.append(dest)
    if incomplete:
        raise SystemExit("property dump incomplete:\n" + "\n".join(incomplete))
    return written


def write_named_exports(
    dump: Dump,
    props_out: Path,
    existing_roots: list[Path],
    want_names: set[str],
    *,
    overwrite: bool = False,
) -> list[Path]:
    """Write props for material exports whose short name (case-insensitive) is in want_names."""
    want = {n.lower() for n in want_names}
    written: list[Path] = []
    rendered_at: dict[Path, str] = {}
    incomplete: list[str] = []
    roots = list(existing_roots) + [props_out]
    collision_keys = material_name_collision_keys(dump)
    for exp in material_exports(dump):
        name = str(exp["name"])
        if name.lower() not in want:
            continue
        ue_class = str(exp["class"])
        group = dump.group_of(exp)
        text = dump.render(exp)
        if "elements not stored in the property dump" in text:
            incomplete.append(
                f"package={dump.package} group={group} name={name} class={ue_class} "
                "property dump has an array size and no elements"
            )
            continue
        dest = props_path_for_export(props_out, dump, exp, collision_keys)
        have = props_satisfied(roots, dump.package, name, group, text)
        if have is not None and have.resolve() == dest.resolve():
            continue
        prior = rendered_at.get(dest)
        if prior is not None and prior != text:
            raise SystemExit(
                f"package={dump.package} group={group} name={name} class={ue_class} "
                f"shares {dest} with another export whose props differ; not overwritten"
            )
        rendered_at[dest] = text
        before = dest.is_file()
        write_rendered(dest, text, overwrite=overwrite)
        if not before or overwrite:
            written.append(dest)
    if incomplete:
        raise SystemExit("property dump incomplete:\n" + "\n".join(incomplete))
    return written


def lobby_brush_classes() -> Counter:
    """Classes of lobby brush faces, from Brushes.json via the export table."""
    from export_brush_textures import collect_refs
    import brush_face_class as faces

    counts: Counter = Counter()
    if not BRUSHES_JSON.is_file():
        return counts
    for ref in collect_refs([BRUSHES_JSON]):
        face = faces.classify(ref)
        counts[face.ue_class or "absent"] += 1
    return counts


def lobby_mesh_packages() -> set[str]:
    if not LOBBY_JSON.is_file():
        return set()
    doc = json.loads(LOBBY_JSON.read_text(encoding="utf-8"))
    packages: set[str] = set()
    for imp in doc.get("imports") or []:
        if imp.get("class_name") != "StaticMesh":
            continue
        match = _IMPORT_REF.match(str(imp.get("package") or ""))
        if match and match.group(2) == "Package":
            packages.add(match.group(3))
    return packages


def committed_mesh_skin_classes() -> Counter:
    """Classes named in every committed StaticMesh *.props.txt, lobby or not."""
    counts: Counter = Counter()
    if not STATIC_MESHES.is_dir():
        return counts
    for path in STATIC_MESHES.rglob("*.props.txt"):
        for match in _SKIN_REF.finditer(path.read_text(encoding="utf-8", errors="replace")):
            counts[match.group(1)] += 1
    return counts


def lobby_skin_classes() -> tuple[Counter, list[str]]:
    """Classes named by Material = Class'...' in lobby static-mesh props.

    Skins live in the mesh package. Only packages Lobby imports, and only
    when a committed *.props.txt exists, are counted. Packages with no props
    are returned as the second value.
    """
    counts: Counter = Counter()
    missing: list[str] = []
    packages = lobby_mesh_packages()
    if not STATIC_MESHES.is_dir():
        return counts, sorted(packages)
    on_disk = {child.name.lower(): child for child in STATIC_MESHES.iterdir() if child.is_dir()}
    for package in sorted(packages):
        folder = on_disk.get(package.lower())
        if folder is None:
            missing.append(package)
            continue
        props = list(folder.rglob("*.props.txt"))
        if not props:
            missing.append(package)
            continue
        for path in props:
            for match in _SKIN_REF.finditer(path.read_text(encoding="utf-8", errors="replace")):
                counts[match.group(1)] += 1
    return counts, missing


def dump_gap_lines() -> list[str]:
    """Arrays the property dump counted but did not store.

    Blend3Textures is the lobby-package case: MaterialSequence SequenceItems
    has a size and no elements, and Brushes.json does not reference it.
    """
    lines: list[str] = []
    path = find_dump_file("l2_skies")
    if path is None:
        return lines
    dump = Dump.load(path)
    for exp in dump.exports:
        for prop in exp.get("properties") or []:
            rendered = ""
            try:
                rendered = dump.format_value(prop)
            except ValueError:
                continue
            if "elements not stored in the property dump" not in rendered:
                continue
            group = dump.group_of(exp)
            lines.append(
                "dump-incomplete: "
                f"package={dump.package} group={group} name={exp.get('name')} "
                f"class={exp.get('class')} property={prop.get('name')} "
                f"array_size={prop.get('array_size')} has no elements; "
                "not a lobby brush face"
            )
    return lines


def audit_lines() -> list[str]:
    brushes = lobby_brush_classes()
    skins, missing_pkgs = lobby_skin_classes()
    all_skins = committed_mesh_skin_classes()
    brush_set = set(brushes)
    skin_set = set(skins) | set(all_skins)
    used = brush_set | skin_set
    unsupported = sorted(used - UMODEL_SUPPORTED_MATERIAL_CLASSES - {""})
    supported = sorted(used & UMODEL_SUPPORTED_MATERIAL_CLASSES)
    lines = [
        "umodel REGISTER_MATERIAL_CLASSES: " + ", ".join(sorted(UMODEL_SUPPORTED_MATERIAL_CLASSES)),
        "lobby brush face classes:",
    ]
    for cls, n in sorted(brushes.items()):
        mark = "umodel-unsupported" if cls not in UMODEL_SUPPORTED_MATERIAL_CLASSES else "umodel-supported"
        lines.append(f"  brush {cls}: {n} ({mark})")
    lines.append("lobby static-mesh skin classes (from committed StaticMesh *.props.txt):")
    if not skins:
        lines.append("  (none — no committed props for lobby mesh packages)")
    for cls, n in sorted(skins.items()):
        mark = "umodel-unsupported" if cls not in UMODEL_SUPPORTED_MATERIAL_CLASSES else "umodel-supported"
        lines.append(f"  skin {cls}: {n} ({mark})")
    lines.append("classes in brushes or skins that umodel does not export: " + (", ".join(unsupported) or "(none)"))
    lines.append("classes umodel can export that also appear: " + (", ".join(supported) or "(none)"))
    lines.append(
        f"lobby mesh packages with no committed props: {len(missing_pkgs)} "
        "(their skin classes are not in this list)"
    )
    lines.extend(dump_gap_lines())
    lines.append("all committed StaticMesh props (not only lobby):")
    if not all_skins:
        lines.append("  (none)")
    for cls, n in sorted(all_skins.items()):
        mark = "umodel-unsupported" if cls not in UMODEL_SUPPORTED_MATERIAL_CLASSES else "umodel-supported"
        lines.append(f"  mesh {cls}: {n} ({mark})")
    return lines


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dump", type=Path, help="ExportPackageProperties JSON")
    parser.add_argument("--package", help="package whose env dump is l2_skies.json and the like")
    parser.add_argument("--props-out", type=Path)
    parser.add_argument("--dry-run", action="store_true")
    parser.add_argument("--overwrite", action="store_true", help="replace props that differ from the dump render")
    parser.add_argument("--audit", action="store_true")
    parser.add_argument(
        "--qualify-all",
        action="store_true",
        help="rewrite object refs in every committed props file to Package[.Group].Name",
    )
    parser.add_argument(
        "--reexport-from-dumps",
        action="store_true",
        help="render props from every JSON dump under env/ and run8-utx-dumps",
    )
    parser.add_argument(
        "--packages",
        help="comma-separated package names to limit --reexport-from-dumps",
    )
    args = parser.parse_args()
    if args.qualify_all:
        n = qualify_all_committed_props(dry_run=args.dry_run)
        print(f"qualified {n} object reference(s) in props", file=sys.stderr)
        return
    if args.reexport_from_dumps:
        only = None
        if args.packages:
            only = frozenset(p.strip() for p in args.packages.split(",") if p.strip())
        n = reexport_packages_from_dumps(overwrite=args.overwrite, only_packages=only)
        print(f"reexport wrote {n} props file(s)", file=sys.stderr)
        return
    if args.audit:
        print("\n".join(audit_lines()))
        return
    path = args.dump
    if path is None and args.package:
        path = find_dump_file(args.package)
        if path is None:
            raise SystemExit(f"property dump missing for package={args.package}")
    if path is None:
        raise SystemExit("--dump or --package is required")
    dump = Dump.load(path)
    existing = [TEX_ASSETS]
    if args.dry_run:
        for exp in material_exports(dump):
            name = str(exp["name"])
            ue_class = str(exp["class"])
            group = dump.group_of(exp)
            text = dump.render(exp)
            if props_satisfied(existing, dump.package, name, group, text) is not None:
                status = "satisfied"
            elif "elements not stored in the property dump" in text:
                status = "dump-incomplete"
            else:
                status = "from-dump"
            print(
                f"{status} package={dump.package} group={group} name={name} class={ue_class}"
            )
        return
    if args.props_out is None:
        raise SystemExit("--props-out is required to write")
    written = write_package(dump, args.props_out, existing, overwrite=args.overwrite)
    for path in written:
        print(path)
    print(f"wrote {len(written)} material props from {dump.path.name}", file=sys.stderr)


if __name__ == "__main__":
    main()
