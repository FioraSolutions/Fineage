using UnityEngine;

/// <summary>
/// Interlude l2.ini <c>[ClippingRange]</c> StaticMesh / StaticMeshLod draw distances derived from the
/// active terrain clip preset (#1692). Distances scale with <see cref="InterludeWorldViewDistance.Derived.TerrainDrawMeters"/>
/// so Video terrain range moves static props the same way as terrain and fog.
/// </summary>
public static class L2StaticMeshClipDistances
{
    /// <summary>Stock Interlude <c>[ClippingRange] StaticMesh</c> (option.ini / l2.ini).</summary>
    public const float DefaultStaticMeshClipUnits = 4f;

    /// <summary>Stock Interlude <c>[ClippingRange] StaticMeshLod</c>.</summary>
    public const float DefaultStaticMeshLodClipUnits = 5f;

    public readonly struct DrawBands
    {
        public readonly float StaticMeshMeters;
        public readonly float StaticMeshLodMeters;

        public DrawBands(float staticMeshMeters, float staticMeshLodMeters)
        {
            StaticMeshMeters = staticMeshMeters;
            StaticMeshLodMeters = staticMeshLodMeters;
        }
    }

    public static DrawBands FromDerived(InterludeWorldViewDistance.Derived derived)
    {
        float terrainRef = InterludeVisibilityOptions.DefaultTerrainClip;
        if (terrainRef <= 1e-6f)
        {
            Debug.LogError("[StaticMeshLod] DefaultTerrainClip is zero; cannot derive static mesh clip");
            return new DrawBands(0f, 0f);
        }

        float terrainDraw = derived.TerrainDrawMeters;
        float staticMeshMeters = terrainDraw * (DefaultStaticMeshClipUnits / terrainRef);
        float staticMeshLodMeters = terrainDraw * (DefaultStaticMeshLodClipUnits / terrainRef);
        return new DrawBands(staticMeshMeters, staticMeshLodMeters);
    }

    public static DrawBands Current => FromDerived(InterludeWorldViewDistance.Current);
}