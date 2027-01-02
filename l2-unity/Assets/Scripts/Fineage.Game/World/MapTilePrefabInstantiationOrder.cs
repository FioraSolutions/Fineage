using System.Collections.Generic;

/// <summary>
/// Single load order for streamed map tile prefabs: terrain collider before GPU deco.
/// </summary>
public static class MapTilePrefabInstantiationOrder
{
    public const string DecoLayerSuffix = "_DecoLayer";
    public const string DecoArchiveSuffix = "_Deco";
    public const string MovableStaticMeshArchiveSuffix = MapTileMovableStaticMeshBinding.ArchiveSuffix;

    public static IReadOnlyList<string> PrefabParts(string tile)
    {
        return new[]
        {
            tile,
            tile + DecoLayerSuffix,
            "StaticMeshes",
            "SkyBackdrop",
            "Brushes",
            tile + "_AmbientSounds"
        };
    }

    public static string TerrainResourcePath(string tile) => "Data/Maps/" + tile + "/" + tile;

    public static string DecoBytesResourcePath(string tile) =>
        "Data/Maps/" + tile + "/" + tile + DecoArchiveSuffix;

    public static string MovableStaticMeshBytesResourcePath(string tile) =>
        MapTileMovableStaticMeshBinding.ArchiveResourcePath(tile);

    public static bool IsTerrainPart(string tile, string part) => part == tile;

    public static bool IsDecoLayerPart(string tile, string part) => part == tile + DecoLayerSuffix;
}