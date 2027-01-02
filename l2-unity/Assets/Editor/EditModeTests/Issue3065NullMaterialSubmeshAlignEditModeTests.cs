using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Refs #3065: tile rebake must bind static meshes whose prefab renderers have null/placeholder slots
/// while UE2 Materials[] still lists None padding or FBX submesh count differs from props length.
/// </summary>
public sealed class Issue3065NullMaterialSubmeshAlignEditModeTests
{
    const string MushFbx = "Assets/Resources/Data/StaticMeshes/Oren_sporesea_S/mush_piece_04.fbx";
    const string MushMeshRef = "Oren_sporesea_S.mush_piece_04";

    const string WallFbx = "Assets/Resources/Data/StaticMeshes/Oren_ded_s/wall_deco_09.fbx";
    const string WallMeshRef = "Oren_ded_s.wall_deco_09";

    const string OrcFbx = "Assets/Resources/Data/StaticMeshes/Quest_worldcamp_S/Worldcamp_orc03.fbx";
    const string OrcMeshRef = "Quest_worldcamp_S.camp_orc.Worldcamp_orc03";

    [Test]
    public void AssignMissingSlots_succeeds_for_mush_piece_04_with_null_renderer_slots()
    {
        RunAssignMissingSlotsWithClearedRenderer(MushFbx, MushMeshRef);
    }

    [Test]
    public void AssignMissingSlots_succeeds_for_wall_deco_09_with_null_renderer_slots()
    {
        RunAssignMissingSlotsWithClearedRenderer(WallFbx, WallMeshRef);
    }

    [Test]
    public void AssignMissingSlots_succeeds_for_Worldcamp_orc03_with_null_renderer_slots()
    {
        RunAssignMissingSlotsWithClearedRenderer(OrcFbx, OrcMeshRef);
    }

    [Test]
    public void MapBy_skipping_empty_ue2_slots_aligns_wall_deco_none_padding_without_fbx_names()
    {
        string props = L2StaticMeshActorMaterialSlots.ResolvePropsPath(WallFbx, WallMeshRef);
        var refs = L2StaticMeshActorMaterialSlots.ParseMaterialRefs(File.ReadAllText(props));
        string[] ueNames = L2StaticMeshActorMaterialSlots.BuildUe2SlotNamesFromPropsRefs(refs);
        int submeshCount = LoadPrefabSubmeshCount(WallFbx);
        Assert.AreEqual(15, submeshCount);
        Assert.AreEqual(16, ueNames.Length);

        var mapped = new int[submeshCount];
        Assert.IsTrue(
            L2Ue2StaticMeshUnitySubmeshAlign.TryMapBySkippingEmptyUe2Slots(ueNames, submeshCount, mapped));
        Assert.AreEqual(5, mapped[5], "Unity submesh 5 still maps to UE2 slot 5 before the None padding");
        Assert.AreEqual(7, mapped[6], "Unity submesh 6 skips Material=None at UE2 slot 6");
    }

    static void RunAssignMissingSlotsWithClearedRenderer(string fbxPath, string meshRef)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        Assert.IsNotNull(prefab, fbxPath);
        GameObject instance = Object.Instantiate(prefab);
        try
        {
            var mf = instance.GetComponentInChildren<MeshFilter>();
            var mr = instance.GetComponentInChildren<MeshRenderer>();
            Assert.IsNotNull(mf);
            Assert.IsNotNull(mr);
            int submeshCount = mf.sharedMesh.subMeshCount;
            mr.sharedMaterials = new Material[submeshCount];
            L2StaticMeshActorMaterialSlots.AssignMissingSlots(instance, fbxPath, meshRef);
            Material[] after = mr.sharedMaterials;
            Assert.AreEqual(submeshCount, after.Length);
            for (int i = 0; i < after.Length; i++)
            {
                Assert.IsNotNull(after[i], meshRef + " slot " + i + " still null after AssignMissingSlots");
            }
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    static int LoadPrefabSubmeshCount(string fbxPath)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        Assert.IsNotNull(prefab, fbxPath);
        GameObject instance = Object.Instantiate(prefab);
        try
        {
            return instance.GetComponentInChildren<MeshFilter>().sharedMesh.subMeshCount;
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }
}