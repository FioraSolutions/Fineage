using NUnit.Framework;
using UnityEngine;

/// <summary>
/// [agent 1] The renderer set an AnimNotifyPlayback caches must follow the rig. A set cached once kept pointing at
/// destroyed meshes after the hero equipped gear, which made the hero "not rendered" for good (no swing notifies, every
/// booked hit shown at once).
/// </summary>
public sealed class AnimNotifyRendererCacheEditModeTests
{
    static GameObject MakePiece(Transform parent, string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshRenderer>();
        return go;
    }

    [Test]
    public void Never_read_set_is_stale()
    {
        Assert.IsTrue(AnimNotifyRendererCache.IsStale(null, -1, 1));
    }

    [Test]
    public void Unchanged_rig_is_not_stale()
    {
        GameObject root = new GameObject("rig");
        try
        {
            MakePiece(root.transform, "body");
            Renderer[] cached = root.GetComponentsInChildren<Renderer>(true);
            Assert.IsFalse(AnimNotifyRendererCache.IsStale(cached, root.transform.hierarchyCount, root.transform.hierarchyCount));
        }
        finally { Object.DestroyImmediate(root); }
    }

    [Test]
    public void Destroyed_cached_renderer_makes_the_set_stale()
    {
        GameObject root = new GameObject("rig");
        try
        {
            GameObject body = MakePiece(root.transform, "body");
            MakePiece(root.transform, "hair");
            Renderer[] cached = root.GetComponentsInChildren<Renderer>(true);
            int count = root.transform.hierarchyCount;
            Object.DestroyImmediate(body);
            // Same count would be possible if a piece were swapped in place; the destroyed entry alone must trigger it.
            Assert.IsTrue(AnimNotifyRendererCache.IsStale(cached, count, count));
        }
        finally { Object.DestroyImmediate(root); }
    }

    [Test]
    public void Swapped_armor_piece_is_picked_up_by_a_refresh()
    {
        GameObject root = new GameObject("rig");
        try
        {
            GameObject naked = MakePiece(root.transform, "naked_chest");
            Renderer[] cached = root.GetComponentsInChildren<Renderer>(true);
            int count = root.transform.hierarchyCount;

            Object.DestroyImmediate(naked);
            MakePiece(root.transform, "armor_chest");

            Assert.IsTrue(AnimNotifyRendererCache.IsStale(cached, count, root.transform.hierarchyCount));
            Renderer[] fresh = root.GetComponentsInChildren<Renderer>(true);
            Assert.AreEqual(1, fresh.Length);
            Assert.IsFalse(AnimNotifyRendererCache.IsStale(fresh, root.transform.hierarchyCount, root.transform.hierarchyCount));
        }
        finally { Object.DestroyImmediate(root); }
    }

    [Test]
    public void Added_piece_makes_the_set_stale()
    {
        GameObject root = new GameObject("rig");
        try
        {
            MakePiece(root.transform, "body");
            Renderer[] cached = root.GetComponentsInChildren<Renderer>(true);
            int count = root.transform.hierarchyCount;
            MakePiece(root.transform, "weapon");
            Assert.IsTrue(AnimNotifyRendererCache.IsStale(cached, count, root.transform.hierarchyCount));
        }
        finally { Object.DestroyImmediate(root); }
    }
}
