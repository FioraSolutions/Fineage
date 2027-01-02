using UnityEngine;

/// <summary>
/// Interlude outdoor lighting uses terrain intensity grids and static-mesh vertex light,
/// not Unity cascade shadows from the global directional (NMovableSunLight) sun.
/// </summary>
public static class L2WorldSunLight
{
    public static void ApplyInterludePolicy(Light light)
    {
        if (light == null || light.type != LightType.Directional)
            return;
        if (light.shadows != LightShadows.None)
            light.shadows = LightShadows.None;
    }
}