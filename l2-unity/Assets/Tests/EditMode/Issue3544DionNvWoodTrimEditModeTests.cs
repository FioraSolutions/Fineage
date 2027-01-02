using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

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
    const string ForkMaterialsRoot = "Assets/Resources/Data/StaticMeshes/Dion_NorthVillage_S/Materials";
    const string CommittedMaterialsRoot = "Assets/Resources/Data/Textures/dion_northvillage_t/Materials";

    static readonly Regex ShaderGuidRe = new Regex(
        @"m_Shader:\s*\{fileID:\s*\d+,\s*guid:\s*([0-9a-f]{32})",
        RegexOptions.Compiled);
    static readonly Regex AlbedoGuidRe = new Regex(
        @"- _BaseMap:\s*\n\s*m_Texture:\s*\{fileID:\s*\d+,\s*guid:\s*([0-9a-f]{32})",
        RegexOptions.Multiline | RegexOptions.Compiled);
    static readonly Regex AlphaClipRe = new Regex(@"- _AlphaClip:\s*(\d+)", RegexOptions.Compiled);
    static readonly Regex CullRe = new Regex(@"- _Cull:\s*(\d+)", RegexOptions.Compiled);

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
    public void Ambiguous_di_wood_without_package_hint_logs_error_after_resolution_fails()
    {
        Assert.IsFalse(
            L2StaticMeshCommittedMatBinding.TryResolveWorldTexturePackage("di_wood", null, out _));
        Assert.IsTrue(L2StaticMeshMaterialRole.IsAmbiguousPackageShortName("di_wood"));
        LogAssert.Expect(
            LogType.Error,
            "[StaticMesh] ambiguous world material di_wood: short name exists in multiple texture packages"
            + "; pass meshRef texture package hint (e.g. Dion_NorthVillage_S → dion_northvillage_t).");
        L2StaticMeshCommittedMatBinding.LogAmbiguousWorldTexturePackageIfUnresolved("di_wood", null);
    }

    [Test]
    public void Urp_lit_placeholder_uses_asset_path_only_not_custom_material_names()
    {
        string forkPath = "Assets/Resources/Data/StaticMeshes/Dion_V_SX/Materials/di_wood.mat";
        Material fork = AssetDatabase.LoadAssetAtPath<Material>(forkPath);
        Assert.IsNotNull(fork);
        Assert.IsTrue(L2StaticMeshCommittedMatBinding.IsUrpLitImporterPlaceholder(fork));
        Assert.IsTrue(L2StaticMeshCommittedMatBinding.IsStaticMeshesPackageUrpLitFork(fork));

        string committedPath = $"{CommittedMaterialsRoot}/di_wood.mat";
        Material committed = AssetDatabase.LoadAssetAtPath<Material>(committedPath);
        Assert.IsNotNull(committed);
        Assert.IsFalse(L2StaticMeshCommittedMatBinding.IsUrpLitImporterPlaceholder(committed));

        string syncedFork = $"{ForkMaterialsRoot}/di_wood02.mat";
        Material mod2xFork = AssetDatabase.LoadAssetAtPath<Material>(syncedFork);
        Assert.IsNotNull(mod2xFork);
        Assert.IsFalse(L2StaticMeshCommittedMatBinding.IsUrpLitImporterPlaceholder(mod2xFork));
    }

    [Test]
    public void All_dion_north_village_static_mesh_forks_match_committed_materials()
    {
        string[] forkGuids = AssetDatabase.FindAssets("t:Material", new[] { ForkMaterialsRoot });
        Assert.GreaterOrEqual(forkGuids.Length, 64, "expected full Dion_NorthVillage_S Materials sync");
        Array.Sort(forkGuids, (a, b) => string.CompareOrdinal(
            AssetDatabase.GUIDToAssetPath(a),
            AssetDatabase.GUIDToAssetPath(b)));

        foreach (string guid in forkGuids)
        {
            string forkPath = AssetDatabase.GUIDToAssetPath(guid).Replace('\\', '/');
            string stem = Path.GetFileNameWithoutExtension(forkPath);
            string committedPath = $"{CommittedMaterialsRoot}/{stem}.mat";
            Assert.IsTrue(
                File.Exists(Path.Combine(Application.dataPath, "..", committedPath)),
                "missing committed material for fork " + stem + ": " + committedPath);

            MaterialBindingSnapshot committed = ReadMaterialBindingSnapshot(committedPath);
            MaterialBindingSnapshot fork = ReadMaterialBindingSnapshot(forkPath);
            Assert.AreEqual(committed.ShaderGuid, fork.ShaderGuid, stem + " shader guid");
            Assert.AreEqual(committed.BaseMapGuid, fork.BaseMapGuid, stem + " _BaseMap guid");
            Assert.AreEqual(committed.AlphaClip, fork.AlphaClip, stem + " _AlphaClip");
            Assert.AreEqual(committed.Cull, fork.Cull, stem + " _Cull");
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

    readonly struct MaterialBindingSnapshot
    {
        public readonly string ShaderGuid;
        public readonly string BaseMapGuid;
        public readonly string AlphaClip;
        public readonly string Cull;

        public MaterialBindingSnapshot(string shaderGuid, string baseMapGuid, string alphaClip, string cull)
        {
            ShaderGuid = shaderGuid;
            BaseMapGuid = baseMapGuid;
            AlphaClip = alphaClip;
            Cull = cull;
        }
    }

    static MaterialBindingSnapshot ReadMaterialBindingSnapshot(string assetPath)
    {
        string text = File.ReadAllText(Path.Combine(Application.dataPath, "..", assetPath));
        Match sm = ShaderGuidRe.Match(text);
        Assert.IsTrue(sm.Success, assetPath + ": shader guid");
        Match am = AlbedoGuidRe.Match(text);
        Assert.IsTrue(am.Success, assetPath + ": _BaseMap guid");
        Match ac = AlphaClipRe.Match(text);
        Assert.IsTrue(ac.Success, assetPath + ": _AlphaClip");
        Match cu = CullRe.Match(text);
        Assert.IsTrue(cu.Success, assetPath + ": _Cull");
        return new MaterialBindingSnapshot(
            sm.Groups[1].Value,
            am.Groups[1].Value,
            ac.Groups[1].Value,
            cu.Groups[1].Value);
    }
}