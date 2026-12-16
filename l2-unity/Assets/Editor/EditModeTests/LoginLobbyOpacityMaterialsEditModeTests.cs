using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Login lobby foliage (<see cref="LoginForestPresenter"/>) uses committed <c>.mat</c> caches of
/// <see cref="L2Ue2MaterialApply"/>. Opacity-bearing UE2 Shaders (fern leaf cards, grass) must
/// land on <see cref="L2Ue2MaterialApply.TreeLeafShaderName"/> with SrcAlpha/InvSrcAlpha when the
/// evaluator says so — not URP Lit One/Zero or <c>L2/World/StaticMeshModulate2X</c> cutout-only.
/// Refresh stale assets with <c>L2/World/Trees/Rebake login opacity materials from UE2 props</c>.
/// </summary>
public sealed class LoginLobbyOpacityMaterialsEditModeTests
{
    const string Grass05PropsRel = "Resources/Data/Textures/field_deco_T/Shader/grass05_1.props.txt";

    [Test]
    public void Login_indecotree_leaf_and_grass_shader_materials_alpha_blend_on_commit()
    {
        AssertLoginOpacityMaterialCommitted("Primitive_INDecotree_02_1");
        AssertGrass05CommittedMaterialMatchesRetailShaderProps();
    }

    /// <summary>
    /// Retail dump <c>field_deco_T/grass05_1</c> (interlude-ref exports.part03.tsv): Shader with
    /// Opacity = Diffuse, AlphaTest, AlphaRef 10, OB_Normal — see <see cref="Grass05PropsRel"/>.
    /// UE2 Opacity on OB_Normal is alpha-blended (UDN Shader Opacity; <c>L2Ue2MaterialChain.ApplyBlend</c>
    /// :929-931). AlphaTest is a separate GREATER AlphaRef pass (D3D9), not a substitute for blend;
    /// cutout-only One/Zero without blend was the login bug (#2104).
    /// </summary>
    [Test]
    public void Grass05_1_retail_shader_props_use_alpha_blend_with_alpha_test_cutoff()
    {
        string propsPath = Path.Combine(Application.dataPath, Grass05PropsRel);
        Assert.IsTrue(File.Exists(propsPath), "retail props missing at " + propsPath);
        string body = File.ReadAllText(propsPath);
        const string id = "grass05_1 props";
        Assert.IsTrue(Regex.IsMatch(body, @"^Opacity = Texture'Grass\.grass05'", RegexOptions.Multiline), id + " Opacity slot");
        Assert.IsTrue(Regex.IsMatch(body, @"^AlphaTest = true", RegexOptions.Multiline), id + " AlphaTest");
        Assert.IsTrue(Regex.IsMatch(body, @"^AlphaRef = 10", RegexOptions.Multiline), id + " AlphaRef");
        Assert.IsTrue(Regex.IsMatch(body, @"^OutputBlending = OB_Normal", RegexOptions.Multiline), id + " OB_Normal");

        var props = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "grass05_1", body },
        };
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("grass05_1", props);
        string evalId = "grass05_1 (" + propsPath + ")";
        Assert.AreEqual(0, eval.Errors.Count, evalId);
        Assert.IsTrue(eval.AlphaTest, evalId);
        Assert.IsTrue(eval.HasAlphaRef, evalId);
        Assert.AreEqual(10, eval.AlphaRef, evalId);
        Assert.AreEqual(5, eval.SrcBlend, evalId + " SrcAlpha");
        Assert.AreEqual(10, eval.DstBlend, evalId + " OneMinusSrcAlpha");
        Assert.IsTrue(L2Ue2MaterialApply.IsBlended(eval), evalId);
        Assert.AreEqual((int)UnityEngine.Rendering.RenderQueue.Transparent, L2Ue2MaterialApply.RenderQueueFor(eval), evalId);
    }

    [Test]
    public void Every_login_package_opacity_shader_material_matches_apply()
    {
        int checkedMaterials = 0;
        foreach (string root in L2FoliageMaterialRebake.LoginTextureMaterialRoots)
        {
            if (!AssetDatabase.IsValidFolder(root))
                throw new InvalidOperationException("login material root missing: " + root);
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { root }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var source = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (source == null)
                    throw new InvalidOperationException("material asset missing at " + path);
                if (!L2TwoSidedMaterials.TryGetChainProps(source, out string name, out IReadOnlyDictionary<string, string> props))
                    continue;
                L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(name, props);
                if (string.IsNullOrEmpty(eval.OpacityTexture))
                    continue;

                string id = "material " + name + " (" + path + ")";
                if (eval.Errors.Count > 0)
                {
                    Assert.Fail(id + " props evaluation failed: " + string.Join("; ", eval.Errors));
                }
                var instance = new Material(source);
                try
                {
                    L2Ue2ChainMaterialBind.ApplyEvaluated(instance, eval, 0f, ResolveChainTexture, id, waterUvFromMesh: true);
                    if (!L2Ue2MaterialApply.IsLeafShader(instance.shader))
                        continue;

                    Assert.IsTrue(L2Ue2MaterialApply.IsBlended(eval),
                        id + ": login Opacity on OB_Normal must evaluate to alpha blend");
                    Assert.AreEqual(5f, instance.GetFloat("_SrcBlend"), 1e-5f, id);
                    Assert.AreEqual(10f, instance.GetFloat("_DstBlend"), 1e-5f, id);
                    Assert.AreEqual(instance.GetFloat("_SrcBlend"), source.GetFloat("_SrcBlend"), 1e-5f,
                        id + ": committed _SrcBlend differs; rebake login opacity materials");
                    Assert.AreEqual(instance.GetFloat("_DstBlend"), source.GetFloat("_DstBlend"), 1e-5f,
                        id + ": committed _DstBlend differs; rebake login opacity materials");
                    Assert.AreEqual(L2Ue2MaterialApply.RenderQueueFor(eval), source.renderQueue,
                        id + ": committed queue differs from Apply");
                    Assert.AreEqual(L2Ue2MaterialApply.RenderTypeFor(eval), source.GetTag("RenderType", false),
                        id + ": committed RenderType differs from Apply");
                    checkedMaterials++;
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(instance);
                }
            }
        }

        Assert.Greater(checkedMaterials, 0,
            "expected at least one login leaf Opacity shader material to match Apply");
        Assert.Greater(checkedMaterials, 5,
            "expected several Opacity shader materials under login vista roots");
    }

    static Texture ResolveChainTexture(string reference)
    {
        if (string.IsNullOrEmpty(reference))
            return null;
        string leaf = L2Ue2MaterialChain.ShortName(reference);
        if (string.IsNullOrEmpty(leaf))
            return null;
        foreach (string guid in AssetDatabase.FindAssets(leaf + " t:Texture2D", new[] { "Assets/Resources/Data" }))
        {
            string texPath = AssetDatabase.GUIDToAssetPath(guid);
            var texture = AssetDatabase.LoadAssetAtPath<Texture>(texPath);
            if (texture != null)
                return texture;
        }
        return null;
    }

    static void AssertGrass05CommittedMaterialMatchesRetailShaderProps()
    {
        Material source = null;
        string path = null;
        foreach (string guid in AssetDatabase.FindAssets("grass05_1 t:Material", new[] { "Assets/Resources/Data" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m != null && m.name == "grass05_1")
            {
                source = m;
                path = p;
                break;
            }
        }

        Assert.IsNotNull(source, "missing committed material grass05_1");
        Assert.IsTrue(L2TwoSidedMaterials.TryGetChainProps(source, out string name, out IReadOnlyDictionary<string, string> props),
            "grass05_1 has no UE2 props");
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(name, props);
        string id = "material grass05_1 (" + path + ")";
        Assert.AreEqual(0, eval.Errors.Count, id);
        Assert.IsTrue(L2Ue2MaterialApply.IsBlended(eval), id);
        Assert.IsTrue(L2Ue2MaterialApply.IsLeafShader(source.shader),
            id + ": committed shader must be " + L2Ue2MaterialApply.TreeLeafShaderName);
        Assert.AreEqual(5f, source.GetFloat("_SrcBlend"), 1e-5f, id);
        Assert.AreEqual(10f, source.GetFloat("_DstBlend"), 1e-5f, id);
        Assert.AreEqual(10f / 255f, source.GetFloat("_Cutoff"), 1e-5f,
            id + ": AlphaRef 10 from " + Grass05PropsRel);
    }

    static void AssertLoginOpacityMaterialCommitted(string materialName)
    {
        Material source = null;
        string path = null;
        foreach (string guid in AssetDatabase.FindAssets(materialName + " t:Material", new[] { "Assets/Resources/Data" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m != null && m.name == materialName)
            {
                source = m;
                path = p;
                break;
            }
        }

        Assert.IsNotNull(source, "missing committed material " + materialName);
        Assert.IsTrue(L2TwoSidedMaterials.TryGetChainProps(source, out string name, out IReadOnlyDictionary<string, string> props),
            materialName + " has no UE2 props");
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(name, props);
        string id = "material " + materialName + " (" + path + ")";
        Assert.AreEqual(0, eval.Errors.Count, id);
        Assert.IsFalse(string.IsNullOrEmpty(eval.OpacityTexture), id);
        Assert.IsTrue(L2Ue2MaterialApply.IsBlended(eval), id + " must alpha-blend Opacity on OB_Normal");

        var instance = new Material(source);
        try
        {
            L2Ue2ChainMaterialBind.ApplyEvaluated(instance, eval, 0f, ResolveChainTexture, id, waterUvFromMesh: false);
            Assert.IsTrue(L2Ue2MaterialApply.IsLeafShader(source.shader),
                id + ": committed shader must be " + L2Ue2MaterialApply.TreeLeafShaderName);
            Assert.AreEqual(5f, source.GetFloat("_SrcBlend"), 1e-5f, id);
            Assert.AreEqual(10f, source.GetFloat("_DstBlend"), 1e-5f, id);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(instance);
        }
    }
}