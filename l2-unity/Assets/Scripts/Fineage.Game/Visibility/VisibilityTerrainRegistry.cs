/// <summary>
/// Terrain draw distances published by <c>VisibilityManager</c> / <see cref="InterludeWorldViewDistanceRuntime"/> (Fineage.Game consumers).
/// </summary>
public static class VisibilityTerrainRegistry
{
    static InterludeWorldViewDistance.Derived _derived;

    public static void Publish(InterludeWorldViewDistance.Derived derived) => _derived = derived;

    public static void PublishTerrainDecoDrawMeters(float meters)
    {
        float terrainUnits = meters / InterludeVisibilityOptions.TerrainClipMetersPerUnit;
        float pawnUnits = InterludeVisibilityOptions.PawnClippingUnits;
        _derived = new InterludeWorldViewDistance.Derived(terrainUnits, pawnUnits);
    }

    public static void Clear() => _derived = default;

    public static InterludeWorldViewDistance.Derived ActiveDerived => _derived;

    /// <summary>Zero when no manager has published yet (fall back to per-renderer clip).</summary>
    public static float TerrainDecoDrawMeters => _derived.TerrainDrawMeters;

    /// <summary>Zero falls back to serialized <c>SceneLoader</c> preload distance.</summary>
    public static float TilePreloadDistanceUu => _derived.TilePreloadDistanceUu;

    public static float FogDistanceScale => _derived.FogDistanceScale > 0f
        ? _derived.FogDistanceScale
        : 1f;
}