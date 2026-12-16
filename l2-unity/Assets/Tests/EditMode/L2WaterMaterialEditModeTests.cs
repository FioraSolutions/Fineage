using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2014: the sea drew as one flat colour because the shipped water materials
/// pointed at Unity's default shader for the imported texture (SpeedTree8 on
/// WaterShader01, URP Lit on the atlas copies) while L2/World/Water* sat unused.
/// These tests pin the shared rule: water is only ever bound to the L2 water
/// family, from the committed props chain, and a non-water shader is an error.
/// </summary>
public sealed class L2WaterMaterialEditModeTests
{
    static string DataRoot =>
        Path.GetFullPath(Path.Combine(Application.dataPath, "Resources", "Data"));

    static string PropsPath(string relative)
    {
        return Path.Combine(DataRoot, relative);
    }

    /// <summary>
    /// The original props reference a texture as <c>Package.Name</c>; the project
    /// stores the imported file under <c>Resources/Data/Textures</c>. Resolve by leaf
    /// name so a binding test exercises the real asset, not a stand-in.
    /// </summary>
    static Texture ResolveTexture(string reference)
    {
        if (string.IsNullOrEmpty(reference))
            return null;
        string leaf = reference.Substring(reference.LastIndexOf('.') + 1);
        string[] found = Directory.GetFiles(Path.Combine(DataRoot, "Textures"), leaf + ".*",
            SearchOption.AllDirectories);
        Assert.IsNotEmpty(found, "no imported texture for " + reference);
        string assetPath = "Assets" + found[0].Substring(Application.dataPath.Length).Replace('\\', '/');
        return UnityEditor.AssetDatabase.LoadAssetAtPath<Texture>(assetPath);
    }

