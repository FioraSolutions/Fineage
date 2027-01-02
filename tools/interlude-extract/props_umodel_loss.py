#!/usr/bin/env python3
"""Detect umodel props that only differ because UE Viewer drops nested material refs (None)."""
from __future__ import annotations

import re

_OBJ_REF = re.compile(
    r"^([A-Za-z_][A-Za-z0-9_]*\[[0-9]+\]|"
    r"[A-Za-z_][A-Za-z0-9_]*)\s*=\s*(.+?)\s*$"
)


def _parse_props_body(text: str) -> dict[str, str]:
    out: dict[str, str] = {}
    for raw in text.splitlines():
        line = raw.strip()
        if not line or line.startswith("#"):
            continue
        m = _OBJ_REF.match(line)
        if not m:
            continue
        out[m.group(1)] = m.group(2).strip()
    return out


def _is_none_token(value: str) -> bool:
    v = value.strip()
    return v == "None" or v.startswith("None ")


def _is_object_ref(value: str) -> bool:
    v = value.strip()
    if _is_none_token(v):
        return False
    # Struct / numeric / bool literals are not material graph refs.
    return bool(re.match(r"^[A-Za-z_][A-Za-z0-9_]*'", v))


def overlay_umodel_none_loss(umodel_text: str, canonical_text: str) -> str:
    """Return umodel body with None material slots filled from canonical when umodel lost the ref."""
    umodel = _parse_props_body(umodel_text)
    canon = _parse_props_body(canonical_text)
    lines = umodel_text.splitlines()
    out_lines: list[str] = []
    for raw in lines:
        line = raw.rstrip("\n")
        stripped = line.strip()
        if not stripped:
            out_lines.append(line)
            continue
        m = _OBJ_REF.match(stripped)
        if not m:
            out_lines.append(line)
            continue
        key, val = m.group(1), m.group(2).strip()
        if key in canon and _is_none_token(val) and _is_object_ref(canon[key]):
            prefix = line[: line.index(key)] if key in line else ""
            out_lines.append(f"{prefix}{key} = {canon[key]}")
        else:
            out_lines.append(line)
    return "\n".join(out_lines) + ("\n" if umodel_text.endswith("\n") else "")


def umodel_text_is_degraded_subset(umodel_text: str, canonical_text: str) -> tuple[bool, str | None]:
    """True when umodel only has None where canonical has a material object reference."""
    umodel = _parse_props_body(umodel_text)
    canon = _parse_props_body(canonical_text)
    for key, canon_val in canon.items():
        if key not in umodel:
            continue
        u_val = umodel[key]
        if u_val == canon_val:
            continue
        if _is_none_token(u_val):
            if _is_object_ref(canon_val):
                continue
            return False, f"props key {key}: umodel None but canonical is not an object ref ({canon_val!r})"
        # Non-None value differences (e.g. package qualification) are not umodel None-loss.
    for key, u_val in umodel.items():
        if key in canon:
            continue
        if _is_none_token(u_val):
            continue
        return False, f"umodel has extra key {key}={u_val!r} not in canonical"
    return True, None