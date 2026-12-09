"""Skeletal meshes of the original Interlude client, from docs/interlude-ref/packages/exports.part*.tsv.

exports rows: folder, file, ext, version, licensee, object, class, super, serial_size.
A mesh reference `Package.Mesh` (npcgrp mesh_name) is valid in the original client only when
`Package.ukx` is an animations package and exports a SkeletalMesh named `Mesh` (UE2 names are
case-insensitive).
"""
import collections
import csv
import glob
import os

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "l2-unity")
PACKAGES = os.path.join(ROOT, "docs", "interlude-ref", "packages")


def load():
    """-> {ukx stem lower: {skeletal mesh name lower}} for every animations/*.ukx."""
    meshes = collections.defaultdict(set)
    for path in sorted(glob.glob(os.path.join(PACKAGES, "exports.part*.tsv"))):
        with open(path, encoding="utf-8", errors="replace", newline="") as f:
            for r in csv.reader(f, delimiter="\t"):
                if len(r) < 9 or r[0] != "animations":
                    continue
                stem = r[1].rsplit(".", 1)[0].lower()
                meshes[stem]  # touch: the package exists even if it exports no SkeletalMesh
                if r[6] == "SkeletalMesh":
                    meshes[stem].add(r[5].lower())
    return meshes


def mesh_in_original(meshes, mesh_name):
    """True when `Package.Mesh` exists in the original packages."""
    pkg, _, asset = mesh_name.partition(".")
    return asset.lower() in meshes.get(pkg.lower(), ())


def package_in_original(meshes, mesh_name):
    return mesh_name.partition(".")[0].lower() in meshes
