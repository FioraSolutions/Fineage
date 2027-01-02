#if UNITY_EDITOR
using System.IO;
using UnityEngine;

public static class L2InterludeMapPaths
{
    public static string MapsAssetRoot => Path.Combine("Assets", "Resources", "Data", "Maps");

    public static string TileAssetFolder(string tileId) =>
        Path.Combine(MapsAssetRoot, tileId).Replace("\\", "/");

    public static string MetaFolder(string tileId) =>
        Path.Combine(TileAssetFolder(tileId), "Meta").Replace("\\", "/");

    public static string StaticMeshesPrefabAssetPath(string tileId) =>
        Path.Combine(TileAssetFolder(tileId), "StaticMeshes.prefab").Replace("\\", "/");

    /// <summary>
    /// The tile's t3d, located by the one resolver that owns Meta placement dumps. No caller
    /// builds this path itself: that is what let a second dump (the retired
    /// <c>StaticMeshActor.json</c>) be read by some tools and not others (#2064).
    ///
    /// Locates without parsing: this runs once per tile per bake step, and a t3d is up to 3.4 MB.
    /// A caller that needs the actors resolves the dump itself.
    /// </summary>
    public static string T3dAssetPath(string tileId) =>
        ToAssetPath(L2MetaDumpResolver.Locate(AbsoluteMetaFolder(tileId), tileId).ExpectedT3dPath);

    /// <summary>
    /// The tile's t3d, or a throw naming the tile and the path it expected. A baked tile always
    /// has its dump, so a missing file is a broken bake input, not an empty level: callers that
    /// place or bake actors use this instead of checking <see cref="File.Exists"/> and skipping.
    /// </summary>
    public static string RequireT3dAbsolutePath(string tileId) =>
        L2MetaDumpResolver.RequireT3dPath(L2MetaDumpResolver.Locate(AbsoluteMetaFolder(tileId), tileId));

    public static string MetaAbsoluteFolder(string tileId) =>
        Path.GetFullPath(Path.Combine(Application.dataPath, "..", MetaFolder(tileId)));

    static string AbsoluteMetaFolder(string tileId) => MetaAbsoluteFolder(tileId);

    public static string TerrainHeightUnavailableAbsolutePath(string tileId) =>
        Path.Combine(MetaAbsoluteFolder(tileId), L2TerrainHeightAvailability.MarkerFileName);

    static string ToAssetPath(string absolutePath)
    {
        if (string.IsNullOrEmpty(absolutePath))
            return null;
        string relative = Path.GetRelativePath(
            Path.GetFullPath(Path.Combine(Application.dataPath, "..")), absolutePath);
        return relative.Replace("\\", "/");
    }

    public static string TerrainInfo0AssetPath(string tileId) =>
        Path.Combine(MetaFolder(tileId), "TerrainInfo0.txt").Replace("\\", "/");

    public static string TerrainInfo0AbsolutePath(string tileId) =>
        Path.GetFullPath(Path.Combine(Application.dataPath, "..", TerrainInfo0AssetPath(tileId)));

    public static string T3dAbsolutePath(string tileId)
    {
        string assetPath = T3dAssetPath(tileId);
        return Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath));
    }

    public static string BrushesJsonAssetPath(string tileId) =>
        Path.Combine(MetaFolder(tileId), "Brushes.json").Replace("\\", "/");

    // StaticMeshListAssetPath is gone with the actor-list fallback: a tile's placement dump is its
    // t3d, and the bake reads that through T3dAbsolutePath. Keeping a helper that always answered
    // "the t3d" (or, before #2087, the path of a file that did not exist) only invited a second
    // read path back in.

    /// <summary>
    /// The one folder that holds a tile's Unity terrain artifacts: the terrain prefab,
    /// the baked <see cref="TerrainData"/> asset and the per-layer assets. There is no
    /// second location; a tile whose files sit anywhere else is a layout bug.
    /// </summary>
    public static string TerrainAssetFolder(string tileId) =>
        Path.Combine(TileAssetFolder(tileId), "UnityTerrain").Replace("\\", "/");

    public static string TerrainPrefabAssetPath(string tileId) =>
        Path.Combine(TerrainAssetFolder(tileId), tileId + ".prefab");

    public static string TerrainDataAssetPath(string tileId) =>
        Path.Combine(TerrainAssetFolder(tileId), tileId + ".asset");

    /// <summary>
    /// Resolves the tile's terrain prefab. A missing prefab is never papered over:
    /// the caller gets an exception naming the tile and the path it expected,
    /// instead of an empty TerrainData whose size later reads as (0, 0, 0).
    /// </summary>
    public static GameObject LoadTerrainPrefab(string tileId)
    {
        string assetPath = TerrainPrefabAssetPath(tileId);
        GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        if (prefab == null)
        {
            throw new FileNotFoundException(
                "Terrain prefab for tile '" + tileId + "' is missing at '" + assetPath + "'. "
                + "Every tile keeps its terrain prefab, TerrainData asset and layer assets in '"
                + TerrainAssetFolder(tileId) + "'.",
                assetPath);
        }

        return prefab;
    }

    /// <summary>
    /// Resolves the tile's baked TerrainData. Fails by name when the asset is absent or
    /// is still the uninitialised size (0, 0, 0), which means the tile was never baked
    /// after the terrain size contract landed.
    /// </summary>
    public static TerrainData LoadTerrainData(string tileId)
    {
        string assetPath = TerrainDataAssetPath(tileId);
        TerrainData data = UnityEditor.AssetDatabase.LoadAssetAtPath<TerrainData>(assetPath);
        if (data == null)
        {
            throw new FileNotFoundException(
                "TerrainData for tile '" + tileId + "' is missing at '" + assetPath + "'. "
                + "Every tile keeps its terrain prefab, TerrainData asset and layer assets in '"
                + TerrainAssetFolder(tileId) + "'.",
                assetPath);
        }

        Vector3 size = data.size;
        if (size.x <= 0f || size.y <= 0f || size.z <= 0f)
        {
            throw new InvalidDataException(
                "TerrainData for tile '" + tileId + "' at '" + assetPath + "' has size ("
                + size.x + ", " + size.y + ", " + size.z + ") and was never baked. "
                + "Rebake the tile so the terrain size is written.");
        }

        return data;
    }
}
#endif
