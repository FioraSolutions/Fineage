using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Refs #3544: Dion_NV_H02 wooden trim (<c>di_wood</c> / <c>di_wood02</c>) must bind
/// <c>dion_northvillage_t</c> StaticMeshModulate2X materials, not URP Lit forks or <c>dion_v_tx</c> albedo.
/// </summary>
public sealed class Issue3544DionNvWoodTrimEditModeTests
{
    const string Package = "dion_northvillage_t";
    const string MeshFolder = "Dion_NorthVillage_S";
    const string MeshRef = "Dion_NorthVillage_S.Dion_NV_H02";
    const string StaticMeshShader = "L2/World/StaticMeshModulate2X";
    const string StaticMeshMod2xGuid = "6461d5134e88a394a853599c274eba57";
    static readonly (string Stem, string AlbedoPngGuid)[] WoodAlbedo =
    {
        ("di_wood", "72a3991ca4e5d422ca4a6bd093799ecc"),
        ("di_wood02", "6d763d8a311fd41eda4b64c31e1724c1"),
        ("di_wood01c", "54641e03474b34679b646783791d7f47"),
    };

    static readonly Regex ShaderGuidRe = new Regex(
        @"m_Shader:\s*\{fileID:\s*\d+,\s*guid:\s*([0-9a-f]{32})",
        RegexOptions.Compiled);
    static readonly Regex AlbedoGuidRe = new Regex(
        @"- _BaseMap:\s*\n\s*m_Texture:\s*\{fileID:\s*\d+,\s*guid:\s*([0-9a-f]{32})",
        RegexOptions.Multiline | RegexOptions.Compiled);

    [Test]
    public void Mesh_ref_maps_to_dion_northvillage_t_texture_package()
    {
        Assert.IsTrue(
            L2StaticMeshMaterialRole.TryGetTexturePackageForMeshRef(MeshRef, out string texPkg));
        Assert.AreEqual(Package, texPkg);
    }

    [Test]
    public void Di_wood_resolves_to_dion_northvillage_t_with_nv_mesh_hint()
    {
        Assert.IsTrue(
            L2StaticMeshCommittedMatBinding.TryResolveWorldTexturePackage(
                "di_wood",
                Package,
                out string propsPackage));
        Assert.AreEqual(Package, propsPackage);
        Assert.IsTrue(
            L2StaticMeshMaterialRole.TryGetCommittedMatAssetPath(propsPackage, "di_wood", out string matPath));
        StringAssert.StartsWith(
            "Assets/Resources/Data/Textures/dion_northvillage_t/Materials/di_wood.mat",
            matPath);
    }

    [Test]
    public void Di_wood_resolves_to_dion_v_tx_with_village_tex_package_hint()
    {
        const string dionVTx = "dion_v_tx";
        Assert.IsTrue(
            L2StaticMeshCommittedMatBinding.TryResolveWorldTexturePackage(
                "di_wood",
                dionVTx,
                out string propsPackage));
        Assert.AreEqual(dionVTx, propsPackage);
        Assert.IsTrue(
            L2StaticMeshMaterialRole.TryGetCommittedMatAssetPath(propsPackage, "di_wood", out string matPath));
        StringAssert.StartsWith("Assets/Resources/Data/Textures/dion_v_tx/Materials/di_wood.mat", matPath);
    }

    [Test]
    public void Ambiguous_di_wood_without_package_hint_logs_error()
    {
        LogAssert.Expect(
            LogType.Error,
            "[StaticMesh] ambiguous world material di_wood: short name exists in multiple texture packages"
            + "; pass meshRef texture package hint (e.g. Dion_NorthVillage_S → dion_northvillage_t).");
        Assert.IsFalse(
            L2StaticMeshCommittedMatBinding.TryResolveWorldTexturePackage("di_wood", null, out _));
        Assert.IsTrue(L2StaticMeshMaterialRole.IsAmbiguousPackageShortName("di_wood"));
    }

    [Test]
    public void Urp_lit_placeholder_uses_asset_path_only_not_custom_material_names()
    {
        string forkPath = "Assets/Resources/Data/StaticMeshes/Dion_V_SX/Materials/di_wood.mat";
        Material fork = AssetDatabase.LoadAssetAtPath<Material>(forkPath);
        Assert.IsNotNull(fork);
        Assert.IsTrue(L2StaticMeshCommittedMatBinding.IsUrpLitImporterPlaceholder(fork));
        Assert.IsTrue(L2StaticMeshCommittedMatBinding.IsStaticMeshesPackageUrpLitFork(fork));

        string committedPath = $"Assets/Resources/Data/Textures/{Package}/Materials/di_wood.mat";
        Material committed = AssetDatabase.LoadAssetAtPath<Material>(committedPath);
        Assert.IsNotNull(committed);
        Assert.IsFalse(L2StaticMeshCommittedMatBinding.IsUrpLitImporterPlaceholder(committed));

        string syncedFork = $"Assets/Resources/Data/StaticMeshes/{MeshFolder}/Materials/di_wood02.mat";
        Material mod2xFork = AssetDatabase.LoadAssetAtPath<Material>(syncedFork);
        Assert.IsNotNull(mod2xFork);
        Assert.IsFalse(L2StaticMeshCommittedMatBinding.IsUrpLitImporterPlaceholder(mod2xFork));
    }

