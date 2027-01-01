using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Refs #3033 — coplanar cast layers use SortingGroup + per-renderer order, not shared-material mutation.</summary>
public sealed class ItScrollOfEscapeCa3033EditModeTests
{
    const string PrefabResourcesPath =
        "Data/Effects/imported-missing/it_scroll_of_escape_ca/it_scroll_of_escape_ca/it_scroll_of_escape_ca";

    [Test]
    public void Play_apply_sorting_group_and_monotonic_per_renderer_order_by_uc_emitter_index()
    {
        GameObject prefab = Resources.Load<GameObject>(PrefabResourcesPath);
        Assert.IsNotNull(prefab, "Resources/" + PrefabResourcesPath);

        var materialsBefore = SnapshotSharedMaterialInstances(prefab);

        GameObject instance = Object.Instantiate(prefab);
        var particle = instance.GetComponent<L2Particle>();
        Assert.IsNotNull(particle);

        particle.Play();

        SortingGroup group = instance.GetComponent<SortingGroup>();
        Assert.IsNotNull(group, "SortingGroup on effect root");

        EffectPart[] parts = particle.GetParticleGroupsInAuthoringOrder();
        Assert.GreaterOrEqual(parts.Length, 4, "it_scroll_of_escape_ca UC emitters");

        var orders = new List<int>();
        for (int i = 0; i < parts.Length; i++)
        {
            int expected = i * L2FxEmitterIndexDrawOrder.SortingStride;
            Renderer[] renderers = parts[i].GetComponentsInChildren<Renderer>(true);
            Assert.IsNotEmpty(renderers, parts[i].name + " renderers");
            for (int r = 0; r < renderers.Length; r++)
            {
                Assert.AreEqual(expected, renderers[r].sortingOrder, parts[i].name + " sortingOrder");
                orders.Add(renderers[r].sortingOrder);
            }
        }

        for (int i = 1; i < orders.Count; i++)
        {
            Assert.GreaterOrEqual(orders[i], orders[i - 1], "non-decreasing per-emitter renderer order");
        }

        var materialsAfter = SnapshotSharedMaterialInstances(instance);
        AssertSharedMaterialsUnchanged(materialsBefore, materialsAfter);

        Object.DestroyImmediate(instance);
    }

    [Test]
    public void DarkMatter_mesh_emitter_sorts_before_MC_mesh_emitter()
    {
        GameObject prefab = Resources.Load<GameObject>(PrefabResourcesPath);
        GameObject instance = Object.Instantiate(prefab);
        var particle = instance.GetComponent<L2Particle>();
        particle.Play();

        int darkMatterOrder = MinSortingOrderUnder(instance.transform, "MeshEmitter0");
        int mcOrder = MinSortingOrderUnder(instance.transform, "MeshEmitter1");
        Assert.Less(darkMatterOrder, mcOrder, "DarkMatter (MeshEmitter0) must paint under MC (MeshEmitter1)");

        Object.DestroyImmediate(instance);
    }

    static int MinSortingOrderUnder(Transform root, string emitterName)
    {
        Transform t = FindChildRecursive(root, emitterName);
        Assert.IsNotNull(t, emitterName);
        Renderer[] renderers = t.GetComponentsInChildren<Renderer>(true);
        Assert.IsNotEmpty(renderers);
        int min = renderers[0].sortingOrder;
        for (int i = 1; i < renderers.Length; i++)
        {
            min = Mathf.Min(min, renderers[i].sortingOrder);
        }

        return min;
    }

    static Transform FindChildRecursive(Transform root, string name)
    {
        if (root.name == name)
        {
            return root;
        }

        for (int i = 0; i < root.childCount; i++)
        {
            Transform nested = FindChildRecursive(root.GetChild(i), name);
            if (nested != null)
            {
                return nested;
            }
        }

        return null;
    }

    static Dictionary<string, Material> SnapshotSharedMaterialInstances(GameObject root)
    {
        var map = new Dictionary<string, Material>();
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Material[] mats = renderers[i].sharedMaterials;
            if (mats == null)
            {
                continue;
            }

            for (int m = 0; m < mats.Length; m++)
            {
                Material mat = mats[m];
                if (mat == null)
                {
                    continue;
                }

                string key = renderers[i].transform.GetHierarchyPath() + "#" + m;
                map[key] = mat;
            }
        }

        return map;
    }

    static void AssertSharedMaterialsUnchanged(
        Dictionary<string, Material> before,
        Dictionary<string, Material> after)
    {
        foreach (var kv in before)
        {
            Assert.IsTrue(after.TryGetValue(kv.Key, out Material matAfter), kv.Key);
            Assert.AreSame(kv.Value, matAfter, "sharedMaterial instance must not be replaced for " + kv.Key);
        }
    }
}

static class TransformHierarchyPathExtensions
{
    public static string GetHierarchyPath(this Transform t)
    {
        if (t.parent == null)
        {
            return t.name;
        }

        return t.parent.GetHierarchyPath() + "/" + t.name;
    }
}