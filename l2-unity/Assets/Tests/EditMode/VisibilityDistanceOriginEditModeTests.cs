using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

/// <summary>#2459: draw distance is measured from the player pawn, the frustum test from the camera.</summary>
public sealed class VisibilityDistanceOriginEditModeTests
{
    [TearDown]
    public void TearDown() => VisibilityDistanceOrigin.PublishPlayer(false, Vector3.zero);

    [Test]
    public void Resolve_usesPlayerWhenPublished_elseCamera()
    {
        VisibilityDistanceOrigin.PublishPlayer(false, Vector3.zero);
        Assert.AreEqual(new Vector3(0f, 0f, -20f), VisibilityDistanceOrigin.Resolve(new Vector3(0f, 0f, -20f)));
        VisibilityDistanceOrigin.PublishPlayer(true, new Vector3(1f, 2f, 3f));
        Assert.AreEqual(new Vector3(1f, 2f, 3f), VisibilityDistanceOrigin.Resolve(new Vector3(0f, 0f, -20f)));
    }

    [Test]
    public void IsVisible_distanceFromPlayer_notFromZoomedOutCamera()
    {
        // Camera 20 m behind the player; mob 35 m in front of the player, draw distance 40 m (+radius):
        // 35 m from the player (visible), 55 m from the camera (legacy cull).
        var planes = new NativeArray<float4>(0, Allocator.Temp);
        float3 player = float3.zero;
        float3 camera = new float3(0f, 0f, -20f);
        float3 mob = new float3(0f, 0f, 35f);
        Assert.IsFalse(VisibilitySphereFrustumCull.IsVisible(mob, 0f, camera, 40f, planes), "legacy: from camera");
        Assert.IsTrue(VisibilitySphereFrustumCull.IsVisible(mob, 0f, camera, player, 40f, planes), "from player");
        planes.Dispose();
    }

    [Test]
    public void IsVisible_frustumStillFromCameraPlanes()
    {
        var planes = new NativeArray<float4>(1, Allocator.Temp);
        planes[0] = new float4(0f, 0f, 1f, 0f); // visible half-space z >= 0 (camera looks +Z)
        float3 behind = new float3(0f, 0f, -10f);
        Assert.IsFalse(VisibilitySphereFrustumCull.IsVisible(behind, 1f, float3.zero, behind, 100f, planes));
        planes.Dispose();
    }
}
