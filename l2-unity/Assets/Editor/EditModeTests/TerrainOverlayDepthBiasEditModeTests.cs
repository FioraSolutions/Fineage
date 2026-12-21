#if UNITY_EDITOR
using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Regression for #2611: Talking Island shop threshold (SI_V_S.SI_SH02 / StaticMeshActor440)
/// disappearing and reappearing as the camera rotated.
///
/// L2TerrainLayerModulate2X redraws the exact same terrain mesh and transform as the opaque
/// base pass (L2TerrainSplatModulate2X). A negative slope-scaled depth bias (Offset -1, -1)
/// pulls terrain overlays 1-5 cm toward the camera at grazing angles, painting over low
/// StaticMesh thresholds and steps sitting millimetres above terrain across every map tile.
/// </summary>
public class TerrainOverlayDepthBiasEditModeTests
{
    const string OverlayShaderAssetPath = "Assets/Resources/Data/Shaders/World/L2TerrainLayerModulate2X.shader";
    const string BaseShaderAssetPath = "Assets/Resources/Data/Shaders/World/L2TerrainSplatModulate2X.shader";
    const string Tile1725StaticMeshesPath = "Assets/Resources/Data/Maps/17_25/StaticMeshes.prefab";

    [Test]
    public void TerrainLayerModulate2X_uses_zero_slope_scaled_depth_bias()
    {
        string overlayText = File.ReadAllText(OverlayShaderAssetPath);
        string baseText = File.ReadAllText(BaseShaderAssetPath);

        StringAssert.Contains("ZWrite Off", overlayText, "Terrain overlay pass must not write depth.");
        StringAssert.Contains(
            "GetVertexPositionInputs(IN.positionOS.xyz)",
            overlayText,
            "Overlay vertex pass must match base terrain clip-space transform.");
        StringAssert.Contains(
            "GetVertexPositionInputs(IN.positionOS.xyz)",
            baseText,
            "Base terrain vertex pass must share GetVertexPositionInputs transform.");

        Match offsetMatch = Regex.Match(
            overlayText,
            @"^\s*Offset\s+([+-]?\d+(?:\.\d+)?)\s*,\s*([+-]?\d+(?:\.\d+)?)\s*$",
            RegexOptions.Multiline);
        if (offsetMatch.Success)
        {
            float slopeFactor = float.Parse(offsetMatch.Groups[1].Value, CultureInfo.InvariantCulture);
            float unitBias = float.Parse(offsetMatch.Groups[2].Value, CultureInfo.InvariantCulture);

            Assert.AreEqual(
                0f,
                slopeFactor,
                1e-6f,
                "L2TerrainLayerModulate2X must keep slope-scaled depth bias at 0 so grazing camera angles do not pull terrain overlays over low StaticMesh thresholds (#2611).");
            Assert.That(
                unitBias,
                Is.InRange(-1f, 0f),
                "L2TerrainLayerModulate2X constant depth bias must stay within [-1, 0] ULPs.");
        }
    }

    [Test]
    public void TalkingIsland_shop_SI_SH02_threshold_mesh_bounds_and_materials_are_valid()
    {
        GameObject staticMeshesPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Tile1725StaticMeshesPath);
        Assert.IsNotNull(staticMeshesPrefab, "Missing " + Tile1725StaticMeshesPath);

        Transform actor440 = FindChildByName(staticMeshesPrefab.transform, "StaticMeshActor440");
        Assert.IsNotNull(actor440, "StaticMeshActor440 (SI_V_S.SI_SH02) missing from 17_25 StaticMeshes.prefab");

        MeshFilter filter = actor440.GetComponent<MeshFilter>();
        MeshRenderer renderer = actor440.GetComponent<MeshRenderer>();
        Assert.IsNotNull(filter, "StaticMeshActor440 missing MeshFilter");
        Assert.IsNotNull(renderer, "StaticMeshActor440 missing MeshRenderer");

        Mesh mesh = filter.sharedMesh;
        Assert.IsNotNull(mesh, "StaticMeshActor440 sharedMesh is null");
        Assert.Greater(mesh.vertexCount, 0, "SI_SH02 mesh has no vertices");
        Assert.Greater(mesh.bounds.size.x, 1f, "SI_SH02 bounds X unexpectedly collapsed");
        Assert.Greater(mesh.bounds.size.y, 1f, "SI_SH02 bounds Y unexpectedly collapsed");
        Assert.Greater(mesh.bounds.size.z, 1f, "SI_SH02 bounds Z unexpectedly collapsed");

        Material[] mats = renderer.sharedMaterials;
        Assert.AreEqual(mesh.subMeshCount, mats.Length, "StaticMeshActor440 material slot count must match subMeshCount");

        bool sawFloor = false;
        bool sawStair = false;
        bool sawWood = false;
        for (int i = 0; i < mats.Length; i++)
        {
            Material mat = mats[i];
            Assert.IsNotNull(mat, "StaticMeshActor440 material slot " + i + " is null");
            if (mat.name == "sp_v_floor" || mat.name == "sp_v_stair02" || mat.name == "sp_v_wood02")
            {
                if (mat.name == "sp_v_floor") sawFloor = true;
                if (mat.name == "sp_v_stair02") sawStair = true;
                if (mat.name == "sp_v_wood02") sawWood = true;

                Assert.AreEqual(1f, mat.GetFloat("_ZWrite"), 1e-4f, mat.name + " must write depth");
                Assert.AreEqual(0f, mat.GetFloat("_AlphaClip"), 1e-4f, mat.name + " must stay opaque");
                Assert.AreEqual(2f, mat.GetFloat("_Cull"), 1e-4f, mat.name + " must keep Cull Back");
            }
        }

        Assert.IsTrue(sawFloor, "Expected sp_v_floor threshold material on StaticMeshActor440");
        Assert.IsTrue(sawStair, "Expected sp_v_stair02 threshold material on StaticMeshActor440");
        Assert.IsTrue(sawWood, "Expected sp_v_wood02 threshold material on StaticMeshActor440");
    }

    static Transform FindChildByName(Transform root, string name)
    {
        if (root == null) return null;
        if (string.Equals(root.name, name, StringComparison.Ordinal)) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindChildByName(root.GetChild(i), name);
            if (found != null) return found;
        }
        return null;
    }
}
#endif
