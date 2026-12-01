using UnityEngine;

/// <summary>
/// Shared L2 horizontal plane (X,Y) for world map, detailed maps, and party pins.
/// Matches Interlude NCMinimapWnd::WorldToMap axis packing: ConvertPosToUnity stores
/// L2 (x,y,z) as Unity (y,z,x)/52.5, so map L2 x = Unity z and map L2 y = Unity x.
/// </summary>
public static class L2MapCoordinates
{
    public static Vector2 MapPlaneFromUnity(Vector3 unityWorld)
    {
        float l2X = unityWorld.z / VectorUtils.L2UuToUnity;
        float l2Y = unityWorld.x / VectorUtils.L2UuToUnity;
        return new Vector2(l2X, l2Y);
    }

    public static Vector2 MapPlaneFromL2jVector(Vector3 l2jVector)
    {
        // ConvertPosUnityToL2j returns (L2.x, L2.y, L2.z). Map plane is horizontal X/Y —
        // using .z here put the player's height on the map and froze the pin.
        return new Vector2(l2jVector.x, l2jVector.y);
    }
}