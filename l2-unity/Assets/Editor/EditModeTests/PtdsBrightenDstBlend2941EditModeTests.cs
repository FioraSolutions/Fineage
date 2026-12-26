using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Refs #2941 PR A: PTDS_Brighten / DrawStyle=6 must use One/OneMinusSrcColor (screen brighten),
/// not OneMinusSrcAlpha which draws opaque black squares on black RGB atlas cells.
/// </summary>
public sealed class PtdsBrightenDstBlend2941EditModeTests
{
    const string EffectsRoot = "Assets/Resources/Data/Effects";
    const string MoUltimateDefenceCaFolder =
        "Assets/Resources/Data/Effects/imported-missing/mo_ultimate_defence_ca/mo_ultimate_defence_ca";

    static readonly Regex BlockRx =
        new Regex(@"Begin Object Class=(\w+) Name=(\w+)(.*?)End Object", RegexOptions.Singleline);
    static readonly Regex BrightenRx =
        new Regex(@"DrawStyle\s*=\s*(?:PTDS_Brighten|6)\b", RegexOptions.IgnoreCase);

    [Test]
    public void Ptds_brighten_committed_materials_never_use_one_minus_src_alpha()
    {
        string rootDir = Path.Combine(Application.dataPath, "Resources/Data/Effects");
        Assert.IsTrue(Directory.Exists(rootDir), "Effects folder missing: " + rootDir);

        var oneMinusSrcAlpha = new List<string>();
        foreach (string ucPath in Directory.GetFiles(rootDir, "*.uc", SearchOption.AllDirectories))
        {
            CollectBrightenBlendViolations(ucPath, oneMinusSrcAlpha, onlyOneMinusSrcAlpha: true);
        }

        Assert.IsEmpty(
            oneMinusSrcAlpha,
            "PTDS_Brighten / DrawStyle=6 materials must not use BlendMode.OneMinusSrcAlpha:\n" +
            string.Join("\n", oneMinusSrcAlpha));
    }

    [Test]
    public void Mo_ultimate_defence_ca_brighten_emitters_use_one_minus_src_color()
    {
        string ucPath = Path.Combine(
            Application.dataPath,
            "Resources/Data/Effects/imported-missing/mo_ultimate_defence_ca/mo_ultimate_defence_ca/mo_ultimate_defence_ca.uc");
        Assert.IsTrue(File.Exists(ucPath), "mo_ultimate_defence_ca.uc missing");

        var bad = new List<string>();
        CollectBrightenBlendViolations(ucPath, bad, onlyOneMinusSrcAlpha: false);

        Assert.IsEmpty(
            bad,
            "mo_ultimate_defence_ca PTDS_Brighten slots must use Src=One and Dst=OneMinusSrcColor (or Dst=One for black-atlas additive):\n" +
            string.Join("\n", bad));
    }

    [Test]
    public void Mo_ultimate_defence_ca_sprite_emitter0_mat_is_one_minus_src_color()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MoUltimateDefenceCaFolder + "/SpriteEmitter0.mat");
        Assert.IsNotNull(mat, "SpriteEmitter0.mat missing");
        Assert.AreEqual((float)BlendMode.One, mat.GetFloat("_SrcBlend"), "_SrcBlend");
        Assert.AreEqual(
            (float)BlendMode.OneMinusSrcColor,
            mat.GetFloat("_DstBlend"),
            "Ultimate Defence bang burst must use OneMinusSrcColor, not OneMinusSrcAlpha");
    }

    [Test]
    public void Configure_render_state_ptds_brighten_uses_one_minus_src_color_enum()
    {
        Shader meshShader = L2EffectGeneratorMaterialConfigurator.ResolveShader("MeshEmitter");
        Assert.IsNotNull(meshShader);

        var mat = new Material(meshShader);
        try
        {
            var emitter = new UcEmitterDefinition
            {
                ClassName = "MeshEmitter",
                EmitterName = "BrightenDstRegression",
                DrawStyle = "6",
                UseMeshBlendMode = false,
                HasUseMeshBlendMode = true,
                RenderTwoSided = true,
            };
            L2EffectGeneratorMaterialConfigurator.Configure(mat, emitter, null);
            Assert.AreEqual((float)BlendMode.One, mat.GetFloat("_SrcBlend"));
            Assert.AreEqual(
                (float)BlendMode.OneMinusSrcColor,
                mat.GetFloat("_DstBlend"),
                "Numeric DrawStyle=6 must map to BlendMode.OneMinusSrcColor via NormalizeDrawStyle");
        }
        finally
        {
            Object.DestroyImmediate(mat);
        }
    }

    static void CollectBrightenBlendViolations(
        string ucPath,
        List<string> violations,
        bool onlyOneMinusSrcAlpha)
    {
        string dir = Path.GetDirectoryName(ucPath);
        string ucText = File.ReadAllText(ucPath);
        var brightenNames = new HashSet<string>();
        foreach (Match m in BlockRx.Matches(ucText))
        {
            if (BrightenRx.IsMatch(m.Groups[3].Value))
                brightenNames.Add(m.Groups[2].Value);
        }

        if (brightenNames.Count == 0)
            return;

        foreach (string matPath in Directory.GetFiles(dir, "*.mat"))
        {
            string stem = Path.GetFileNameWithoutExtension(matPath);
            string baseName = Regex.Replace(stem, @"_sub\d+$", "");
            if (!brightenNames.Contains(baseName))
                continue;

            string assetPath = "Assets" + matPath.Substring(Application.dataPath.Length).Replace('\\', '/');
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null || !mat.HasProperty("_DstBlend") || !mat.HasProperty("_SrcBlend"))
                continue;

            float src = mat.GetFloat("_SrcBlend");
            float dst = mat.GetFloat("_DstBlend");

            if (onlyOneMinusSrcAlpha)
            {
                if (Mathf.Abs(dst - (float)BlendMode.OneMinusSrcAlpha) < 0.1f)
                    violations.Add(assetPath + $" (Src={src}, Dst={dst})");
                continue;
            }

            bool blackAtlasAdditive =
                Mathf.Abs(src - (float)BlendMode.One) < 0.1f &&
                Mathf.Abs(dst - (float)BlendMode.One) < 0.1f;
            bool screenBrighten =
                Mathf.Abs(src - (float)BlendMode.One) < 0.1f &&
                Mathf.Abs(dst - (float)BlendMode.OneMinusSrcColor) < 0.1f;

            if (!blackAtlasAdditive && !screenBrighten)
                violations.Add(assetPath + $" (Src={src}, Dst={dst})");
        }
    }
}