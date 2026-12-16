using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2354: interior StaticMesh shader materials must not keep URP SpeedTree8 from Shnok/2.
/// </summary>
public sealed class L2StaticMeshMaterialShaderRoleEditModeTests
{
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
        string tsv = Path.Combine(Application.streamingAssetsPath, L2StaticMeshMaterialRole.IndexRelative);
        Assert.IsTrue(File.Exists(tsv), tsv);
        var failures = new List<string>();
        int checkedCount = 0;
        foreach (string line in File.ReadAllLines(tsv))
        {
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("package\t", StringComparison.Ordinal))
                continue;
            string[] cells = line.Split('\t');
            if (cells.Length != 3)
                continue;
            string role = cells[2];
            if (role != L2StaticMeshMaterialRole.RoleStaticMesh && role != L2StaticMeshMaterialRole.RoleTreeLeaf)
                continue;
            string expectedShader = role == L2StaticMeshMaterialRole.RoleTreeLeaf
                ? TreeLeafShaderName
                : StaticMeshShaderName;
            string pkg = cells[0];
            string materialName = cells[1];
            string matPath = ResolveMaterialAssetPath(pkg, materialName);
            if (matPath == null || !File.Exists(matPath))
                continue;
            string propsPath = ShaderPropsPathExact(pkg, materialName);
            if (propsPath == null)
            {
                try
                {
                    if (!L2MaterialBuilder.TryResolveShaderPropsForMaterial(matPath, out propsPath))
                        continue;
                }
                catch (InvalidDataException)
                {
                    continue;
                }
            }
            if (!L2TwoSidedMaterials.TryGetPackageChainProps(pkg, materialName, out IReadOnlyDictionary<string, string> props))
                continue;
            L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(materialName, props);
            if (eval.Errors.Count > 0)
                continue;
            checkedCount++;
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
        Assert.Greater(checkedCount, 100, "sanity: expected many evaluate-ok role rows with committed .mat");
        if (failures.Count > 0)
            Assert.Fail("role/shader mismatches:\n" + string.Join("\n", failures.GetRange(0, Math.Min(20, failures.Count)))
                + (failures.Count > 20 ? "\n... and " + (failures.Count - 20) + " more" : ""));
    }

    static string ShaderPropsPathExact(string package, string materialName)
    {
        string[] roots =
        {
            "Assets/Resources/Data/Textures",
            "Assets/Resources/Data/SysTextures",
        };
        for (int r = 0; r < roots.Length; r++)
        {
            foreach (string dir in Directory.GetDirectories(roots[r]))
            {
                if (!string.Equals(Path.GetFileName(dir), package, StringComparison.OrdinalIgnoreCase))
                    continue;
                string shaderDir = dir.Replace('\\', '/') + "/Shader";
                if (!Directory.Exists(shaderDir))
                    return null;
                string exact = shaderDir + "/" + materialName + ".props.txt";
                if (File.Exists(exact))
                    return exact;
                foreach (string f in Directory.GetFiles(shaderDir, "*.props.txt"))
                {
                    string stem = Path.GetFileNameWithoutExtension(f).Replace(".props", "");
                    if (string.Equals(stem, materialName, StringComparison.OrdinalIgnoreCase))
                        return f.Replace('\\', '/');
                }
            }
        }
        return null;
    }

    static string ResolveMaterialAssetPath(string package, string materialName)
    {
        string[] roots =
        {
            "Assets/Resources/Data/Textures",
            "Assets/Resources/Data/SysTextures",
        };
        for (int r = 0; r < roots.Length; r++)
        {
            string texRoot = roots[r];
            if (!Directory.Exists(texRoot))
                continue;
            foreach (string dir in Directory.GetDirectories(texRoot))
            {
                if (!string.Equals(Path.GetFileName(dir), package, StringComparison.OrdinalIgnoreCase))
                    continue;
                string matPath = dir.Replace('\\', '/') + "/Materials/" + materialName + ".mat";
                if (File.Exists(matPath))
                    return matPath;
                foreach (string f in Directory.GetFiles(dir + "/Materials", "*.mat"))
                {
                    if (string.Equals(Path.GetFileNameWithoutExtension(f), materialName, StringComparison.OrdinalIgnoreCase))
                        return f.Replace('\\', '/');
                }
            }
        }
        return null;
    }
}