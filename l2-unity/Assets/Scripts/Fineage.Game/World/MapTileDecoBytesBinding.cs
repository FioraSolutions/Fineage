using System;
using UnityEngine;

/// <summary>
/// Shared runtime bind for baked <c>&lt;tile&gt;_Deco.bytes</c> archives (streamed tiles and additive l2_lobby).
/// </summary>
public static class MapTileDecoBytesBinding
{
    public static string DecoChildName(string tile) =>
        tile + MapTilePrefabInstantiationOrder.DecoArchiveSuffix;

    public static TextAsset LoadArchive(string tile) =>
        Resources.Load<TextAsset>(MapTilePrefabInstantiationOrder.DecoBytesResourcePath(tile));

    public static bool HasArchive(string tile) => LoadArchive(tile) != null;

    /// <summary>
    /// Attaches or reuses an <see cref="L2DecoInstancedRenderer"/> under <paramref name="parent"/>.
    /// Returns false when the archive is missing; true when a renderer exists or was created.
    /// </summary>
    public static bool EnsureInstancedDeco(string tile, Transform parent, out GameObject decoGo) =>
        EnsureInstancedDeco(tile, parent, archive: null, out decoGo);

    public static bool EnsureInstancedDeco(string tile, Transform parent, TextAsset archive, out GameObject decoGo)
    {
        decoGo = null;
        if (parent == null)
            throw new ArgumentNullException(nameof(parent));
        if (string.IsNullOrEmpty(tile))
            throw new ArgumentException("[MapTileDeco] tile id is required", nameof(tile));

        string childName = DecoChildName(tile);
        Transform existing = parent.Find(childName);
        if (existing != null)
        {
            decoGo = existing.gameObject;
            return true;
        }

        archive ??= LoadArchive(tile);
        if (archive == null)
            return false;

        decoGo = new GameObject(childName);
        decoGo.transform.SetParent(parent, false);
        int decoLayer = LayerMask.NameToLayer("Deco");
        if (decoLayer < 0)
        {
            FineageLog.Error(
                FineageLogCategory.World,
                "[Interlude deco] " + tile + ": physics layer 'Deco' is missing");
            decoLayer = 0;
        }

        decoGo.layer = decoLayer;
        decoGo.AddComponent<L2DecoInstancedRenderer>().SetArchive(archive);
        return true;
    }
}