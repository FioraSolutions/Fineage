using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Refs #2727: Dion_NV_CH church spire finial cross-planes (di_deco04_2sm / di_deco06_2sm) must use
/// OB_Masked StaticMeshModulate2X with diffuse albedo when retail PNGs are imported.
/// </summary>
public sealed class DionChurchSpireFinial2727EditModeTests
{
    const string Map2022StaticMeshesPrefab = "Assets/Resources/Data/Maps/20_22/StaticMeshes.prefab";
    const string ChurchActorName = "StaticMeshActor1445";
    const string ChurchMeshRef = "Dion_NorthVillage_S.Dion_NV_CH";
    const string StaticMeshShader = "L2/World/StaticMeshModulate2X";
    const string StaticMeshMod2xGuid = "6461d5134e88a394a853599c274eba57";
    const string Package = "dion_northvillage_t";

    static readonly (int Slot, string ShaderStem, string DiffuseStem)[] FinialSlots =
    {
        (10, "di_deco04_2sm", "di_deco04"),
        (16, "di_deco06_2sm", "di_deco06"),
    };

    static readonly Regex ShaderGuidRe = new Regex(
        @"m_Shader:\s*\{fileID:\s*\d+,\s*guid:\s*([0-9a-f]{32})",
        RegexOptions.Compiled);
    static readonly Regex AlphaClipRe = new Regex(
        @"^\s*-\s*_AlphaClip:\s*([0-9.eE+-]+)",
        RegexOptions.Multiline | RegexOptions.Compiled);
    static readonly Regex CutoffRe = new Regex(
        @"^\s*-\s*_Cutoff:\s*([0-9.eE+-]+)",
        RegexOptions.Multiline | RegexOptions.Compiled);

    [Test]
    public void Finial_shader_props_are_OB_Masked_with_diffuse_stems()
    {
        foreach (var (_, shaderStem, diffuseStem) in FinialSlots)
        {
            IReadOnlyDictionary<string, string> props =
                L2TwoSidedMaterials.RequirePackageChainProps(Package, shaderStem);
            L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(Package, shaderStem, props);
            Assert.AreEqual(0, eval.Errors.Count, shaderStem + ": " + string.Join("; ", eval.Errors));
            Assert.AreEqual("OB_Masked", eval.OutputBlending, shaderStem);
            Assert.IsTrue(eval.AlphaTest, shaderStem + " AlphaTest");
            Assert.AreEqual(127, eval.AlphaRef, shaderStem + " AlphaRef");
            Assert.AreEqual(diffuseStem, L2Ue2MaterialChain.ShortName(eval.DiffuseTexture), shaderStem);
        }
    }

    [Test]
    public void Committed_finial_materials_use_alpha_cutout_shader_contract()
    {
        foreach (var (_, shaderStem, diffuseStem) in FinialSlots)
        {
            string committed =
                "Assets/Resources/Data/Textures/dion_northvillage_t/Materials/" + shaderStem + ".mat";
            string fork =
                "Assets/Resources/Data/StaticMeshes/Dion_NorthVillage_S/Materials/" + shaderStem + ".mat";
            AssertCutoutMaterial(committed, shaderStem);
            AssertCutoutMaterial(fork, shaderStem + " fork");

            string pngPath = Path.Combine(
                Application.dataPath,
                "Resources/Data/Textures/dion_northvillage_t/" + diffuseStem + ".png");
            if (!File.Exists(pngPath))
                continue;

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(committed);
            Assert.IsNotNull(mat, committed);
            Texture albedo = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : null;
            if (albedo == null && mat.HasProperty("_MainTex"))
                albedo = mat.GetTexture("_MainTex");
            Assert.IsNotNull(albedo, committed + " must bind " + diffuseStem + " after PNG import");
            Assert.AreEqual(diffuseStem, albedo.name);
            Assert.AreEqual(StaticMeshShader, mat.shader.name, committed);
        }
    }

    [Test]
    public void Map20_22_church_actor_finial_slots_reference_cutout_materials()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Map2022StaticMeshesPrefab);
        Assert.IsNotNull(prefab, Map2022StaticMeshesPrefab);
        int found = 0;
        foreach (MeshRenderer mr in prefab.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!string.Equals(mr.gameObject.name, ChurchActorName, StringComparison.Ordinal))
                continue;
            var collision = mr.GetComponent<L2InterludeStaticMeshActorCollision>();
            Assert.IsNotNull(collision, ChurchActorName + " L2InterludeStaticMeshActorCollision");
            Assert.AreEqual(ChurchMeshRef, collision.meshRef);
            found++;
            Material[] slots = mr.sharedMaterials;
            Assert.GreaterOrEqual(slots.Length, 18, ChurchActorName + " material slot count");
            foreach (var (slot, shaderStem, _) in FinialSlots)
            {
                Material m = slots[slot];
                Assert.IsNotNull(m, ChurchActorName + " slot " + slot);
                Assert.AreEqual(shaderStem, m.name, "slot " + slot);
                string path = AssetDatabase.GetAssetPath(m).Replace('\\', '/');
                Assert.IsTrue(
                    path.Contains("/Dion_NorthVillage_S/Materials/", StringComparison.Ordinal)
                        || path.Contains("/dion_northvillage_t/Materials/", StringComparison.Ordinal),
                    path);
                AssertCutoutMaterialYaml(path, shaderStem);
            }
        }

        Assert.AreEqual(1, found, "expected exactly one " + ChurchActorName + " in " + Map2022StaticMeshesPrefab);
    }

    static void AssertCutoutMaterial(string assetPath, string label)
    {
        string full = Path.Combine(Application.dataPath, "..", assetPath).Replace('\\', '/');
        Assert.IsTrue(File.Exists(full), "missing " + assetPath);
        AssertCutoutMaterialYaml(assetPath, label);
    }

    static void AssertCutoutMaterialYaml(string assetPath, string label)
    {
        string text = File.ReadAllText(Path.Combine(Application.dataPath, "..", assetPath));
        Match sm = ShaderGuidRe.Match(text);
        Assert.IsTrue(sm.Success, label + ": shader guid");
        Assert.AreEqual(
            StaticMeshMod2xGuid,
            sm.Groups[1].Value,
            label + " must use StaticMeshModulate2X after rebake");

        Match cm = AlphaClipRe.Match(text);
        Assert.IsTrue(cm.Success, label + ": _AlphaClip");
        Assert.GreaterOrEqual(
            float.Parse(cm.Groups[1].Value, CultureInfo.InvariantCulture),
            0.5f,
            label + " _AlphaClip");

        Match km = CutoffRe.Match(text);
        Assert.IsTrue(km.Success, label + ": _Cutoff");
        Assert.GreaterOrEqual(
            float.Parse(km.Groups[1].Value, CultureInfo.InvariantCulture),
            0.4f,
            label + " _Cutoff");

        StringAssert.Contains("RenderType: TransparentCutout", text);
        StringAssert.Contains("- _ALPHATEST_ON", text);
    }
}