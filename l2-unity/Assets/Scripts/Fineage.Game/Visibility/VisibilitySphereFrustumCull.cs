using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

/// <summary>Shared distance + frustum sphere test for pawns and instanced map deco.</summary>
public static class VisibilitySphereFrustumCull
{
    public const int FrustumPlaneCount = 6;

    /// <summary>L2 view distance is horizontal (XZ); altitude must not shrink draw range (#2496).</summary>
    public static float PlanarDistanceSq(float3 from, float3 to)
    {
        float3 d = to - from;
        d.y = 0f;
        return math.lengthsq(d);
    }

    public static void FillFrustumPlanes(Camera camera, Plane[] scratch, NativeArray<float4> nativePlanes)
    {
        GeometryUtility.CalculateFrustumPlanes(camera, scratch);
        for (int p = 0; p < FrustumPlaneCount; p++)
        {
            Plane plane = scratch[p];
            Vector3 n = plane.normal;
            nativePlanes[p] = new float4(n.x, n.y, n.z, plane.distance);
        }
    }

    /// <summary>Distance is measured from <paramref name="cameraPosition"/> (legacy callers).</summary>
    public static bool IsVisible(
        float3 center,
        float radius,
        float3 cameraPosition,
        float maxDrawDistance,
        NativeArray<float4> frustumPlanes)
    {
        return IsVisible(center, radius, cameraPosition, cameraPosition, maxDrawDistance, frustumPlanes);
    }

    /// <summary>
    /// #2459: the draw-distance test is measured from <paramref name="distanceOrigin"/> (the local player, as in the
    /// original client where view distance is around the pawn), the frustum test stays from the camera planes.
    /// </summary>
    public static bool IsVisible(
        float3 center,
        float radius,
        float3 cameraPosition,
        float3 distanceOrigin,
        float maxDrawDistance,
        NativeArray<float4> frustumPlanes)
    {
        float limit = maxDrawDistance + radius;
        if (PlanarDistanceSq(center, distanceOrigin) > limit * limit)
            return false;

        for (int p = 0; p < frustumPlanes.Length; p++)
        {
            float4 plane = frustumPlanes[p];
            float dist = math.dot(plane.xyz, center) + plane.w;
            if (dist < -radius)
                return false;
        }

        return true;
    }
}