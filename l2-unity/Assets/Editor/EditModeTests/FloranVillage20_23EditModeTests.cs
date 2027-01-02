using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Refs #2712, #2729, #2730: Floran Village (<c>20_23</c>) terrain splats and Dion_SV_S <c>DS_H06</c> materials.
/// </summary>
public sealed class FloranVillage20_23EditModeTests
{
    const string TileId = "20_23";
    const string TileFolder = "Assets/Resources/Data/Maps/20_23";
    const string StaticMeshShader = "L2/World/StaticMeshModulate2X";

    static readonly (int Slot, string MatName, string CommittedPath)[] DsH06Slots =
    {
        (0, "di_s_roof_deco", "Assets/Resources/Data/Textures/dion_sv_t/Materials/di_s_roof_deco.mat"),
        (1, "di_s_roofn_2", "Assets/Resources/Data/Textures/dion_sv_t/Materials/di_s_roofn_2.mat"),
        (2, "di_s_roof", "Assets/Resources/Data/Textures/dion_sv_t/Materials/di_s_roof.mat"),
        (3, "di_s_roof07", "Assets/Resources/Data/Textures/dion_sv_t/Materials/di_s_roof07.mat"),
        (4, "di_s_wall04b", "Assets/Resources/Data/Textures/dion_sv_t/Materials/di_s_wall04b.mat"),
        (5, "di_s_wall04", "Assets/Resources/Data/Textures/dion_sv_t/Materials/di_s_wall04.mat"),
        (6, "di_wall05", "Assets/Resources/Data/Textures/dion_sv_t/Materials/di_wall05.mat"),
        (7, "di_s_wood02", "Assets/Resources/Data/Textures/dion_sv_t/Materials/di_s_wood02.mat"),
        (8, "di_s_woodbar", "Assets/Resources/Data/Textures/dion_sv_t/Materials/di_s_woodbar.mat"),
        (9, "di_roofseco", "Assets/Resources/Data/Textures/dion_sv_t/Materials/di_roofseco.mat"),
        (10, "di_s_roof06", "Assets/Resources/Data/Textures/dion_sv_t/Materials/di_s_roof06.mat"),
        (11, "di_s_wood", "Assets/Resources/Data/Textures/dion_sv_t/Materials/di_s_wood.mat"),
        (12, "di_s_nwoodbar2", "Assets/Resources/Data/Textures/dion_sv_t/Materials/di_s_nwoodbar2.mat"),
        (13, "di_s_wood03", "Assets/Resources/Data/Textures/dion_sv_t/Materials/di_s_wood03.mat"),
        (14, "di_s_roof03", "Assets/Resources/Data/Textures/dion_sv_t/Materials/di_s_roof03.mat"),
        (15, "di_s_roofn_1", "Assets/Resources/Data/Textures/dion_sv_t/Materials/di_s_roofn_1.mat"),
        (16, "di_s_wall06b", "Assets/Resources/Data/Textures/dion_sv_t/Materials/di_s_wall06b.mat"),
        (17, "di_door04", "Assets/Resources/Data/Textures/dion_sv_t/Materials/di_door04.mat"),
        (18, "di_floor", "Assets/Resources/Data/Textures/dion_sv_t/Materials/di_floor.mat"),
        (19, "di_s_wall09", "Assets/Resources/Data/Textures/dion_sv_t/Materials/di_s_wall09.mat"),
    };

    [Test]
    public void Floran_20_23_converted_terrain_passes_validator()
    {
        L2ConvertedTerrainValidator.Result r = L2ConvertedTerrainValidator.Validate(TileId);
        Assert.IsTrue(r.prefabFound, TileId + " terrain prefab");
        Assert.IsEmpty(r.errors, TileId + " converted terrain: " + string.Join(" | ", r.errors));
        Assert.AreEqual(7, r.sourceOverlayCount, TileId + " overlay count");
        Assert.AreEqual(r.sourceOverlayCount, r.enabledOverlayCount, TileId + " enabled overlays");
    }

