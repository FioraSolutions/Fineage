"""Split UE2 StaticMesh refs the same way as L2MetaDataUtils.TrySplitPackageAssetRef / L2DecoTextureRefs."""

from __future__ import annotations


def staticmesh_index_ref(mesh_ref: str) -> str:
    """Return <Package>.<asset> key used in staticmesh-unity-submesh-index.tsv."""
    package, asset = split_package_mesh_ref(mesh_ref)
    if not package or not asset:
        raise ValueError(f"invalid static mesh ref {mesh_ref!r}")
    return f"{package}.{asset}"


def split_package_mesh_ref(ref_text: str) -> tuple[str | None, str | None]:
    if not ref_text or "None" in ref_text:
        return None, None
    parts = ref_text.split(".")
    if len(parts) < 2 or not parts[0]:
        return None, None
    if len(parts) == 2:
        return parts[0], parts[1]
    if len(parts) > 2 and parts[1] == "":
        return parts[0], "." + ".".join(parts[2:])
    if len(parts) > 2:
        return parts[0], parts[-1]
    return None, None