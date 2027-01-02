using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2726: retail UE2 StaticMeshes may keep Materials[] slots with 0 triangles. Unity import drops
/// empty submeshes, so UE2 slot indices must not be assigned by truncation; align by FBX material name.
/// </summary>
public sealed class Ue2EmptyStaticMeshSlot2726EditModeTests
{
    const string GateMeshRef = "castle_kent_s.Main_Gate_Tower";
    const string GateFbx = "Assets/Resources/Data/StaticMeshes/Castle_Kent_s/Main_Gate_Tower.fbx";

    [Test]
    public void Main_Gate_Tower_retail_fbx_keeps_ue2_slot_17_but_with_zero_triangles()
    {
        Assert.IsTrue(
            L2Ue2StaticMeshCollisionIndex.Default.TryGet(GateMeshRef, out var entry),
            "collision index missing " + GateMeshRef);
        Assert.AreEqual(25, entry.Slots.Count);
        Assert.AreEqual("GL_CA_in_wall", entry.Slots[17].MaterialName);

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GateFbx);
        Assert.IsNotNull(prefab, GateFbx);
        GameObject instance = Object.Instantiate(prefab);
        try
        {
            var mf = instance.GetComponentInChildren<MeshFilter>();
            var mr = instance.GetComponentInChildren<MeshRenderer>();
            Assert.IsNotNull(mf);
            Assert.IsNotNull(mr);
            int unitySubmeshes = mf.sharedMesh.subMeshCount;
            Assert.Less(unitySubmeshes, entry.Slots.Count,
                "Unity must drop at least one empty retail FBX material group for Main_Gate_Tower");
            Material[] mats = mr.sharedMaterials;
            Assert.AreEqual(unitySubmeshes, mats.Length);

            bool hasRoofOnSubmesh17 = mats.Length > 17
                && mats[17] != null
                && mats[17].name.IndexOf("GL_CA_roof", System.StringComparison.OrdinalIgnoreCase) >= 0;
            Assert.IsTrue(hasRoofOnSubmesh17,
                "Unity submesh 17 should carry GL_CA_roof geometry after empty GL_CA_in_wall slot is dropped");
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    [Test]
    public void MapPropsRefs_aligns_gate_tower_submesh_17_to_roof_not_in_wall()
    {
        Assert.IsTrue(
            L2Ue2StaticMeshCollisionIndex.Default.TryGet(GateMeshRef, out var entry),
            GateMeshRef);

        List<string> propsRefs = BuildTexturePropsRefsFromCollisionEntry(entry);
        Assert.AreEqual(25, propsRefs.Count);

        GameObject instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(GateFbx));
        try
        {
            var mr = instance.GetComponentInChildren<MeshRenderer>();
            Material[] mats = mr.sharedMaterials;
            int submeshCount = mats.Length;
            List<string> perUnity = L2StaticMeshActorMaterialSlots.MapPropsRefsToUnitySubmeshes(
                propsRefs,
                mats,
                submeshCount,
                GateMeshRef);

            Assert.AreEqual(submeshCount, perUnity.Count);
            string roofRef = propsRefs[18];
            Assert.IsTrue(roofRef.IndexOf("GL_CA_roof", System.StringComparison.OrdinalIgnoreCase) >= 0);
            Assert.AreEqual(roofRef, perUnity[17],
                "Submesh 17 must bind UE2 slot 18 (GL_CA_roof), not slot 17 (empty GL_CA_in_wall)");
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    [Test]
    public void Truncating_props_to_submesh_count_misaligns_main_gate_tower_slot_17()
    {
        Assert.IsTrue(
            L2Ue2StaticMeshCollisionIndex.Default.TryGet(GateMeshRef, out var entry),
            GateMeshRef);
        List<string> propsRefs = BuildTexturePropsRefsFromCollisionEntry(entry);
        GameObject instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(GateFbx));
        try
        {
            int submeshCount = instance.GetComponentInChildren<MeshFilter>().sharedMesh.subMeshCount;
            List<string> truncated = L2StaticMeshActorMaterialSlots.TrimRefsToSubmeshCount(propsRefs, submeshCount);
            string wrongRef = truncated[17];
            Assert.IsTrue(wrongRef.IndexOf("GL_CA_in_wall", System.StringComparison.OrdinalIgnoreCase) >= 0,
                "Legacy truncate-by-head maps Unity submesh 17 to empty GL_CA_in_wall");
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    static List<string> BuildTexturePropsRefsFromCollisionEntry(L2Ue2StaticMeshCollisionEntry entry)
    {
        var refs = new List<string>(entry.Slots.Count);
        for (int i = 0; i < entry.Slots.Count; i++)
        {
            string name = entry.Slots[i].MaterialName;
            if (string.IsNullOrEmpty(name))
            {
                refs.Add(null);
                continue;
            }
            refs.Add("Texture'Castle_Kent_t." + name + "'");
        }
        return refs;
    }
}