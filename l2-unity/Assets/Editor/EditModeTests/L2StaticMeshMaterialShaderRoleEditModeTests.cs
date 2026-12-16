using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2354: interior StaticMesh shader materials must not keep URP SpeedTree8 from Shnok/2.
/// </summary>
public sealed class L2StaticMeshMaterialShaderRoleEditModeTests
{
    const string SpeedTreeGuid = "9920c1f1781549a46ba081a2a15a16ec";

    const string InteriorMat =
        "Assets/Resources/Data/Textures/interior_B_ch_t/Materials/z_ch01-2.mat";
    const string TreeLeafMat =
        "Assets/Resources/Data/Textures/gludio_tree_t/Materials/gludio_tree6_leaf_1.mat";
    const string InteriorProps =
        "Assets/Resources/Data/Textures/interior_B_ch_t/Shader/z_ch01-2.props.txt";
    const string TreeLeafProps =
        "Assets/Resources/Data/Textures/gludio_tree_t/Shader/gludio_tree6_leaf_1.props.txt";

    const string StaticMeshShaderName = "L2/World/StaticMeshModulate2X";
    const string TreeLeafShaderName = "L2/World/TreeLeafModulate2X";

    static readonly HashSet<string> KnownEvaluateSkipRoleKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "gludio_tree_t\tgenraltree1lc",
    };

    static readonly string[] KnownSpeedTreeRemainingMatPaths =
    {
        "Assets/Resources/Data/SysTextures/LineageMonstersTex/Materials/werewolf_t01.mat",
        "Assets/Resources/Data/SysTextures/LineageNpcsTex/Materials/e_teleporter_FHuman_m00_t00_b00.mat",
        "Assets/Resources/Data/SysTextures/LineageNpcsTex/Materials/e_teleporter_FHuman_m00_t00_b01.mat",
        "Assets/Resources/Data/SysTextures/LineageNpcsTex/Materials/e_teleporter_FHuman_m00_t00_f.mat",
        "Assets/Resources/Data/Textures/castle_kent_t/Materials/GL_CA_king10-3.mat",
        "Assets/Resources/Data/Textures/castle_kent_t/Materials/GL_CA_shield_004.mat",
        "Assets/Resources/Data/Textures/castle_kent_t/Materials/GL_CA_shield_005.mat",
        "Assets/Resources/Data/Textures/gludio_tree_t/Materials/genraltree1LC.mat",
        "Assets/Resources/Data/Textures/interior_a_t/Materials/interior_A_drnoensield1.mat",
        "Assets/Resources/Data/Textures/interior_b_orc_t/Materials/interior_b_orcield01_a_op.mat",
        "Assets/Resources/Data/Textures/interior_b_orc_t/Materials/interior_b_orcield02_a_op.mat",
        "Assets/Resources/Data/Textures/interior_b_orc_t/Materials/interior_b_orcield03_a_op.mat",
        "Assets/Resources/Data/Textures/interior_b_orc_t/Materials/interior_b_orcield04_a_op.mat",
        "Assets/Resources/Data/Textures/l2_ship_l01_t/Materials/oc_liner_L1_t006.mat",
        "Assets/Resources/Data/Textures/l2_ship_l01_t/Materials/oc_liner_L1_t008.mat",
        "Assets/Resources/Data/Textures/rion_orc_village_t/Materials/rion_wood02.mat",
        "Assets/Resources/Data/Textures/rune_village_01_t/Materials/rune_sapling.mat",
        "Assets/Resources/Data/Textures/schtgart_dwarf_startpoint_t/Materials/DW_fcrank_rail.mat",
        "Assets/Resources/Data/Textures/Statues_t/Materials/Giran_CH_statue_deco01_a_spm.mat",
        "Assets/Resources/Data/Textures/V_Obj_T/Materials/O_deco_L.mat",
    };

    [Test]
    public void Interior_committed_mat_uses_static_mesh_shader_not_speedtree()
    {
        Assert.IsTrue(File.Exists(InteriorMat), InteriorMat + " missing");
        Material material = AssetDatabase.LoadAssetAtPath<Material>(InteriorMat);
        Assert.IsNotNull(material);
        Assert.IsNotNull(material.shader);
        string sn = material.shader.name;
        Assert.AreEqual(StaticMeshShaderName, sn);
        Assert.IsFalse(sn.IndexOf("SpeedTree", System.StringComparison.OrdinalIgnoreCase) >= 0);
        Assert.IsTrue(material.HasProperty("_Cull"));
    }

    [Test]
    public void Tree_leaf_committed_mat_uses_tree_leaf_shader_not_speedtree()
    {
        Assert.IsTrue(File.Exists(TreeLeafMat), TreeLeafMat + " missing");
        Material material = AssetDatabase.LoadAssetAtPath<Material>(TreeLeafMat);
        Assert.IsNotNull(material);
        Assert.IsNotNull(material.shader);
        Assert.AreEqual(TreeLeafShaderName, material.shader.name);
        Assert.IsFalse(material.shader.name.IndexOf("SpeedTree", System.StringComparison.OrdinalIgnoreCase) >= 0);
    }

    [Test]
    public void Interior_masked_shader_material_uses_static_mesh_modulate2x()
    {
        Assert.IsTrue(File.Exists(InteriorProps), InteriorProps + " missing");
        Material material = L2MaterialBuilder.BuildMaterialFromShaderProps(InteriorProps);
        try
        {
            Assert.IsNotNull(material.shader);
            string sn = material.shader.name;
            Assert.AreEqual(StaticMeshShaderName, sn);
            Assert.IsFalse(sn.IndexOf("SpeedTree", System.StringComparison.OrdinalIgnoreCase) >= 0);
            Assert.IsTrue(material.HasProperty("_Cull"));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(material);
        }
    }

    [Test]
    public void Tree_leaf_role_apply_replaces_static_mesh_shader()
    {
        L2TwoSidedMaterials.EnsureLoaded();
        Shader staticMesh = Shader.Find(StaticMeshShaderName);
        Assert.IsNotNull(staticMesh, StaticMeshShaderName + " missing");
        IReadOnlyDictionary<string, string> chainProps =
            L2TwoSidedMaterials.RequirePackageChainProps("gludio_tree_t", "gludio_tree6_leaf_1");
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("gludio_tree6_leaf_1", chainProps);
        Assert.AreEqual(0, eval.Errors.Count, string.Join("; ", eval.Errors));
        var material = new Material(staticMesh);
        try
        {
            L2Ue2MaterialApply.Apply(material, eval, 0f, _ => null, "gludio_tree_t");
            Assert.AreEqual(TreeLeafShaderName, material.shader.name);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(material);
        }
    }

    [Test]
    public void Tree_leaf_shader_material_uses_tree_leaf_modulate2x()
    {
        Assert.IsTrue(File.Exists(TreeLeafProps), TreeLeafProps + " missing");
        Material material = L2MaterialBuilder.BuildMaterialFromShaderProps(TreeLeafProps);
        try
        {
            Assert.AreEqual(TreeLeafShaderName, material.shader.name);
            Assert.IsFalse(material.shader.name.IndexOf("SpeedTree", System.StringComparison.OrdinalIgnoreCase) >= 0);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(material);
        }
    }

    [Test]
    public void Role_index_committed_mats_match_role_shader_when_evaluate_ok()
    {
        L2StaticMeshMaterialRole.ReloadForEditor();
        L2TwoSidedMaterials.EnsureLoaded();
        string tsv = Path.Combine(Application.streamingAssetsPath, L2StaticMeshMaterialRole.IndexRelative);
        Assert.IsTrue(File.Exists(tsv), tsv);

        var failures = new List<string>();
        var evaluateSkipped = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var knownSpeedTree = new HashSet<string>(KnownSpeedTreeRemainingMatPaths, StringComparer.OrdinalIgnoreCase);
        bool prevIgnoreLogs = LogAssert.ignoreFailingMessages;
        LogAssert.ignoreFailingMessages = true;
        try
        {
            foreach (string line in File.ReadAllLines(tsv))
            {
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("package\t", StringComparison.Ordinal))
                    continue;
                string[] cells = line.Split('\t');
                if (cells.Length != 3)
                    Assert.Fail("unparseable role row: " + line);
                string role = cells[2];
                if (role != L2StaticMeshMaterialRole.RoleStaticMesh && role != L2StaticMeshMaterialRole.RoleTreeLeaf)
                    continue;

                string pkg = cells[0];
                string materialName = cells[1];
                string roleKey = pkg.ToLowerInvariant() + "\t" + materialName.ToLowerInvariant();

                string matPath = L2StaticMeshMaterialRole.RequireCommittedMatAssetPath(pkg, materialName);
                L2TwoSidedMaterials.RequireShaderPropsAssetPath(pkg, materialName);

                IReadOnlyDictionary<string, string> chainProps =
                    L2TwoSidedMaterials.RequirePackageChainProps(pkg, materialName);
                L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(materialName, chainProps);
                if (eval.Errors.Count > 0)
                {
                    evaluateSkipped.Add(roleKey);
                    continue;
                }

                if (knownSpeedTree.Contains(matPath))
                    continue;

                string expectedShader = L2Ue2MaterialChain.NeedsChainShader(eval)
                    ? L2Ue2MaterialChain.ChainShaderName
                    : role == L2StaticMeshMaterialRole.RoleTreeLeaf
                        ? TreeLeafShaderName
                        : StaticMeshShaderName;

                Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null || mat.shader == null)
                {
                    failures.Add(matPath + " missing material or shader");
                    continue;
                }

                string sn = mat.shader.name;
                if (sn.IndexOf("SpeedTree", StringComparison.OrdinalIgnoreCase) >= 0 || sn != expectedShader)
                    failures.Add(matPath + " shader '" + sn + "' expected '" + expectedShader + "'");
            }
        }
        finally
        {
            LogAssert.ignoreFailingMessages = prevIgnoreLogs;
        }

        if (!evaluateSkipped.SetEquals(KnownEvaluateSkipRoleKeys))
        {
            var extra = new List<string>();
            foreach (string k in evaluateSkipped)
                if (!KnownEvaluateSkipRoleKeys.Contains(k))
                    extra.Add(k);
            var missing = new List<string>();
            foreach (string k in KnownEvaluateSkipRoleKeys)
                if (!evaluateSkipped.Contains(k))
                    missing.Add(k);
            failures.Add("evaluate-skipped role keys mismatch: extra=[" + string.Join(", ", extra)
                + "] missing=[" + string.Join(", ", missing) + "]");
        }

        var speedTreeRemain = CollectSpeedTreeMatPathsUnderResourcesData();
        var knownRemain = new HashSet<string>(KnownSpeedTreeRemainingMatPaths, StringComparer.OrdinalIgnoreCase);
        if (!speedTreeRemain.SetEquals(knownRemain))
        {
            var extraM = new List<string>();
            foreach (string p in speedTreeRemain)
                if (!knownRemain.Contains(p))
                    extraM.Add(p);
            var missingM = new List<string>();
            foreach (string p in knownRemain)
                if (!speedTreeRemain.Contains(p))
                    missingM.Add(p);
            failures.Add("SpeedTree remainder mismatch: extra=[" + string.Join(", ", extraM)
                + "] missing=[" + string.Join(", ", missingM) + "]");
        }

        if (failures.Count > 0)
            Assert.Fail(string.Join("\n", failures));
    }

    static HashSet<string> CollectSpeedTreeMatPathsUnderResourcesData()
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string root = "Assets/Resources/Data";
        string[] guids = AssetDatabase.FindAssets("t:Material", new[] { root });
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null || mat.shader == null)
                continue;
            string shaderPath = AssetDatabase.GetAssetPath(mat.shader);
            string guid = AssetDatabase.AssetPathToGUID(shaderPath);
            if (guid == SpeedTreeGuid || mat.shader.name.IndexOf("SpeedTree", StringComparison.OrdinalIgnoreCase) >= 0)
                result.Add(path.Replace('\\', '/'));
        }
        return result;
    }
}