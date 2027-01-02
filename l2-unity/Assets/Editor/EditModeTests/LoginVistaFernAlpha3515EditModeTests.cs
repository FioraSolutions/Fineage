using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Refs #3515: login forest ferns (dion_grass011 → dion_grass013_1, Aden_gardengrass006_1) must
/// use TreeLeafModulate2X with UE2 Opacity alpha blend, not URP Lit One/Zero cardboard quads.
/// </summary>
public sealed class LoginVistaFernAlpha3515EditModeTests
{
    const string TreeLeafShader = "L2/World/TreeLeafModulate2X";
    const string UrpLitShader = "Universal Render Pipeline/Lit";
    const string DionGrass013Props = "Assets/Resources/Data/Textures/field_deco_T/Shader/dion_grass013_1.props.txt";
    const string DionGrass013Canonical =
        "Assets/Resources/Data/Textures/field_deco_T/Materials/dion_grass013_1.mat";
    const string DionGrass013UrpFork =
        "Assets/Resources/Data/StaticMeshes/field_deco_S/Materials/dion_grass013_1.mat";
    const string LobbyStaticMeshesPrefab = "Assets/Resources/Data/Maps/l2_lobby/StaticMeshes.prefab";

    [Test]
    public void Dion_grass013_1_opacity_blend_eval_even_with_alpha_test()
    {
        Assert.IsTrue(File.Exists(DionGrass013Props), DionGrass013Props);
        const string shaderObjectName = "dion_grass013_1";
        var props = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase)
        {
            { shaderObjectName, File.ReadAllText(DionGrass013Props) },
        };
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(shaderObjectName, props);
        Assert.AreEqual(0, eval.Errors.Count, string.Join("; ", eval.Errors));
        Assert.IsFalse(string.IsNullOrEmpty(eval.OpacityTexture));
        Assert.IsTrue(eval.AlphaTest, "retail AlphaTest with Opacity still blends per ApplyBlend");
        Assert.AreEqual(5, eval.SrcBlend);
        Assert.AreEqual(10, eval.DstBlend);
        Assert.AreEqual((int)UnityEngine.Rendering.RenderQueue.Transparent, L2Ue2MaterialApply.RenderQueueFor(eval));
    }

    [Test]
    public void Canonical_dion_grass013_1_uses_TreeLeaf_not_UrpLit()
    {
        Material canonical = AssetDatabase.LoadAssetAtPath<Material>(DionGrass013Canonical);
        Assert.IsNotNull(canonical);
        Assert.AreEqual(TreeLeafShader, canonical.shader.name);
        Assert.AreEqual(5f, canonical.GetFloat("_SrcBlend"), 1e-5f);
        Assert.AreEqual(10f, canonical.GetFloat("_DstBlend"), 1e-5f);
        Material fork = AssetDatabase.LoadAssetAtPath<Material>(DionGrass013UrpFork);
        Assert.IsNotNull(fork);
        Assert.AreEqual(UrpLitShader, fork.shader.name);
        Assert.IsTrue(L2StaticMeshCommittedMatBinding.IsStaticMeshesPackageUrpLitFork(fork));
    }

    [Test]
    public void Runtime_upgrade_loads_canonical_mat_for_UrpLit_fork_before_apply()
    {
        L2StaticMeshMaterialRole.ReloadForEditor();
        Material fork = AssetDatabase.LoadAssetAtPath<Material>(DionGrass013UrpFork);
        Material canonical = AssetDatabase.LoadAssetAtPath<Material>(DionGrass013Canonical);
        Assert.IsNotNull(fork);
        Assert.IsNotNull(canonical);
        Assert.IsTrue(L2StaticMeshCommittedMatBinding.TryLoadCommittedWorldMaterial(
            "field_deco_T", "dion_grass013_1", out Material loaded));
        Assert.AreSame(canonical, loaded);
    }

    [Test]
    public void UrpLit_fork_upgrades_to_TreeLeaf_blend_via_runtime_hierarchy_rebuild()
    {
        var fork = AssetDatabase.LoadAssetAtPath<Material>(DionGrass013UrpFork);
        Assert.IsNotNull(fork);
        const string propsPath = "Assets/Resources/Data/Textures/field_deco_T/Shader/dion_grass013_1.props.txt";
        var props = new Dictionary<string, string>
        {
            { "dion_grass013_1", File.ReadAllText(propsPath) },
        };
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("dion_grass013_1", props);
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        var host = new GameObject("Ue2MaterialRuntimeHost");
        var runtime = host.AddComponent<L2Ue2MaterialRuntime>();
        try
        {
            var mr = quad.GetComponent<MeshRenderer>();
            mr.sharedMaterial = fork;
            runtime.RebuildHierarchy(quad);
            Material applied = mr.sharedMaterial;
            Assert.IsNotNull(applied);
            Assert.AreEqual(TreeLeafShader, applied.shader.name);
            Assert.AreEqual(5f, applied.GetFloat("_SrcBlend"), 1e-5f);
            Assert.AreEqual(10f, applied.GetFloat("_DstBlend"), 1e-5f);
            Assert.AreEqual(eval.AlphaRef / 255f, applied.GetFloat("_Cutoff"), 1e-5f);
        }
        finally
        {
            Object.DestroyImmediate(quad);
            Object.DestroyImmediate(host);
        }
    }

    [Test]
    public void Lobby_StaticMeshes_prefab_dion_grass_slots_bind_canonical_TreeLeaf_mat()
    {
        string prefabText = File.ReadAllText(LobbyStaticMeshesPrefab);
        string canonicalGuid = AssetDatabase.AssetPathToGUID(DionGrass013Canonical);
        string forkGuid = AssetDatabase.AssetPathToGUID(DionGrass013UrpFork);
        Assert.IsFalse(string.IsNullOrEmpty(canonicalGuid));
        Assert.IsFalse(string.IsNullOrEmpty(forkGuid));
        int canonicalRefs = CountGuid(prefabText, canonicalGuid);
        Assert.GreaterOrEqual(canonicalRefs, 6,
            "login dion_grass011 actors must reference canonical dion_grass013_1 mat, not the FBX URP Lit fork");
        Assert.AreEqual(0, CountGuid(prefabText, forkGuid),
            "StaticMeshes.prefab must not reference StaticMeshes/field_deco_S/Materials/dion_grass013_1 URP fork");
    }

    static int CountGuid(string text, string guid) =>
        text.Split(new[] { guid }, System.StringSplitOptions.None).Length - 1;
}