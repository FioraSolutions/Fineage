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
}