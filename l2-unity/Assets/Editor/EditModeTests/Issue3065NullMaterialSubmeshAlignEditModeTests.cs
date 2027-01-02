using System;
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
    public void MapBy_skipping_empty_ue2_slots_aligns_wall_deco_none_padding_with_fbx_import_names()
    {
        string props = L2StaticMeshActorMaterialSlots.ResolvePropsPath(WallFbx, WallMeshRef);
        var refs = L2StaticMeshActorMaterialSlots.ParseMaterialRefs(File.ReadAllText(props));
        string[] ueNames = L2StaticMeshActorMaterialSlots.BuildUe2SlotNamesFromPropsRefs(refs);
        Assert.AreEqual(16, ueNames.Length);
        int expectedUnitySlots = ueNames.Length - CountEmptyUe2SlotNames(ueNames);
        int submeshCount = LoadPrefabSubmeshCount(WallFbx);
        if (submeshCount != expectedUnitySlots)
        {
            Assert.Ignore(
                "wall_deco_09 FBX has " + submeshCount + " submeshes (expected " + expectedUnitySlots
                + "); full umodel FBX required for import-name integration check.");
        }

        Material[] importMats = LoadFbxImportMaterialsForTest(WallFbx, submeshCount);
        var mapped = new int[submeshCount];
        Assert.IsTrue(
            L2Ue2StaticMeshUnitySubmeshAlign.TryMapBySkippingEmptyUe2Slots(ueNames, submeshCount, mapped));
        Assert.IsTrue(
            L2Ue2StaticMeshUnitySubmeshAlign.MappingMatchesMaterialNames(ueNames, importMats, mapped));
        Assert.AreEqual(5, mapped[5], "Unity submesh 5 still maps to UE2 slot 5 before the None padding");
        Assert.AreEqual(7, mapped[6], "Unity submesh 6 skips Material=None at UE2 slot 6");

        for (int i = 0; i < submeshCount; i++)
        {
            string fbxBase = L2TwoSidedMaterials.BaseName(importMats[i].name);
            Assert.AreEqual(ueNames[mapped[i]], fbxBase,
                "FBX import name must match UE2 slot name for submesh " + i);
        }
    }

    [Test]
    public void MapUnity_fbx_drops_only_none_slots_maps_by_skip_when_names_agree()
    {
        string[] ue = { "mat_a", "mat_b", "", "mat_c" };
        Material[] unity = MatsNamed("mat_a", "mat_b", "mat_c");
        int[] map = L2Ue2StaticMeshUnitySubmeshAlign.MapUnitySubmeshesToUe2SlotIndices(
            ue, unity, 3, "unit.none_drop");
        Assert.AreEqual(new[] { 0, 1, 3 }, map);
    }

    [Test]
    public void MapUnity_equal_slot_count_uses_identity_without_skip()
    {
        string[] ue = { "mat_a", "mat_b", "mat_c" };
        Material[] unity = MatsNamed("mat_a", "mat_b", "mat_c");
        int[] map = L2Ue2StaticMeshUnitySubmeshAlign.MapUnitySubmeshesToUe2SlotIndices(
            ue, unity, 3, "unit.identity");
        Assert.AreEqual(new[] { 0, 1, 2 }, map);
    }

    [Test]
    public void MapUnity_deduped_same_material_with_none_dropped_falls_through_to_name_alignment()
    {
        string[] ue = { "shared", "shared", "", "other" };
        Material[] unity = MatsNamed("shared", "other");
        var skipMapped = new int[2];
        Assert.IsFalse(
            L2Ue2StaticMeshUnitySubmeshAlign.TryMapBySkippingEmptyUe2Slots(ue, 2, skipMapped));
        int[] map = L2Ue2StaticMeshUnitySubmeshAlign.MapUnitySubmeshesToUe2SlotIndices(
            ue, unity, 2, "unit.dedup");
        Assert.AreEqual(0, map[0]);
        Assert.AreEqual(3, map[1]);
    }

    [Test]
    public void MapUnity_skip_rejected_when_fbx_keeps_none_but_drops_real_slot()
    {
        string[] ue = { "mat_a", "mat_b", "", "mat_c" };
        Material[] unity = MatsNamed("mat_a", "mat_placeholder", "mat_c");
        var skipMapped = new int[3];
        Assert.IsTrue(
            L2Ue2StaticMeshUnitySubmeshAlign.TryMapBySkippingEmptyUe2Slots(ue, 3, skipMapped),
            "counts hint skip path");
        Assert.IsFalse(
            L2Ue2StaticMeshUnitySubmeshAlign.MappingMatchesMaterialNames(ue, unity, skipMapped),
            "FBX [A, placeholder, C] disagrees with UE slot 1 mat_b");

        var ex = Assert.Throws<InvalidDataException>(() =>
            L2Ue2StaticMeshUnitySubmeshAlign.MapUnitySubmeshesToUe2SlotIndices(
                ue, unity, 3, "unit.skip_reject"));
        StringAssert.Contains("mat_placeholder", ex.Message);
    }

    [Test]
    public void MapUnity_null_import_material_throws_instead_of_generic_null_slot()
    {
        string[] ue = { "only_a", "" };
        Material[] unity = new Material[1];
        var ex = Assert.Throws<InvalidDataException>(() =>
            L2Ue2StaticMeshUnitySubmeshAlign.MapUnitySubmeshesToUe2SlotIndices(
                ue, unity, 1, "unit.missing_name"));
        StringAssert.Contains("has null material", ex.Message);
        StringAssert.Contains("unit.missing_name", ex.Message);
    }

    static void RunAssignMissingSlotsWithClearedRenderer(string fbxPath, string meshRef)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        Assert.IsNotNull(prefab, fbxPath);
        GameObject instance = UnityEngine.Object.Instantiate(prefab);
        try
        {
            var mf = instance.GetComponentInChildren<MeshFilter>();
            var mr = instance.GetComponentInChildren<MeshRenderer>();
            Assert.IsNotNull(mf);
            Assert.IsNotNull(mr);
            int submeshCount = mf.sharedMesh.subMeshCount;

            string propsPath = L2StaticMeshActorMaterialSlots.ResolvePropsPath(fbxPath, meshRef);
            var refs = L2StaticMeshActorMaterialSlots.ParseMaterialRefs(File.ReadAllText(propsPath));
            string[] ueSlotNames = L2StaticMeshActorMaterialSlots.BuildUe2SlotNamesFromPropsRefs(refs);
            Material[] importMats = LoadFbxImportMaterialsForTest(fbxPath, submeshCount);
            int[] submeshToUeSlot = L2Ue2StaticMeshUnitySubmeshAlign.MapUnitySubmeshesToUe2SlotIndices(
                ueSlotNames, importMats, submeshCount, meshRef);

            mr.sharedMaterials = new Material[submeshCount];
            L2StaticMeshActorMaterialSlots.AssignMissingSlots(instance, fbxPath, meshRef);
            Material[] after = mr.sharedMaterials;
            Assert.AreEqual(submeshCount, after.Length);
            for (int i = 0; i < after.Length; i++)
            {
                Assert.IsNotNull(after[i], meshRef + " slot " + i + " still null after AssignMissingSlots");
                string propsUeRef = refs[submeshToUeSlot[i]];
                if (string.IsNullOrEmpty(propsUeRef))
                    continue;
                string expected = L2Ue2MaterialChain.ShortName(propsUeRef);
                Assert.AreEqual(expected, L2TwoSidedMaterials.BaseName(after[i].name),
                    meshRef + " slot " + i + " material name");
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(instance);
        }
    }

    static Material[] LoadFbxImportMaterialsForTest(string fbxPath, int submeshCount)
    {
        GameObject fbxRoot = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath.Replace('\\', '/'));
        Assert.IsNotNull(fbxRoot, fbxPath);
        MeshFilter[] meshFilters = fbxRoot.GetComponentsInChildren<MeshFilter>(true);
        MeshRenderer mr = null;
        for (int f = 0; f < meshFilters.Length; f++)
        {
            MeshFilter mf = meshFilters[f];
            if (mf.sharedMesh == null || mf.sharedMesh.subMeshCount != submeshCount)
                continue;
            mr = mf.GetComponent<MeshRenderer>();
            if (mr != null)
                break;
        }

        Assert.IsNotNull(mr, fbxPath);
        Material[] importMats = mr.sharedMaterials;
        Assert.AreEqual(submeshCount, importMats.Length);
        return importMats;
    }

    static int LoadPrefabSubmeshCount(string fbxPath)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        Assert.IsNotNull(prefab, fbxPath);
        GameObject instance = UnityEngine.Object.Instantiate(prefab);
        try
        {
            MeshFilter[] meshFilters = instance.GetComponentsInChildren<MeshFilter>(true);
            int maxSubmeshes = 0;
            for (int f = 0; f < meshFilters.Length; f++)
            {
                Mesh mesh = meshFilters[f].sharedMesh;
                if (mesh != null && mesh.subMeshCount > maxSubmeshes)
                    maxSubmeshes = mesh.subMeshCount;
            }

            Assert.Greater(maxSubmeshes, 0, fbxPath);
            return maxSubmeshes;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(instance);
        }
    }

    static int CountEmptyUe2SlotNames(string[] ueNames)
    {
        int empty = 0;
        for (int i = 0; i < ueNames.Length; i++)
        {
            if (string.IsNullOrEmpty(ueNames[i]))
                empty++;
        }

        return empty;
    }

    static Material[] MatsNamed(params string[] names)
    {
        Shader shader = Shader.Find("Standard") ?? Shader.Find("Hidden/InternalErrorShader");
        var arr = new Material[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            arr[i] = new Material(shader);
            arr[i].name = names[i];
        }

        return arr;
    }
}