using UnityEngine;

/// <summary>
/// Which world position tile streaming should sample. During teleport the focal point must
/// jump to the destination instantly — never the player's in-flight transform path.
/// </summary>
public static class MapTileStreamingFocal
{
    public static Vector3 Resolve(Vector3 playerUnity, bool holdActive, Vector3 holdFocalUnity)
    {
        if (holdActive)
            return holdFocalUnity;
        return playerUnity;
    }

    /// <summary>
    /// Tiles that would be requested if streaming sampled every point along a segment.
    /// Used by tests to prove teleport hold does not walk this set.
    /// </summary>
    public static void CollectTilesAlongSegment(
        Vector3 fromUnity,
        Vector3 toUnity,
        int steps,
        System.Collections.Generic.ISet<string> into)
    {
        if (into == null || steps < 1)
            return;

        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            Vector3 p = Vector3.Lerp(fromUnity, toUnity, t);
            Vector3 l2 = VectorUtils.ConvertPosUnityToL2j(p);
            VectorUtils.GetSwMapTile(l2, out int tx, out int ty);
            into.Add(VectorUtils.FormatSwMapName(tx, ty));
        }
    }
}