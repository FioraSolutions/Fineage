using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2518: crowd draw overrides must not stick on pooled pawn bodies after roster unregister.
/// </summary>
public sealed class PooledNpcVisibilityEditModeTests
{
    [Test]
    public void ReleaseCrowdDrawOverrides_clears_body_not_EntityPickVolumeRoot_renderers()
    {
        var root = new GameObject("gremlin_pool_probe");
        var body = new GameObject("body");
        body.transform.SetParent(root.transform, false);
        var bodyRenderer = body.AddComponent<MeshRenderer>();
        bodyRenderer.forceRenderingOff = true;

        var pickRoot = new GameObject(EntitySpawnShared.ClickAreaName);
        pickRoot.transform.SetParent(root.transform, false);
        pickRoot.AddComponent<EntityPickVolumeRoot>();
        var pickRenderer = pickRoot.AddComponent<MeshRenderer>();
        pickRenderer.enabled = false;
        pickRenderer.forceRenderingOff = true;

        try
        {
            PawnCrowdDrawVisibility.ReleaseCrowdDrawOverrides(root.transform);
            Assert.IsFalse(bodyRenderer.forceRenderingOff, "body mesh must draw after roster release");
            Assert.IsTrue(pickRenderer.forceRenderingOff, "pick-volume renderer stays off by policy");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void ReleaseCrowdDrawOverrides_clears_inactive_child_renderer()
    {
        var root = new GameObject("inactive_cull_probe");
        var child = new GameObject("skinned");
        child.transform.SetParent(root.transform, false);
        child.SetActive(false);
        var smr = child.AddComponent<SkinnedMeshRenderer>();
        smr.forceRenderingOff = true;

        try
        {
            PawnCrowdDrawVisibility.ReleaseCrowdDrawOverrides(root.transform);
            Assert.IsFalse(smr.forceRenderingOff, "inactive culled renderer must reset when leaving roster");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void IsExcludedFromCrowdDraw_uses_EntityPickVolumeRoot_not_name()
    {
        var root = new GameObject("pawn");
        var misnamed = new GameObject("body_mesh");
        misnamed.transform.SetParent(root.transform, false);
        var r = misnamed.AddComponent<MeshRenderer>();
        Assert.IsFalse(PawnCrowdDrawVisibility.IsExcludedFromCrowdDraw(r));

        var pick = new GameObject("not_click_area_label");
        pick.transform.SetParent(root.transform, false);
        pick.AddComponent<EntityPickVolumeRoot>();
        var pickRenderer = pick.AddComponent<MeshRenderer>();
        Assert.IsTrue(PawnCrowdDrawVisibility.IsExcludedFromCrowdDraw(pickRenderer));

        Object.DestroyImmediate(root);
    }
}