    static Dictionary<string, string> LoadProps(params string[] relatives)
    {
        var props = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < relatives.Length; i++)
        {
            string path = PropsPath(relatives[i]);
            Assert.IsTrue(File.Exists(path), "props missing " + path);
            props[Path.GetFileName(path).Replace(".props.txt", "")] = File.ReadAllText(path);
        }
        return props;
    }

    [Test]
    public void Water_family_is_the_only_accepted_shader()
    {
        Assert.IsTrue(L2WaterMaterial.IsWaterShader("L2/World/WaterModulate2X"));
        Assert.IsTrue(L2WaterMaterial.IsWaterShader(L2WaterMaterial.ShaderPrefix + "/Any"));
        Assert.IsFalse(L2WaterMaterial.IsWaterShader("SpeedTree8_PBRLit"));
        Assert.IsFalse(L2WaterMaterial.IsWaterShader("Universal Render Pipeline/Lit"));
        Assert.IsFalse(L2WaterMaterial.IsWaterShader(null));
    }

    [Test]
    public void Shipped_water_shaders_exist_and_are_in_the_family()
    {
        Shader shader = Shader.Find(L2WaterMaterial.ShaderName);
        Assert.IsNotNull(shader, "shader " + L2WaterMaterial.ShaderName + " is missing");
        Assert.IsTrue(L2WaterMaterial.IsWaterShader(shader.name));
        var probe = new Material(shader);
        try
        {
            Assert.IsTrue(probe.HasProperty("_WaterMap"));
            Assert.IsTrue(probe.HasProperty("_DetailMap"));
            Assert.IsTrue(probe.HasProperty("_AtlasMode"));
            Assert.IsTrue(probe.HasProperty("_PanU"));
            Assert.IsTrue(probe.HasProperty("_Cull"));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(probe);
        }
    }

    [Test]
    public void Original_water_material_names_are_the_known_chains()
    {
        string[] water =
        {
            "WaterShader01", "WaterShaderPan01", "ssq_water_01sh", "elf_water_01sh",
            "evil_fallwater_sh", "z_water01", "interior_b_orc_water01_op",
        };
        for (int i = 0; i < water.Length; i++)
            Assert.IsTrue(L2WaterMaterial.IsWaterMaterialName(water[i]), water[i] + " must be recognised as water");
        Assert.IsTrue(L2WaterMaterial.IsWaterMaterialName("WaterShader01 (Instance)"));
        Assert.IsFalse(L2WaterMaterial.IsWaterMaterialName("waterfall001_shader"));
        Assert.IsFalse(L2WaterMaterial.IsWaterMaterialName("interior_b_orc_Water01"));
        Assert.IsTrue(L2WaterMaterial.IsAtlasMaterial("WaterShader01"));
        Assert.IsFalse(L2WaterMaterial.IsAtlasMaterial("ssq_water_01sh"));
    }

    [Test]
    public void Every_shipped_water_material_uses_the_water_family()
    {
        Shader water = Shader.Find(L2WaterMaterial.ShaderName);
        Assert.IsNotNull(water, "shader " + L2WaterMaterial.ShaderName + " is missing");
        var guids = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        foreach (string file in Directory.EnumerateFiles(DataRoot, "*.mat", SearchOption.AllDirectories))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            if (!L2WaterMaterial.IsWaterMaterialName(name))
                continue;
            string text = File.ReadAllText(file);
            Match match = Regex.Match(text, @"m_Shader: \{fileID: -?\d+, guid: ([0-9a-f]{32})");
            Assert.IsTrue(match.Success, file + " has no shader reference");
            string metaPath = file + ".meta";
            Assert.IsTrue(File.Exists(metaPath), "material meta missing " + metaPath);
            Match own = Regex.Match(File.ReadAllText(metaPath), @"^guid: ([0-9a-f]{32})", RegexOptions.Multiline);
            Assert.IsTrue(own.Success, "material guid missing " + metaPath);
            guids.Add(own.Groups[1].Value);

            // Resolve through the project so a package shader is named, not silently accepted.
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(
                "Assets" + file.Substring(Application.dataPath.Length).Replace('\\', '/'));
            Assert.IsNotNull(asset, "material not importable " + file);
            Assert.IsNotNull(asset.shader, file + " has no shader");
            Assert.IsTrue(L2WaterMaterial.IsWaterShader(asset.shader.name),
                file + " uses shader \"" + asset.shader.name + "\"; water must stay on " + L2WaterMaterial.ShaderPrefix + "*");
        }
    }

    [Test]
    public void Binding_WaterShader01_takes_the_atlas_and_base1_from_the_chain()
    {
        var props = LoadProps(
            "Textures/FX_E_T/Shader/WaterShader01.props.txt",
            "Textures/FX_E_T/Combiner/reflection.props.txt",
            "Textures/FX_E_T/Combiner/ocn_s.props.txt",
            "Textures/FX_E_T/Combiner/com.props.txt",
            "Textures/FX_E_T/TexOscillator/TexOscillator0.props.txt",
            "Textures/FX_E_T/TexOscillatorTriggered/ocean-s.props.txt",
            "Textures/FX_E_T/TexRotator/ocn_rot.props.txt");
        var eval = L2Ue2MaterialChain.Evaluate("WaterShader01", props);
        Assert.AreEqual(0, eval.Errors.Count, string.Join("\n", eval.Errors));

        Shader water = Shader.Find(L2WaterMaterial.ShaderName);
        var material = new Material(water);
        var requested = new List<string>();
        bool ok = L2WaterMaterial.Bind(material, eval, reference =>
        {
            requested.Add(reference);
            return ResolveTexture(reference);
        }, "test", uvFromMesh: true);

        Assert.IsTrue(ok);
        Assert.AreEqual(L2WaterMaterial.ShaderName, material.shader.name);
        Assert.AreEqual(1f, material.GetFloat("_AtlasMode"), 0.001f);
        Assert.AreEqual(1f, material.GetFloat("_UvFromMesh"), 0.001f);
        CollectionAssert.Contains(requested, "WaterSurfaceSet.ocean_atlas");
        CollectionAssert.Contains(requested, "WaterSurfaceSet.base1");
        Assert.IsNotNull(material.GetTexture("_WaterMap"), "ocean atlas must be bound");
        Assert.IsNotNull(material.GetTexture("_DetailMap"), "base1 must be bound");
        UnityEngine.Object.DestroyImmediate(material);
    }

    [Test]
    public void Binding_ssq_water_01sh_is_a_single_sheet_with_its_oscillator()
    {
        var props = LoadProps(
            "Textures/FX_E_T/Shader/ssq_water_01sh.props.txt",
            "Textures/FX_E_T/TexOscillator/ssq_water_01_tex.props.txt");
        var eval = L2Ue2MaterialChain.Evaluate("ssq_water_01sh", props);
        Assert.AreEqual(0, eval.Errors.Count, string.Join("\n", eval.Errors));

        var material = new Material(Shader.Find(L2WaterMaterial.ShaderName));
        var requested = new List<string>();
        bool ok = L2WaterMaterial.Bind(material, eval, reference =>
        {
            requested.Add(reference);
            return ResolveTexture(reference);
        }, "test", uvFromMesh: true);

        Assert.IsTrue(ok);
        Assert.AreEqual(0f, material.GetFloat("_AtlasMode"), 0.001f);
        // Diffuse is the oscillator's SSQ_water_01 sheet; Opacity is Water01.
        CollectionAssert.Contains(requested, "WaterSurfaceSet.SSQ_water_01");
        CollectionAssert.Contains(requested, "WaterSurfaceSet.Water01");
        Assert.IsNotNull(material.GetTexture("_WaterMap"), "SSQ_water_01 sheet must be bound");
        Assert.IsNotNull(material.GetTexture("_DetailMap"), "Water01 opacity mask must be bound");
        Assert.AreEqual(1f, material.GetFloat("_Oscillate"), 0.001f);
        Assert.AreEqual(1f, material.GetFloat("_AlphaFromDetail"), 0.001f);
        UnityEngine.Object.DestroyImmediate(material);
    }

    [Test]
    public void Panning_water_keeps_its_dumped_rate_and_uses_the_sheet_for_alpha()
    {
        var props = LoadProps(
            "Textures/FX_E_T/Shader/WaterShaderPan01.props.txt",
            "Textures/FX_E_T/TexPanner/TexPanner1.props.txt");
        var eval = L2Ue2MaterialChain.Evaluate("WaterShaderPan01", props);
        Assert.AreEqual(0, eval.Errors.Count, string.Join("\n", eval.Errors));

        var material = new Material(Shader.Find(L2WaterMaterial.ShaderName));
        bool ok = L2WaterMaterial.Bind(material, eval, ResolveTexture, "test", uvFromMesh: true);

        Assert.IsTrue(ok);
        Assert.AreEqual(0f, material.GetFloat("_AtlasMode"), 0.001f);
        // TexPanner1 PanRate 0.2 along +U is the original motion; it must not be 0.
        Assert.AreEqual(0.2f, material.GetFloat("_PanU"), 0.001f);
        Assert.AreEqual(0f, material.GetFloat("_PanV"), 0.001f);
        // Opacity is the same sheet, so the sheet's alpha is the mask.
        Assert.AreEqual(0f, material.GetFloat("_AlphaFromDetail"), 0.001f);
        Assert.IsNotNull(material.GetTexture("_WaterMap"), "Water02 sheet must be bound");
        UnityEngine.Object.DestroyImmediate(material);
    }

    [Test]
    public void Binding_a_non_water_material_logs_an_error_and_leaves_the_material_alone()
    {
        var props = LoadProps("Textures/FX_E_T/Shader/waterfall001_shader.props.txt");
        var eval = L2Ue2MaterialChain.Evaluate("waterfall001_shader", props);

        var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        Shader before = material.shader;
        LogAssert.Expect(LogType.Error, new Regex("waterfall001_shader is not one of the original water materials"));
        bool ok = L2WaterMaterial.Bind(material, eval, _ => null, "test", uvFromMesh: false);

        Assert.IsFalse(ok);
        Assert.AreEqual(before, material.shader, "a non-water material must not be retargeted");
        UnityEngine.Object.DestroyImmediate(material);
    }

    [Test]
    public void Missing_water_texture_is_reported_with_the_material_and_reference()
    {
        var props = LoadProps(
            "Textures/FX_E_T/Shader/WaterShader01.props.txt",
            "Textures/FX_E_T/Combiner/reflection.props.txt",
            "Textures/FX_E_T/Combiner/ocn_s.props.txt",
            "Textures/FX_E_T/Combiner/com.props.txt",
            "Textures/FX_E_T/TexOscillator/TexOscillator0.props.txt",
            "Textures/FX_E_T/TexOscillatorTriggered/ocean-s.props.txt",
            "Textures/FX_E_T/TexRotator/ocn_rot.props.txt");
        var eval = L2Ue2MaterialChain.Evaluate("WaterShader01", props);

        var material = new Material(Shader.Find(L2WaterMaterial.ShaderName));
        LogAssert.Expect(LogType.Error, new Regex("WaterShader01 ocean atlas WaterSurfaceSet.ocean_atlas missing"));
        LogAssert.Expect(LogType.Error, new Regex("WaterShader01 opacity texture WaterSurfaceSet.base1 missing"));
        L2WaterMaterial.Bind(material, eval, _ => null, "test", uvFromMesh: true);
        UnityEngine.Object.DestroyImmediate(material);
    }

    [Test]
    public void Water_props_chain_is_committed_for_every_water_op()
    {
        string[] required =
        {
            "Textures/FX_E_T/Combiner/reflection.props.txt",
            "Textures/FX_E_T/Combiner/ocn_s.props.txt",
            "Textures/FX_E_T/Combiner/com.props.txt",
            "Textures/FX_E_T/TexOscillator/TexOscillator0.props.txt",
            "Textures/FX_E_T/TexOscillator/ssq_water_01_tex.props.txt",
            "Textures/FX_E_T/TexPanner/TexPanner1.props.txt",
            "Textures/FX_E_T/TexPanner/elf_water_01.props.txt",
        };
        for (int i = 0; i < required.Length; i++)
        {
            string path = PropsPath(required[i]);
            Assert.IsTrue(File.Exists(path), "water op props missing " + path);
            Assert.IsTrue(File.Exists(path + ".meta"), "water op props has no meta " + path);
        }
    }
}
