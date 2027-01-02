using UnityEngine;

/// <summary>
/// Single derived profile from Interlude <c>[ClippingRange]</c> terrain/pawn units (#2264).
/// Options Video presets write <see cref="InterludeVisibilityOptions"/>; consumers read <see cref="Current"/>.
/// </summary>
public static class InterludeWorldViewDistance
{
    /// <summary>Extra meters beyond max(terrain, pawn) draw for the gameplay camera far plane.</summary>
    public const float CameraFarClipMarginMeters = 32f;

    /// <summary>Seamless tile preload edge at retail default terrain clip (matches Game.prefab).</summary>
    public const float ReferenceTilePreloadDistanceUu = 80f;

    /// <summary>Unity default <c>terrainBasemapDistance</c> at reference terrain clip.</summary>
    public const float ReferenceTerrainBasemapDistanceMeters = 1000f;

    /// <summary>Baked terrain generator default <c>detailObjectDistance</c> at reference clip.</summary>
    public const float ReferenceTerrainDetailObjectDistanceMeters = 150f;

    public readonly struct Derived
    {
        public readonly float TerrainClipUnits;
        public readonly float PawnClipUnits;
        public readonly float TerrainDrawMeters;
        public readonly float PawnDrawMeters;
        public readonly float TerrainClipScale;
        public readonly float CameraFarClipMeters;
        public readonly float FogDistanceScale;
        public readonly float TerrainBasemapDistanceMeters;
        public readonly float TerrainDetailObjectDistanceMeters;
        public readonly float TilePreloadDistanceUu;

        public Derived(float terrainClipUnits, float pawnClipUnits)
        {
            TerrainClipUnits = terrainClipUnits;
            PawnClipUnits = pawnClipUnits;
            TerrainDrawMeters = terrainClipUnits * InterludeVisibilityOptions.TerrainClipMetersPerUnit;
            PawnDrawMeters = pawnClipUnits * InterludeVisibilityOptions.PawnClipMetersPerUnit;
            TerrainClipScale = terrainClipUnits / InterludeVisibilityOptions.DefaultTerrainClip;
            CameraFarClipMeters = Mathf.Max(TerrainDrawMeters, PawnDrawMeters) + CameraFarClipMarginMeters;
            FogDistanceScale = TerrainClipScale;
            TerrainBasemapDistanceMeters = ReferenceTerrainBasemapDistanceMeters * TerrainClipScale;
            TerrainDetailObjectDistanceMeters = ReferenceTerrainDetailObjectDistanceMeters * TerrainClipScale;
            TilePreloadDistanceUu = ReferenceTilePreloadDistanceUu * TerrainClipScale;
        }
    }

    public static Derived FromPresetIndices(int terrainPresetIndex, int pawnPresetIndex)
    {
        int ti = Mathf.Clamp(terrainPresetIndex, 0, InterludeVisibilityOptions.TerrainClipPresetToUnits.Length - 1);
        int pi = Mathf.Clamp(pawnPresetIndex, 0, InterludeVisibilityOptions.PawnClipPresetToUnits.Length - 1);
        return new Derived(
            InterludeVisibilityOptions.TerrainClipPresetToUnits[ti],
            InterludeVisibilityOptions.PawnClipPresetToUnits[pi]);
    }

    public static Derived Current => new Derived(
        InterludeVisibilityOptions.TerrainClippingUnits,
        InterludeVisibilityOptions.PawnClippingUnits);

    /// <summary>Applies catalog zone fog distances scaled like Interlude <c>SetTerrainClippingRange</c>.</summary>
    public static void ScaleZoneFogGlobals(
        L2ZoneRenderTable.DistanceFog fog,
        float uuToUnity,
        float fogDistanceScale,
        out float endMeters,
        out float scale,
        out bool enable)
    {
        L2ZoneRenderTable.DistanceFogGlobals(fog, uuToUnity, out endMeters, out scale, out enable);
        if (!enable || fogDistanceScale <= 1e-6f || Mathf.Abs(fogDistanceScale - 1f) < 1e-4f)
            return;

        endMeters *= fogDistanceScale;
        scale /= fogDistanceScale;
    }
}