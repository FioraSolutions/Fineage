using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2544: Olympiad Manager's sword (claymore_t00_wp) and peer opaque UE2 SpecularityMask
/// weapons (bastard_sword_t00_wp, tallum_blade_t00_wp) must ship their real DXT3 *_sp
/// diffuse + graded specular-mask RGBA texture (never dilated *_wp_ori DXT1 or alpha-less RGB)
/// and bind L2/World/ActorEnvSpecular with _SpecFromAlpha=1 and _AlphaClip=0.
/// </summary>
public class OlympiadSwordMaterial2544EditModeTests
{
    const string ActorEnvSpecularGuid = "e8f4c21a6b3d49f0a7c15d8e90b47c33";
    const string Shine0Guid = "f98d5c62278a4a1abb07992e6bbe8cf9";

    static string WeaponPng(string stem) =>
        Path.Combine(Application.dataPath, "Resources/Data/SysTextures/LineageWeaponsTex", stem + ".png");

    static string WeaponMat(string stem) =>
        Path.Combine(Application.dataPath, "Resources/Data/SysTextures/LineageWeaponsTex/Materials", stem + ".mat");

    static Color32[] LoadPngPixels(string path)
    {
        Assert.IsTrue(File.Exists(path), "Missing weapon texture: " + path);
        byte[] bytes = File.ReadAllBytes(path);
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            Assert.IsTrue(tex.LoadImage(bytes), "Failed to decode PNG: " + path);
            return tex.GetPixels32();
        }
        finally
        {
            Object.DestroyImmediate(tex);
        }
    }

    [TestCase("claymore_t00_wp", 0.35f, 0.35f)]
    [TestCase("bastard_sword_t00_wp", 0.40f, 0.40f)]
    [TestCase("tallum_blade_t00_wp", 0.40f, 0.60f)]
    public void Opaque_specular_sword_png_has_graded_dxt3_alpha_and_undilated_diffuse(
        string stem,
        float maxMeanLuma,
        float maxBrightUnderZeroAlphaRatio)
    {
        Color32[] pixels = LoadPngPixels(WeaponPng(stem));
        Assert.Greater(pixels.Length, 0);

        int zeroAlpha = 0;
        int midAlpha = 0;
        int brightUnderZeroAlpha = 0;
        double lumaSum = 0.0;

        for (int i = 0; i < pixels.Length; i++)
        {
            Color32 c = pixels[i];
            lumaSum += (0.30 * c.r + 0.59 * c.g + 0.11 * c.b) / 255.0;
            if (c.a == 0)
            {
                zeroAlpha++;
                if (c.r > 30 || c.g > 30 || c.b > 30)
                    brightUnderZeroAlpha++;
            }
            else if (c.a < 255)
            {
                midAlpha++;
            }
        }

        float midAlphaRatio = (float)midAlpha / pixels.Length;
        float meanLuma = (float)(lumaSum / pixels.Length);
        float brightUnderZeroRatio = zeroAlpha > 0 ? (float)brightUnderZeroAlpha / zeroAlpha : 0f;

        Assert.Greater(
            midAlphaRatio,
            0.25f,
            stem + ".png must preserve graded DXT3 specular-mask alpha from Interlude *_sp (got midAlphaRatio=" + midAlphaRatio + ")");
        Assert.Less(
            meanLuma,
            maxMeanLuma,
            stem + ".png diffuse RGB looks washed out / dilated (meanLuma=" + meanLuma + ")");
        Assert.Less(
            brightUnderZeroRatio,
            maxBrightUnderZeroAlphaRatio,
            stem + ".png has bright dilated RGB under alpha=0 (ratio=" + brightUnderZeroRatio + ")");
    }

    [TestCase("claymore_t00_wp")]
    [TestCase("bastard_sword_t00_wp")]
    [TestCase("tallum_blade_t00_wp")]
    public void Opaque_specular_sword_material_uses_env_specular_with_alpha_mask(string stem)
    {
        string matPath = WeaponMat(stem);
        Assert.IsTrue(File.Exists(matPath), matPath);
        string text = File.ReadAllText(matPath);

        StringAssert.Contains(ActorEnvSpecularGuid, text);
        StringAssert.Contains(Shine0Guid, text);
        StringAssert.DoesNotContain("_ALPHATEST_ON", text);
        StringAssert.Contains("- _AlphaClip: 0", text);
        StringAssert.Contains("- _SpecFromAlpha: 1", text);
    }

    [Test]
    public void All_committed_opaque_specular_weapon_materials_with_shared_diffuse_spec_mask_enable_spec_from_alpha()
    {
        string tablePath = Path.Combine(
            Application.streamingAssetsPath,
            L2ActorMaterialSetup.OpaqueSpecularShaderTableRelative);
        Assert.IsTrue(File.Exists(tablePath), tablePath);

        var offenders = new List<string>();
        int checkedCount = 0;
        foreach (string line in File.ReadAllLines(tablePath))
        {
            string[] cells = line.Split('\t');
            if (cells.Length < 4 || cells[0] != "LineageWeaponsTex")
                continue;
            string shader = cells[1].Trim();
            string diffuse = cells[2].Trim();
            string specMask = cells[3].Trim();
            if (shader.EndsWith("_sh") || !string.Equals(diffuse, specMask, System.StringComparison.OrdinalIgnoreCase))
                continue;

            string matPath = WeaponMat(shader);
            string pngPath = WeaponPng(shader);
            if (!File.Exists(matPath) || !File.Exists(pngPath))
                continue;

            checkedCount++;
            string text = File.ReadAllText(matPath);
            if (!Regex.IsMatch(text, @"- _SpecFromAlpha:\s*1\b")
                || text.Contains("_ALPHATEST_ON")
                || Regex.IsMatch(text, @"- _AlphaClip:\s*1\b"))
            {
                offenders.Add(shader);
            }
        }

        // ue2-shader-opaque-specular.tsv has 26 LineageWeaponsTex rows with Diffuse==SpecularityMask (non-_sh);
        // only 18 of those have both Materials/<shader>.mat and <shader>.png committed (2026-12 audit).
        Assert.GreaterOrEqual(checkedCount, 18, "Expected to verify >=18 opaque specular weapon materials");
        Assert.IsEmpty(
            offenders,
            "Opaque SpecularityMask weapon materials with Diffuse==SpecularityMask must have _SpecFromAlpha: 1 and _AlphaClip: 0: "
            + string.Join(", ", offenders));
    }
}
