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
    const string TreeBarkShaderName = "L2/World/TreeModulate2X";
    const string WoodPlankShaderName = "L2/World/WoodPlankModulate2X";
    const string TreeLeafShaderName = "L2/World/TreeLeafModulate2X";
    const string TextureIndexRelative = "Data/Meta/Materials/ue2-texture-index.tsv";

    static HashSet<string> _textureIndexKeys;

    static readonly string[] KnownSpeedTreeRemainingMatPaths =
    {
        "Assets/Resources/Data/SysTextures/LineageMonstersTex/Materials/werewolf_t01.mat",
        "Assets/Resources/Data/SysTextures/LineageNpcsTex/Materials/e_teleporter_FHuman_m00_t00_b00.mat",
        "Assets/Resources/Data/SysTextures/LineageNpcsTex/Materials/e_teleporter_FHuman_m00_t00_b01.mat",
        "Assets/Resources/Data/SysTextures/LineageNpcsTex/Materials/e_teleporter_FHuman_m00_t00_f.mat",
        "Assets/Resources/Data/Textures/FX_E_T/Materials/ssq_line.mat",
        "Assets/Resources/Data/Textures/Field_Deco_Artifact_t/Materials/Gr_decograss.mat",
        "Assets/Resources/Data/Textures/Field_Deco_Artifact_t/Materials/fdeco_wa_inorparer02.mat",
        "Assets/Resources/Data/Textures/Field_Deco_Artifact_t/Materials/fdeco_wagonflag.mat",
        "Assets/Resources/Data/Textures/Field_Deco_Artifact_t/Materials/fdeco_wp02.mat",
        "Assets/Resources/Data/Textures/Field_Deco_Artifact_t/Materials/fdecowa_inparer.mat",
        "Assets/Resources/Data/Textures/Field_Deco_Artifact_t/Materials/fdecowagon_tent08.mat",
        "Assets/Resources/Data/Textures/V_Obj_T/Materials/O_deco_L.mat",
        "Assets/Resources/Data/Textures/castle_kent_t/Materials/GL_CA_king10-3.mat",
        "Assets/Resources/Data/Textures/castle_kent_t/Materials/GL_CA_king10.mat",
        "Assets/Resources/Data/Textures/castle_kent_t/Materials/GL_CA_king101.mat",
        "Assets/Resources/Data/Textures/castle_kent_t/Materials/GL_CA_shield_004.mat",
        "Assets/Resources/Data/Textures/castle_kent_t/Materials/GL_CA_shield_005.mat",
        "Assets/Resources/Data/Textures/castle_kent_t/Materials/GL_CAield_004_m.mat",
        "Assets/Resources/Data/Textures/castle_kent_t/Materials/GL_CAield_005_m.mat",
        "Assets/Resources/Data/Textures/dion_partisan_t/Materials/D_PT_wood002.mat",
        "Assets/Resources/Data/Textures/dion_partisan_t/Materials/D_pt_roofdeco001.mat",
        "Assets/Resources/Data/Textures/dion_partisan_t/Materials/pati_blood2.mat",
        "Assets/Resources/Data/Textures/dion_partisan_t/Materials/pati_flag.mat",
        "Assets/Resources/Data/Textures/dion_partisan_t/Materials/pati_flag001.mat",
        "Assets/Resources/Data/Textures/dion_partisan_t/Materials/pati_flag_main.mat",
        "Assets/Resources/Data/Textures/dion_partisan_t/Materials/pati_tent1_1.mat",
        "Assets/Resources/Data/Textures/dion_partisan_t/Materials/pati_tent1_3.mat",
        "Assets/Resources/Data/Textures/dion_partisan_t/Materials/pati_tent3.mat",
        "Assets/Resources/Data/Textures/dion_partisan_t/Materials/pati_tent4.mat",
        "Assets/Resources/Data/Textures/dion_partisan_t/Materials/pati_tent_1.mat",
        "Assets/Resources/Data/Textures/dion_partisan_t/Materials/pati_tentpotfire.mat",
        "Assets/Resources/Data/Textures/dion_partisan_t/Materials/pt_tent_12.mat",
        "Assets/Resources/Data/Textures/field_deco_landmark_t/Materials/Fdeco_adeco01.mat",
        "Assets/Resources/Data/Textures/field_deco_landmark_t/Materials/Fdeco_astring.mat",
        "Assets/Resources/Data/Textures/field_deco_landmark_t/Materials/Fdeco_wsign.mat",
        "Assets/Resources/Data/Textures/giran_hardin_t/Materials/hardin_c01ader.mat",
        "Assets/Resources/Data/Textures/giran_hardin_t/Materials/hardin_tttader.mat",
        "Assets/Resources/Data/Textures/hunter_village_t/Materials/Ht_vi_net.mat",
        "Assets/Resources/Data/Textures/hunter_village_t/Materials/Ht_vi_rope.mat",
        "Assets/Resources/Data/Textures/interior_a_t/Materials/interior_A_drnoensield1.mat",
        "Assets/Resources/Data/Textures/interior_aa_t/Materials/z_candle02.mat",
        "Assets/Resources/Data/Textures/interior_aa_t/Materials/z_table02.mat",
        "Assets/Resources/Data/Textures/interior_b_orc_t/Materials/interior_b_orcield01_a_op.mat",
        "Assets/Resources/Data/Textures/interior_b_orc_t/Materials/interior_b_orcield02_a_op.mat",
        "Assets/Resources/Data/Textures/interior_b_orc_t/Materials/interior_b_orcield03_a_op.mat",
        "Assets/Resources/Data/Textures/interior_b_orc_t/Materials/interior_b_orcield04_a_op.mat",
        "Assets/Resources/Data/Textures/l2_ship_l01_t/Materials/oc_liner_L1_t004ader.mat",
        "Assets/Resources/Data/Textures/l2_ship_l01_t/Materials/oc_liner_L1_t005ader.mat",
        "Assets/Resources/Data/Textures/l2_ship_l01_t/Materials/oc_liner_L1_t006.mat",
        "Assets/Resources/Data/Textures/l2_ship_l01_t/Materials/oc_liner_L1_t008.mat",
        "Assets/Resources/Data/Textures/l2_ship_l01_t/Materials/oc_liner_L1_t009ader.mat",
        "Assets/Resources/Data/Textures/l2_ship_l01_t/Materials/oc_liner_L1_t023ader.mat",
        "Assets/Resources/Data/Textures/l2_ship_l01_t/Materials/oc_liner_L1_t027ader.mat",
        "Assets/Resources/Data/Textures/l2_ship_l01_t/Materials/oc_liner_L1_t030ader.mat",
        "Assets/Resources/Data/Textures/oren_delf_altar_t/Materials/ded_altar_021ader.mat",
        "Assets/Resources/Data/Textures/oren_delf_altar_t/Materials/ded_altar_022ader.mat",
        "Assets/Resources/Data/Textures/oren_delf_altar_t/Materials/ded_altar_t020ader.mat",
        "Assets/Resources/Data/Textures/oren_delf_altar_t/Materials/ded_altar_t023ader.mat",
        "Assets/Resources/Data/Textures/oren_dev_t/Materials/De_Statue004ader.mat",
        "Assets/Resources/Data/Textures/oren_hev_t/Materials/efl_vi_022ader.mat",
        "Assets/Resources/Data/Textures/oren_hev_t/Materials/elf_vi_025ader.mat",
        "Assets/Resources/Data/Textures/oren_hev_t/Materials/elf_vi_026ader.mat",
        "Assets/Resources/Data/Textures/oren_hev_t/Materials/elf_vi_034ader.mat",
        "Assets/Resources/Data/Textures/rhion_orc_dungeon_t/Materials/Orc_Dgn_light001ader.mat",
        "Assets/Resources/Data/Textures/rion_orc_village_t/Materials/Rion_orc_chainader.mat",
        "Assets/Resources/Data/Textures/rion_orc_village_t/Materials/Rion_skin2ader.mat",
        "Assets/Resources/Data/Textures/rion_orc_village_t/Materials/Rion_skin_3ader.mat",
        "Assets/Resources/Data/Textures/rion_orc_village_t/Materials/Rion_skin_4ader.mat",
        "Assets/Resources/Data/Textures/rion_orc_village_t/Materials/Rion_skin_5ader.mat",
        "Assets/Resources/Data/Textures/rion_orc_village_t/Materials/Rion_skin_6ader.mat",
        "Assets/Resources/Data/Textures/rion_orc_village_t/Materials/Rion_skin_7ader.mat",
        "Assets/Resources/Data/Textures/rion_orc_village_t/Materials/Rion_skin_8ader.mat",
        "Assets/Resources/Data/Textures/rion_orc_village_t/Materials/Rion_skinader.mat",
        "Assets/Resources/Data/Textures/rion_orc_village_t/Materials/rion_alpha01ader.mat",
        "Assets/Resources/Data/Textures/rion_orc_village_t/Materials/rion_alpha02ader.mat",
        "Assets/Resources/Data/Textures/rion_orc_village_t/Materials/rion_alpha03ader.mat",
        "Assets/Resources/Data/Textures/rion_orc_village_t/Materials/rion_alpha04ader.mat",
        "Assets/Resources/Data/Textures/rion_orc_village_t/Materials/rion_alpha05ader.mat",
        "Assets/Resources/Data/Textures/rion_orc_village_t/Materials/rion_alpha06ader.mat",
        "Assets/Resources/Data/Textures/rion_orc_village_t/Materials/rion_alpha07ader.mat",
        "Assets/Resources/Data/Textures/rion_orc_village_t/Materials/rion_alpha08ader.mat",
        "Assets/Resources/Data/Textures/rion_orc_village_t/Materials/rion_alpha09ader.mat",
        "Assets/Resources/Data/Textures/rion_orc_village_t/Materials/rion_alpha10ader.mat",
        "Assets/Resources/Data/Textures/rion_orc_village_t/Materials/rion_alpha14ader.mat",
        "Assets/Resources/Data/Textures/rion_orc_village_t/Materials/rion_orc_deco.mat",
        "Assets/Resources/Data/Textures/rion_orc_village_t/Materials/rion_wood02.mat",
        "Assets/Resources/Data/Textures/rion_orc_village_t/Materials/rion_wood06ader.mat",
        "Assets/Resources/Data/Textures/rune_village_01_t/Materials/rune_sapling.mat",
        "Assets/Resources/Data/Textures/schtgart_dwarf_startpoint_t/Materials/DW_fcrank_rail.mat",
    };

    const string GiranStatueSpmMat =
        "Assets/Resources/Data/Textures/Statues_t/Materials/Giran_CH_statue_deco01_a_spm.mat";

    [Test]
    public void Giran_statue_deco_spm_committed_mat_uses_static_mesh_shader_not_speedtree()
    {
        Assert.IsTrue(File.Exists(GiranStatueSpmMat), GiranStatueSpmMat + " missing");
        Material material = AssetDatabase.LoadAssetAtPath<Material>(GiranStatueSpmMat);
        Assert.IsNotNull(material);
        Assert.IsNotNull(material.shader);
        Assert.AreEqual(L2Ue2MaterialChain.ChainShaderName, material.shader.name);
        Assert.IsTrue(material.HasProperty("_Cull"));
    }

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
    public void Committed_mat_index_rows_match_props_index_shader_package()
    {
        L2TwoSidedMaterials.EnsureLoaded();
        string committedTsv = Path.Combine(Application.streamingAssetsPath, L2StaticMeshMaterialRole.CommittedMatIndexRelative);
        Assert.IsTrue(File.Exists(committedTsv), committedTsv);
        var failures = new List<string>();
        foreach (string line in File.ReadAllLines(committedTsv))
        {
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("package\t", StringComparison.Ordinal))
                continue;
            string[] cells = line.Split('\t');
            if (cells.Length != 3)
                Assert.Fail("unparseable committed-mat row: " + line);
            string pkg = cells[0];
            string shaderName = cells[1];
            string matPath = cells[2].Replace('\\', '/');
            try
            {
                L2TwoSidedMaterials.RequireShaderPropsAssetPath(pkg, shaderName);
            }
            catch (System.Exception ex)
            {
                if (HasTextureIndexRow(pkg, shaderName))
                    continue;
                failures.Add(matPath + ": " + ex.Message);
                continue;
            }
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                failures.Add(matPath + " missing Material asset");
                continue;
            }
            string stem = Path.GetFileNameWithoutExtension(matPath);
            if (!string.Equals(stem, shaderName, StringComparison.OrdinalIgnoreCase))
                failures.Add(matPath + " asset stem '" + stem + "' != shader '" + shaderName + "'");
        }
        if (failures.Count > 0)
            Assert.Fail(string.Join("\n", failures));
    }

    [Test]
    public void Role_index_committed_mats_match_role_shader_when_evaluate_ok()
    {
        L2StaticMeshMaterialRole.ReloadForEditor();
        L2TwoSidedMaterials.EnsureLoaded();
        string committedTsv = Path.Combine(Application.streamingAssetsPath, L2StaticMeshMaterialRole.CommittedMatIndexRelative);
        Assert.IsTrue(File.Exists(committedTsv), committedTsv);

        var failures = new List<string>();
        var knownSpeedTree = new HashSet<string>(KnownSpeedTreeRemainingMatPaths, StringComparer.OrdinalIgnoreCase);
        bool prevIgnoreLogs = LogAssert.ignoreFailingMessages;
        LogAssert.ignoreFailingMessages = true;
        try
        {
            foreach (string line in File.ReadAllLines(committedTsv))
            {
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("package\t", StringComparison.Ordinal))
                    continue;
                string[] cells = line.Split('\t');
                if (cells.Length != 3)
                    Assert.Fail("unparseable committed-mat row: " + line);

                string pkg = cells[0];
                string materialName = cells[1];
                string matPath = cells[2].Replace('\\', '/');
                string role = L2StaticMeshMaterialRole.Require(pkg, materialName, matPath);
                if (role != L2StaticMeshMaterialRole.RoleStaticMesh && role != L2StaticMeshMaterialRole.RoleTreeLeaf
                    && role != L2StaticMeshMaterialRole.RoleDecoGrass
                    && role != L2StaticMeshMaterialRole.RoleFlameAdd
                    && role != L2StaticMeshMaterialRole.RoleFlameGlow)
                    Assert.Fail("committed row without world role: " + line);

                L2Ue2MaterialChain.Eval eval;
                if (L2TwoSidedMaterials.TryGetPackageChainProps(pkg, materialName, out IReadOnlyDictionary<string, string> chainProps))
                {
                    eval = L2Ue2MaterialChain.Evaluate(pkg, materialName, chainProps);
                    if (eval.Errors.Count > 0)
                    {
                        failures.Add(matPath + " evaluate: " + string.Join("; ", eval.Errors));
                        continue;
                    }
                }
                else if (HasTextureIndexRow(pkg, materialName))
                {
                    eval = L2Ue2MaterialChain.BareCommittedWorldTexture(pkg, materialName);
                }
                else
                {
                    failures.Add(matPath + ": no chain props and no ue2-texture-index row");
                    continue;
                }

                if (knownSpeedTree.Contains(matPath))
                    continue;

                string expectedShader = role == L2StaticMeshMaterialRole.RoleFlameAdd
                    ? L2StaticMeshMaterialRole.FlameAddShaderName
                    : L2Ue2MaterialChain.NeedsChainShader(eval)
                        ? L2Ue2MaterialChain.ChainShaderName
                        : role == L2StaticMeshMaterialRole.RoleTreeLeaf
                            ? TreeLeafShaderName
                            : role == L2StaticMeshMaterialRole.RoleDecoGrass
                                ? L2Ue2MaterialApply.GrassShaderName
                                : StaticMeshShaderName;

                Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null || mat.shader == null)
                {
                    failures.Add(matPath + " missing material or shader");
                    continue;
                }

                string sn = mat.shader.name;
                if (sn.IndexOf("SpeedTree", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    failures.Add(matPath + " shader '" + sn + "' is SpeedTree");
                    continue;
                }

                if (role == L2StaticMeshMaterialRole.RoleStaticMesh)
                {
                    if (sn == StaticMeshShaderName || sn == TreeBarkShaderName || sn == WoodPlankShaderName
                        || sn == L2Ue2MaterialChain.ChainShaderName)
                        continue;
                    failures.Add(matPath + " shader '" + sn + "' not in static_mesh Modulate2X family");
                    continue;
                }

                if (sn != expectedShader)
                    failures.Add(matPath + " shader '" + sn + "' expected '" + expectedShader + "'");
            }
        }
        finally
        {
            LogAssert.ignoreFailingMessages = prevIgnoreLogs;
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

    static void EnsureTextureIndexLoaded()
    {
        if (_textureIndexKeys != null)
            return;
        _textureIndexKeys = new HashSet<string>(StringComparer.Ordinal);
        string path = Path.Combine(Application.streamingAssetsPath, TextureIndexRelative);
        if (!File.Exists(path))
            throw new FileNotFoundException("ue2-texture-index missing", path);
        string[] lines = File.ReadAllLines(path);
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (string.IsNullOrEmpty(line) || (i == 0 && line.StartsWith("name\t", StringComparison.Ordinal)))
                continue;
            string[] cells = line.Split('\t');
            if (cells.Length < 2 || cells[0].Length == 0 || cells[1].Length == 0)
                throw new InvalidDataException(path + ":" + (i + 1) + " unparseable texture index row");
            string key = cells[1].ToLowerInvariant() + "\t" + cells[0].ToLowerInvariant();
            _textureIndexKeys.Add(key);
        }
    }

    static bool HasTextureIndexRow(string package, string materialName)
    {
        if (string.IsNullOrEmpty(package) || string.IsNullOrEmpty(materialName))
            return false;
        EnsureTextureIndexLoaded();
        string key = package.ToLowerInvariant() + "\t" + materialName.ToLowerInvariant();
        return _textureIndexKeys.Contains(key);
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