    [Test]
    public void Floran_20_23_terrain_prefab_binds_mat_and_base_layer()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TileFolder + "/" + TileId + ".prefab");
        Assert.IsNotNull(prefab, TileFolder + "/" + TileId + ".prefab");
        var mr = prefab.GetComponent<MeshRenderer>();
        Assert.IsNotNull(mr?.sharedMaterial, "terrain MeshRenderer.material");
        Assert.AreEqual(L2TerrainLayerStack.BaseShaderName, mr.sharedMaterial.shader.name);
        Assert.IsNotNull(mr.sharedMaterial.GetTexture("_Layer_0"), "_Layer_0 base diffuse");
        var layers = mr.sharedMaterial.GetTexture("_Layers") as Texture2DArray;
        var splats = mr.sharedMaterial.GetTexture("_Splatmaps") as Texture2DArray;
        Assert.IsNotNull(layers, "_Layers Texture2DArray");
        Assert.IsNotNull(splats, "_Splatmaps Texture2DArray");
        Assert.AreEqual(7, layers.depth, "_Layers depth");
        Assert.AreEqual(layers.depth, splats.depth, "_Splatmaps depth");
    }

    [Test]
    public void Floran_20_23_unity_terrain_layers_have_diffuse_textures()
    {
        string unityRoot = TileFolder + "/UnityTerrain";
        foreach (string guid in AssetDatabase.FindAssets("t:TerrainLayer", new[] { unityRoot }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            Assert.IsNotNull(layer, path);
            Assert.IsNotNull(layer.diffuseTexture, path + " diffuseTexture is null");
        }
    }

    [Test]
    public void Dion_SV_S_maps_to_dion_sv_t_texture_package()
    {
        Assert.AreEqual(
            "dion_sv_t",
            L2StaticMeshMaterialRole.TexturePackageForMeshPackage("Dion_SV_S"));
    }

    [Test]
    public void Ambiguous_di_wall05_resolves_with_mesh_package_hint()
    {
        Material m = L2StaticMeshCommittedMatBinding.LoadCommittedMaterial("di_wall05", "Dion_SV_S");
        Assert.IsNotNull(m, "di_wall05 committed mat");
        StringAssert.StartsWith(
            "Assets/Resources/Data/Textures/dion_sv_t/Materials/",
            AssetDatabase.GetAssetPath(m));
    }

    [Test]
    public void StaticMeshActor121_DS_H06_slots_bind_dion_sv_t_materials()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TileFolder + "/StaticMeshes.prefab");
        Assert.IsNotNull(prefab, TileFolder + "/StaticMeshes.prefab");

        int found = 0;
        foreach (var mr in prefab.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!string.Equals(mr.gameObject.name, "StaticMeshActor121", StringComparison.Ordinal))
                continue;
            found++;
            var mats = mr.sharedMaterials;
            Assert.AreEqual(20, mats.Length, "DS_H06 material slot count");
            foreach (var (slot, _, committedPath) in DsH06Slots)
            {
                Material slotMat = mats[slot];
                Assert.IsNotNull(slotMat, "slot " + slot);
                string path = AssetDatabase.GetAssetPath(slotMat).Replace('\\', '/');
                StringAssert.StartsWith("Assets/Resources/Data/Textures/dion_sv_t/Materials/", path,
                    "slot " + slot + " must use dion_sv_t committed material");
                Assert.AreEqual(committedPath, path, "slot " + slot);
                Assert.AreEqual(StaticMeshShader, slotMat.shader.name, path);
                Texture baseMap = slotMat.GetTexture("_BaseMap");
                Assert.IsNotNull(baseMap, path + " _BaseMap");
            }
        }

        Assert.Greater(found, 0, "StaticMeshActor121 missing from " + TileFolder + "/StaticMeshes.prefab");
    }
}