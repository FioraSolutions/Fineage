namespace Fineage.TerrainBsp
{
    /// <summary>
    /// UE2 compiled level BSP (L2BrushBuilder BuildMerged) emits each
    /// renderable CSG_Add face twice: front-facing and back-facing triangles with
    /// opposing normals, while materials stay Cull Back from the original shader chain.
    /// Retail draws both sides that way; shadow maps must include both or directional
    /// light leaks through wall/stair seams (e.g. orc temple 18_14 under #2390).
    /// </summary>
    public static class L2BspBrushMeshEmit
    {
        /// <summary>Triangle fan passes per carved face piece (front + back).</summary>
        public const int SidesPerFace = 2;
    }
}