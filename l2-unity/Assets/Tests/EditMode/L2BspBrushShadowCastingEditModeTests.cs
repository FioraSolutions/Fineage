using Fineage.TerrainBsp;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// #2390: BSP bakes duplicate each face for retail parity; shadow maps must use
/// <see cref="ShadowCastingMode.TwoSided"/> or directional light leaks at wall seams.
/// </summary>
public sealed class L2BspBrushShadowCastingEditModeTests
{
    [Test]
    public void Baked_mesh_emit_policy_duplicates_each_face()
    {
        Assert.AreEqual(2, L2BspBrushMeshEmit.SidesPerFace);
    }

    [Test]
    public void Baked_BSP_shadow_mode_is_two_sided()
    {
        Assert.AreEqual(ShadowCastingMode.TwoSided, L2BspBrushShadowCasting.ModeForBakedMesh);
    }

    [Test]
    public void ApplyToBspHierarchy_sets_two_sided_shadows_on_BSP_child()
    {
        var root = new GameObject("Brushes");
        var bsp = new GameObject("BSP");
        bsp.transform.SetParent(root.transform, false);
        var mr = bsp.AddComponent<MeshRenderer>();
        mr.shadowCastingMode = ShadowCastingMode.On;

        L2BspBrushShadowCasting.ApplyToBspHierarchy(root);
        Assert.AreEqual(ShadowCastingMode.TwoSided, mr.shadowCastingMode);

        Object.DestroyImmediate(root);
    }

    [Test]
    public void Orc_temple_18_14_brushes_prefab_gets_two_sided_shadows_after_tile_bind_policy()
    {
        const string path = "Assets/Resources/Data/Maps/18_14/Brushes.prefab";
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        Assert.IsNotNull(prefab, "missing " + path);
        GameObject instance = Object.Instantiate(prefab);
        try
        {
            MeshRenderer bsp = instance.GetComponentInChildren<MeshRenderer>(true);
            Assert.IsNotNull(bsp, "Brushes.prefab has no MeshRenderer");
            Assert.AreEqual("BSP", bsp.gameObject.name);
            L2BspBrushShadowCasting.ApplyToBspHierarchy(instance);
            Assert.AreEqual(ShadowCastingMode.TwoSided, bsp.shadowCastingMode,
                "committed prefabs may still store On until rebake; runtime tile bind must fix shadow mode");
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }
}