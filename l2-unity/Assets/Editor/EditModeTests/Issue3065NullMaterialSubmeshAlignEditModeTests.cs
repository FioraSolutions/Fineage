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

    const string OrcSymbolFbx = "Assets/Resources/Data/StaticMeshes/orcguild_obj_s/Orcguild_simbol001.fbx";
    const string OrcSymbolMeshRef = "orcguild_obj_s.Orcguild_simbol001";

    const string WallDecoAlignFixture =
        "Assets/Editor/EditModeTests/Fixtures/wall_deco_09_submesh_align.tsv";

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
    public void AssignMissingSlots_succeeds_for_Orcguild_simbol001_none_slot_with_retail_triangles()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(OrcSymbolFbx);
        Assert.IsNotNull(prefab, OrcSymbolFbx);
        GameObject instance = UnityEngine.Object.Instantiate(prefab);
        try
        {
            var mf = instance.GetComponentInChildren<MeshFilter>();
            var mr = instance.GetComponentInChildren<MeshRenderer>();
            Assert.IsNotNull(mf);
            Assert.IsNotNull(mr);
            const int noneUnitySlot = 9;
            const int noneUe2Slot = 9;
            Assert.Greater(mf.sharedMesh.GetIndexCount(noneUnitySlot), 0);
            Material[] importMats = mr.sharedMaterials;
            Assert.IsTrue(
                L2StaticMeshCommittedMatBinding.IsUe2NoneMaterialSlotImporterFork(
                    importMats[noneUnitySlot], noneUe2Slot));

            mr.sharedMaterials = new Material[importMats.Length];
            L2StaticMeshActorMaterialSlots.AssignMissingSlots(instance, OrcSymbolFbx, OrcSymbolMeshRef);
            Assert.IsNotNull(mr.sharedMaterials[noneUnitySlot]);
            Assert.IsTrue(
                L2StaticMeshCommittedMatBinding.IsUe2NoneMaterialSlotImporterFork(
                    mr.sharedMaterials[noneUnitySlot], noneUe2Slot));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(instance);
        }
    }

    [Test]
    public void Wall_deco_09_fixture_skip_none_padding_maps_fifteen_import_names()
    {
        WallDecoAlignFixtureData fixture = LoadWallDecoAlignFixture();
        Assert.AreEqual(16, fixture.Ue2SlotNames.Length);
        Assert.AreEqual(15, fixture.SkipPathImportNames.Length);
        Assert.AreEqual(1, CountEmptyUe2SlotNames(fixture.Ue2SlotNames));

        int submeshCount = fixture.SkipPathImportNames.Length;
        Material[] importMats = MatsNamed(fixture.SkipPathImportNames);
        var mapped = new int[submeshCount];
        Assert.IsTrue(
            L2Ue2StaticMeshUnitySubmeshAlign.TryMapBySkippingEmptyUe2Slots(
                fixture.Ue2SlotNames, submeshCount, mapped));
        Assert.IsTrue(
            L2Ue2StaticMeshUnitySubmeshAlign.MappingMatchesMaterialNames(
                fixture.Ue2SlotNames, importMats, mapped));
        Assert.AreEqual(5, mapped[5], "Unity submesh 5 maps to UE2 slot 5 before the None padding");
        Assert.AreEqual(7, mapped[6], "Unity submesh 6 skips Material=None at UE2 slot 6");
    }

    [Test]
    public void Wall_deco_09_fixture_six_unity_submeshes_align_by_material_name()
    {
        WallDecoAlignFixtureData fixture = LoadWallDecoAlignFixture();
        Assert.AreEqual(6, fixture.UnityImportNames.Length);
        Assert.AreEqual(fixture.UnityImportNames.Length, fixture.UnityToUe2Slot.Length);

        Material[] importMats = MatsNamed(fixture.UnityImportNames);
        int[] mapped = L2Ue2StaticMeshUnitySubmeshAlign.MapUnitySubmeshesToUe2SlotIndices(
            fixture.Ue2SlotNames, importMats, importMats.Length, WallMeshRef);
        CollectionAssert.AreEqual(fixture.UnityToUe2Slot, mapped);
    }

    [Test]
    public void MapBy_skipping_empty_ue2_slots_aligns_wall_deco_none_padding_with_fbx_import_names()
    {
        WallDecoAlignFixtureData fixture = LoadWallDecoAlignFixture();
        int submeshCount = LoadPrefabSubmeshCount(WallFbx);
        if (submeshCount != fixture.SkipPathImportNames.Length)
        {
            Assert.Ignore(
                "wall_deco_09 FBX has " + submeshCount + " submeshes (fixture skip-path expects "
                + fixture.SkipPathImportNames.Length + "; committed export keeps "
                + fixture.UnityImportNames.Length + " non-empty sections).");
        }

        Material[] importMats = LoadFbxImportMaterialsForTest(WallFbx, submeshCount);
        var mapped = new int[submeshCount];
        Assert.IsTrue(
            L2Ue2StaticMeshUnitySubmeshAlign.TryMapBySkippingEmptyUe2Slots(
                fixture.Ue2SlotNames, submeshCount, mapped));
        Assert.IsTrue(
            L2Ue2StaticMeshUnitySubmeshAlign.MappingMatchesMaterialNames(
                fixture.Ue2SlotNames, importMats, mapped));
        Assert.AreEqual(5, mapped[5]);
        Assert.AreEqual(7, mapped[6]);
    }

    [Test]
    public void Wall_deco_09_committed_fbx_submesh_count_matches_fixture_triangle_sections()
    {
        WallDecoAlignFixtureData fixture = LoadWallDecoAlignFixture();
        int submeshCount = LoadPrefabSubmeshCount(WallFbx);
        Assert.AreEqual(
            fixture.UnityImportNames.Length,
            submeshCount,
            "Unity import drops 0-triangle UE2 material sections; see fixture PSK triangle counts");
        Material[] importMats = LoadFbxImportMaterialsForTest(WallFbx, submeshCount);
        for (int i = 0; i < submeshCount; i++)
        {
            Assert.AreEqual(
                fixture.UnityImportNames[i],
                L2TwoSidedMaterials.BaseName(importMats[i].name),
                "FBX import name for submesh " + i);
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
    public void MapUnity_umodel_material_N_index_maps_geometry_on_none_padded_ue2_slot()
    {
        string[] ue = { "", "pati_wood_1", "pati_stone_6", "", "", "pati_tent_fire" };
        Material[] unity = MatsNamed("pati_wood_1", "pati_stone_6", "material_3", "pati_tent_fire");
        int[] map = L2Ue2StaticMeshUnitySubmeshAlign.MapUnitySubmeshesToUe2SlotIndices(
            ue, unity, unity.Length, "unit.campfire_padding");
        Assert.AreEqual(new[] { 1, 2, 3, 5 }, map);
    }

    [Test]
    public void MapUnity_material_N_does_not_steal_named_ue2_slot_at_same_index()
    {
        string[] ue = { "di_gatewall1", "di_s_inwall", "di_s_wall09" };
        Material[] unity = MatsNamed("di_gatewall1", "material_1", "di_s_wall09");
        Assert.IsFalse(
            L2Ue2StaticMeshUnitySubmeshAlign.IsFbxMaterialIndexSlotCompatible(ue, "material_1", 1),
            "material_1 must not bind when UE slot 1 is di_s_inwall");
        int[] map = L2Ue2StaticMeshUnitySubmeshAlign.MapUnitySubmeshesToUe2SlotIndices(
            ue, unity, unity.Length, "unit.wall_collision");
        Assert.AreEqual(new[] { 0, 1, 2 }, map);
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
        Assert.IsNotNull(importMats);
        Assert.AreEqual(
            submeshCount,
            importMats.Length,
            fbxPath + " FBX import material count must match subMeshCount for alignment tests");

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

    sealed class WallDecoAlignFixtureData
    {
        internal string[] Ue2SlotNames = Array.Empty<string>();
        internal string[] SkipPathImportNames = Array.Empty<string>();
        internal string[] UnityImportNames = Array.Empty<string>();
        internal int[] UnityToUe2Slot = Array.Empty<int>();
    }

    static WallDecoAlignFixtureData LoadWallDecoAlignFixture()
    {
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string path = Path.Combine(projectRoot, WallDecoAlignFixture.Replace('/', Path.DirectorySeparatorChar));
        Assert.IsTrue(File.Exists(path), "missing fixture " + WallDecoAlignFixture);

        var ue2 = new List<string>();
        var skipImport = new List<string>();
        var unityImport = new List<string>();
        var unityToUe2 = new List<int>();

        foreach (string rawLine in File.ReadAllLines(path))
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                continue;
            string[] cells = line.Split('\t');
            if (cells.Length < 3)
                continue;
            string kind = cells[0];
            switch (kind)
            {
                case "ue2_slot":
                    ue2.Add(cells[2]);
                    break;
                case "skip_import":
                    skipImport.Add(cells[2]);
                    break;
                case "unity_import":
                    unityImport.Add(cells[2]);
                    break;
                case "unity_to_ue2":
                    unityToUe2.Add(int.Parse(cells[2], System.Globalization.CultureInfo.InvariantCulture));
                    break;
            }
        }

        var data = new WallDecoAlignFixtureData
        {
            Ue2SlotNames = ue2.ToArray(),
            SkipPathImportNames = skipImport.ToArray(),
            UnityImportNames = unityImport.ToArray(),
            UnityToUe2Slot = unityToUe2.ToArray(),
        };
        Assert.AreEqual(16, data.Ue2SlotNames.Length);
        Assert.AreEqual(15, data.SkipPathImportNames.Length);
        Assert.AreEqual(6, data.UnityImportNames.Length);
        Assert.AreEqual(6, data.UnityToUe2Slot.Length);
        return data;
    }
}