using UnityEngine;

/// <summary>
/// Converts authored UE2 world-unit distances on actors/meshes to draw-test meters, scaled with the
/// active terrain clip preset like fog and tile preload (#2264 / #1692).
/// </summary>
public static class L2StaticMeshLodAuthoredDistance
{
    /// <summary>
    /// Meters used for distance culling from the visibility origin, or positive infinity when unset or invalid.
    /// </summary>
    public static float UuToDrawMeters(float authoredUu, float terrainClipScale, string context)
    {
        if (authoredUu < 0f)
        {
            Debug.LogError("[StaticMeshLod] negative authored distance in " + context + ": " + authoredUu);
            return float.PositiveInfinity;
        }

        if (authoredUu <= 1e-6f)
            return float.PositiveInfinity;

        float scale = Mathf.Max(terrainClipScale, 1e-6f);
        return authoredUu * L2WorldUnits.UuToUnity * scale;
    }
}