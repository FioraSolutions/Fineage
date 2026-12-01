#!/usr/bin/env python3
"""UE2 (L2 Interlude, package v123 / licensee 28) tagged-property reader for decrypted packages.

Reads the export table with object refs kept, the RF_HasStack state frame, and every tagged
property of an export, without class metadata. Array payloads are returned raw; callers decide the
element type from the UnrealScript declaration (see repair_dump_arrays.py). Errors raise; nothing is
skipped silently.
"""
from __future__ import annotations

import struct
from dataclasses import dataclass, field

from package_index import PackageError, read_index

U_SIGNATURE = 0x9E2A83C1
RF_HAS_STACK = 0x02000000
TYPES = {1: "Byte", 2: "Int", 3: "Bool", 4: "Float", 5: "Object", 6: "Name", 7: "String", 8: "Class",
         9: "Array", 10: "Struct", 11: "Vector", 12: "Rotator", 13: "Str", 14: "Map", 15: "FixedArray"}
_FIXED_SIZES = {0: 1, 1: 2, 2: 4, 3: 12, 4: 16}


@dataclass
class Export:
    index: int
    class_ref: int
    super_ref: int
    outer_ref: int
    name: str
    flags: int
    size: int
    offset: int


@dataclass
class Import:
    index: int
    class_package: str
    class_name: str
    outer_ref: int
    name: str


@dataclass
class Prop:
    name: str
    type: str
    size: int
    array_index: int
    payload_offset: int
    payload: bytes
    struct: str | None = None
    bool_value: bool | None = None


@dataclass
class ExportProps:
    export: Export
    props: list[Prop] = field(default_factory=list)
    end_offset: int = 0


class Package:
    def __init__(self, data: bytes, name: str):
        if len(data) < 40 or struct.unpack_from("<I", data, 0)[0] != U_SIGNATURE:
            raise PackageError(f"{name}: not a decrypted UPackage")
        self.data = data
        self.name = name
        self.package = name.rsplit(".", 1)[0]
        (_, self.version, self.licensee, _flags, nc, no, ec, eo, ic, io) = struct.unpack_from("<IHHIIIIIII", data, 0)
        self.names: list[str] = []
        o = no
        for _ in range(nc):
            n, o = read_index(data, o, self.version)
            if n < 0:
                s = data[o:o - n * 2].decode("utf-16le").rstrip("\x00"); o += -n * 2
            else:
                s = data[o:o + n].split(b"\x00", 1)[0].decode("latin-1"); o += n
            o += 4
            self.names.append(s)
        self.imports: list[Import] = []
        o = io
        for i in range(ic):
            cp, o = read_index(data, o, self.version)
            cn, o = read_index(data, o, self.version)
            pk = struct.unpack_from("<i", data, o)[0]; o += 4
            on, o = read_index(data, o, self.version)
            self.imports.append(Import(i, self.names[cp], self.names[cn], pk, self.names[on]))
        self.exports: list[Export] = []
        o = eo
        for i in range(ec):
            cr, o = read_index(data, o, self.version)
            sr, o = read_index(data, o, self.version)
            pk = struct.unpack_from("<i", data, o)[0]; o += 4
            nm, o = read_index(data, o, self.version)
            fl = struct.unpack_from("<I", data, o)[0]; o += 4
            sz, o = read_index(data, o, self.version)
            off = 0
            if sz > 0:
                off, o = read_index(data, o, self.version)
            self.exports.append(Export(i, cr, sr, pk, self.names[nm], fl, sz, off))

    def class_name(self, e: Export) -> str:
        c = e.class_ref
        if c == 0:
            return "Class"
        return self.exports[c - 1].name if c > 0 else self.imports[-c - 1].name

    def ref(self, r: int) -> str | None:
        """Same text as ExportPackageProperties.java resolve(): export:<pkg>:<i>:<class>:<name>, import:<classpkg>:<class>:<name>."""
        if r == 0:
            return None
        if r > 0:
            if r - 1 >= len(self.exports):
                raise PackageError(f"{self.name}: export ref {r} past {len(self.exports)} exports")
            e = self.exports[r - 1]
            return f"export:{self.package}:{r - 1}:{self.class_name(e)}:{e.name}"
        if -r - 1 >= len(self.imports):
            raise PackageError(f"{self.name}: import ref {r} past {len(self.imports)} imports")
        m = self.imports[-r - 1]
        return f"import:{m.class_package}:{m.class_name}:{m.name}"

    def read_props(self, index: int) -> ExportProps:
        e = self.exports[index]
        d = self.data
        o = e.offset
        end = e.offset + e.size
        out = ExportProps(e)
        if e.flags & RF_HAS_STACK:
            node, o = read_index(d, o, self.version)
            _state, o = read_index(d, o, self.version)
            o += 8 + 4  # ProbeMask QWORD, LatentAction DWORD
            if node != 0:
                _off, o = read_index(d, o, self.version)
        while True:
            if o >= end:
                raise PackageError(f"{self.name} export {index} {e.name}: property stream ran past serial size")
            ni, o = read_index(d, o, self.version)
            pname = self.names[ni]
            if pname == "None":
                break
            info = d[o]; o += 1
            t = info & 0x0F
            sc = (info >> 4) & 7
            is_arr = bool(info & 0x80)
            sname = None
            if t == 10:
                sn, o = read_index(d, o, self.version); sname = self.names[sn]
            if sc in _FIXED_SIZES:
                size = _FIXED_SIZES[sc]
            elif sc == 5:
                size = d[o]; o += 1
            elif sc == 6:
                size = struct.unpack_from("<H", d, o)[0]; o += 2
            else:
                size = struct.unpack_from("<I", d, o)[0]; o += 4
            aidx = 0
            if is_arr and t != 3:
                b = d[o]; o += 1
                if b & 0x80 == 0:
                    aidx = b
                elif b & 0xC0 == 0x80:
                    aidx = ((b & 0x7F) << 8) | d[o]; o += 1
                else:
                    aidx = ((b & 0x3F) << 24) | (d[o] << 16) | (d[o + 1] << 8) | d[o + 2]; o += 3
            if t not in TYPES:
                raise PackageError(f"{self.name} export {index} {e.name}.{pname}: unknown property type {t}")
            out.props.append(Prop(pname, TYPES[t], size, aidx, o, d[o:o + size], sname, is_arr if t == 3 else None))
            o += size
        out.end_offset = o
        return out


def decode_object_array(pkg: Package, payload: bytes) -> list[int]:
    """`compact count` + count × `compact object ref`. Raises unless the payload is consumed exactly."""
    n, q = read_index(payload, 0, pkg.version)
    refs = []
    for _ in range(n):
        r, q = read_index(payload, q, pkg.version)
        pkg.ref(r)  # range check
        refs.append(r)
    if q != len(payload):
        raise PackageError(f"object array: {n} refs used {q} of {len(payload)} payload bytes")
    return refs


def array_count(pkg: Package, payload: bytes) -> int:
    return read_index(payload, 0, pkg.version)[0]
