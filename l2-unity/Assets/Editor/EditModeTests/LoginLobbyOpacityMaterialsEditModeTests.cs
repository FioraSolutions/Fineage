using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Login lobby foliage (<see cref="LoginForestPresenter"/>) uses committed <c>.mat</c> caches of
/// <see cref="L2Ue2MaterialApply"/>. Opacity-bearing UE2 Shaders (fern leaf cards, grass) must
/// land on <see cref="L2Ue2MaterialApply.TreeLeafShaderName"/> with SrcAlpha/InvSrcAlpha when the
/// evaluator says so — not URP Lit One/Zero or <c>L2/World/StaticMeshModulate2X</c> cutout-only.
/// Refresh stale assets with <c>L2/World/Trees/Rebake login opacity materials from UE2 props</c>.
/// </summary>
public sealed class LoginLobbyOpacityMaterialsEditModeTests
{
    static readonly string[] LoginTextureMaterialRoots =
    {
        "Assets/Resources/Data/Textures/L2_Lobby_T/Materials",
        "Assets/Resources/Data/Textures/Primitive_FieldOBJ_T/Materials",
        "Assets/Resources/Data/Textures/field_deco_T/Materials",
        "Assets/Resources/Data/Textures/field_deco_S/Materials",
        "Assets/Resources/Data/Textures/oren_tree_t/Materials",
        "Assets/Resources/Data/Textures/speaking_tree_t/Materials",
        "Assets/Resources/Data/Textures/V_Obj_T/Materials",
        "Assets/Resources/Data/Textures/dion_tree_t/Materials",
        "Assets/Resources/Data/Textures/FX_E_T/Materials",
        "Assets/Resources/Data/Textures/lobby_terrain_t/Materials",
        "Assets/Resources/Data/StaticMeshes/Primitive_FieldOBJ_S/Materials",
        "Assets/Resources/Data/StaticMeshes/field_deco_S/Materials",
        "Assets/Resources/Data/StaticMeshes/L2_Lobby/Materials",
    };

    [Test]
    public void Login_indecotree_leaf_and_grass_shader_materials_alpha_blend_on_commit()
    {
        AssertLoginOpacityMaterialCommitted("Primitive_INDecotree_02_1");
        AssertLoginOpacityMaterialCommitted("grass05_1");
    }

    [Test]
    public void Every_login_package_opacity_shader_material_matches_apply()
    {
        int checkedMaterials = 0;
        bool previousIgnore = LogAssert.ignoreFailingMessages;
        LogAssert.ignoreFailingMessages = true;
        try
        {
        foreach (string root in LoginTextureMaterialRoots)
        {
            if (!AssetDatabase.IsValidFolder(root))
                continue;
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { root }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var source = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (source == null)
                    continue;
                if (!L2TwoSidedMaterials.TryGetChainProps(source, out string name, out IReadOnlyDictionary<string, string> props))
                    continue;
                L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(name, props);
                if (eval.Errors.Count > 0 || string.IsNullOrEmpty(eval.OpacityTexture))
                    continue;

                string id = "material " + name + " (" + path + ")";
                Assert.AreEqual(0, eval.Errors.Count, id);
                var instance = new Material(source);
                try
                {
                    L2Ue2MaterialApply.Apply(instance, eval, 0f, _ => null);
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
                    Object.DestroyImmediate(instance);
                }
            }
        }

        Assert.Greater(checkedMaterials, 5,
            "expected several Opacity shader materials under login vista texture roots");
        }
        finally
        {
            LogAssert.ignoreFailingMessages = previousIgnore;
        }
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
            L2Ue2MaterialApply.Apply(instance, eval, 0f, _ => null);
            Assert.IsTrue(L2Ue2MaterialApply.IsLeafShader(source.shader),
                id + ": committed shader must be " + L2Ue2MaterialApply.TreeLeafShaderName);
            Assert.AreEqual(5f, source.GetFloat("_SrcBlend"), 1e-5f, id);
            Assert.AreEqual(10f, source.GetFloat("_DstBlend"), 1e-5f, id);
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }
}