    [Test]
    public void Di_wood_fork_meta_guid_is_new_on_branch()
    {
        string metaPath = $"Assets/Resources/Data/StaticMeshes/{MeshFolder}/Materials/di_wood.mat.meta";
        Assert.IsTrue(File.Exists(Path.Combine(Application.dataPath, "..", metaPath)));
        string yaml = File.ReadAllText(Path.Combine(Application.dataPath, "..", metaPath));
        StringAssert.Contains("guid: c80f06ed07b6403eb5169b152da532a6", yaml);
        string assetsRoot = Path.Combine(Application.dataPath);
        int duplicateGuidMetaCount = 0;
        foreach (string hit in Directory.GetFiles(assetsRoot, "*.meta", SearchOption.AllDirectories))
        {
            string rel = hit.Replace('\\', '/');
            if (rel.EndsWith("/" + metaPath.Replace("Assets/", ""), StringComparison.Ordinal))
                continue;
            if (File.ReadAllText(hit).Contains("c80f06ed07b6403eb5169b152da532a6"))
                duplicateGuidMetaCount++;
        }
        Assert.AreEqual(0, duplicateGuidMetaCount, "di_wood.mat.meta GUID must not be reused on another asset");
    }

    [Test]
    public void North_village_committed_and_fork_wood_materials_use_modulate2x_and_nv_albedo()
    {
        foreach (var (stem, albedoGuid) in WoodAlbedo)
        {
            string committed = $"Assets/Resources/Data/Textures/{Package}/Materials/{stem}.mat";
            string fork = $"Assets/Resources/Data/StaticMeshes/{MeshFolder}/Materials/{stem}.mat";
            Assert.IsTrue(File.Exists(Path.Combine(Application.dataPath, "..", committed)), committed);
            Assert.IsTrue(File.Exists(Path.Combine(Application.dataPath, "..", fork)), fork);
            AssertWoodMaterialYaml(committed, stem, albedoGuid);
            AssertWoodMaterialYaml(fork, stem + " fork", albedoGuid);
        }
    }

    [Test]
    public void Runtime_rebuild_upgrades_dion_v_sx_di_wood_fork_for_Dion_NV_mesh_ref()
    {
        string wrongForkPath = "Assets/Resources/Data/StaticMeshes/Dion_V_SX/Materials/di_wood.mat";
        Material wrongFork = AssetDatabase.LoadAssetAtPath<Material>(wrongForkPath);
        Assert.IsNotNull(wrongFork, wrongForkPath);
        Assert.AreEqual("Universal Render Pipeline/Lit", wrongFork.shader.name);

        var go = new GameObject("dion_nv_h02_wood_test");
        var collision = go.AddComponent<L2InterludeStaticMeshActorCollision>();
        collision.meshRef = MeshRef;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterials = new[] { wrongFork };

        var host = new GameObject("ue2_material_runtime_host");
        host.AddComponent<L2Ue2MaterialRuntime>();
        try
        {
            L2Ue2MaterialRuntime.RebuildHierarchyAll(go);
            Material upgraded = mr.sharedMaterials[0];
            Assert.IsNotNull(upgraded);
            Assert.AreEqual(StaticMeshShader, upgraded.shader.name);
            Texture albedo = upgraded.GetTexture("_BaseMap");
            Assert.IsNotNull(albedo);
            Assert.AreEqual("di_wood", albedo.name);
            string albedoPath = AssetDatabase.GetAssetPath(albedo).Replace('\\', '/');
            StringAssert.Contains("dion_northvillage_t", albedoPath);
        }
        finally
        {
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(host);
        }
    }

    static void AssertWoodMaterialYaml(string assetPath, string label, string expectedAlbedoGuid)
    {
        string text = File.ReadAllText(Path.Combine(Application.dataPath, "..", assetPath));
        Match sm = ShaderGuidRe.Match(text);
        Assert.IsTrue(sm.Success, label + ": shader guid");
        Assert.AreEqual(StaticMeshMod2xGuid, sm.Groups[1].Value, label);
        Match am = AlbedoGuidRe.Match(text);
        Assert.IsTrue(am.Success, label + ": _BaseMap guid");
        Assert.AreEqual(expectedAlbedoGuid, am.Groups[1].Value, label + " albedo");
    }
}