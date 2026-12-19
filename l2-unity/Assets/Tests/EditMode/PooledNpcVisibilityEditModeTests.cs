using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2518: pooled NPC/mob bodies must not respawn with VisibilityManager cull flags stuck on.
/// </summary>
public sealed class PooledNpcVisibilityEditModeTests
{
    [Test]
    public void ResetForSpawn_clears_forceRenderingOff_on_body_not_click_area()
    {
        var root = new GameObject("gremlin_pool_probe");
        var body = new GameObject("body");
        body.transform.SetParent(root.transform, false);
        var bodyRenderer = body.AddComponent<MeshRenderer>();
        bodyRenderer.forceRenderingOff = true;

        var pick = new GameObject("click_area");
        pick.transform.SetParent(root.transform, false);
        var pickRenderer = pick.AddComponent<MeshRenderer>();
        pickRenderer.enabled = false;
        pickRenderer.forceRenderingOff = true;

        try
        {
            PooledNpcRendererVisibility.ResetForSpawn(root);
            Assert.IsFalse(bodyRenderer.forceRenderingOff, "body mesh must draw after pool checkout");
            Assert.IsTrue(pickRenderer.forceRenderingOff, "click_area stays off by design");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void ResetForSpawn_clears_forceRenderingOff_on_inactive_child_renderer()
    {
        var root = new GameObject("inactive_cull_probe");
        var child = new GameObject("skinned");
        child.transform.SetParent(root.transform, false);
        child.SetActive(false);
        var smr = child.AddComponent<SkinnedMeshRenderer>();
        smr.forceRenderingOff = true;

        try
        {
            PooledNpcRendererVisibility.ResetForSpawn(root);
            Assert.IsFalse(smr.forceRenderingOff, "inactive culled renderer must reset for respawn");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }
}