using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>#3119 — Elven Village oren_hev_t deck shaders derive opaque/two-sided/blend from UE2 props, not a name list.</summary>
public sealed class ElvenBridgeDeckMaterials3119EditModeTests
{
    const string ElfVi0002Mat =
        "Assets/Resources/Data/Textures/oren_hev_t/Materials/elf_vi_0002.mat";
    const string ElfVi027Mat =
        "Assets/Resources/Data/Textures/oren_hev_t/Materials/elf_vi_027.mat";
    const string PropsRelative = "Data/Textures/oren_hev_t/Shader";

    [Test]
    public void Ue2ShaderProps_elf_vi_0002_opacity_on_ob_normal_is_alpha_blended_not_cutout()
    {
        var props = LoadPackageProps("elf_vi_0002");
        L2Ue2ShaderProps.PropsInfo info = L2Ue2ShaderProps.Analyze("elf_vi_0002", props);
        Assert.AreEqual(L2Ue2ShaderProps.RenderMode.AlphaBlended, info.mode);
        Assert.IsTrue(info.twoSided);
        Assert.IsFalse(info.alphaTest);
    }

    [Test]
    public void Committed_elf_vi_0002_is_world_shader_not_speedtree_and_two_sided()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(ElfVi0002Mat);
        Assert.IsNotNull(mat);
        Assert.IsNotNull(mat.shader);
        StringAssert.DoesNotContain("SpeedTree", mat.shader.name);
        Assert.That(
            mat.shader.name,
            Is.EqualTo("Universal Render Pipeline/Lit").Or.EqualTo("L2/World/StaticMeshModulate2X"));
        Assert.AreEqual(L2TwoSidedMaterials.CullOff, mat.GetFloat("_Cull"), 0.01f);
    }

    [Test]
    public void Committed_elf_vi_027_is_two_sided_urp_lit()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(ElfVi027Mat);
        Assert.IsNotNull(mat);
        Assert.AreEqual(L2TwoSidedMaterials.CullOff, mat.GetFloat("_Cull"), 0.01f);
    }

    static Dictionary<string, string> LoadPackageProps(string materialName)
    {
        string path = Path.Combine(Application.dataPath, "Resources", PropsRelative, materialName + ".props.txt");
        Assert.IsTrue(File.Exists(path), path);
        var map = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase)
        {
            { materialName, path },
        };
        foreach (string file in Directory.GetFiles(Path.GetDirectoryName(path)!, "*.props.txt"))
        {
            string name = Path.GetFileName(file).Replace(".props.txt", "");
            if (!map.ContainsKey(name))
                map.Add(name, file);
        }
        return map;
    }
}