using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class UcEmitterNumericDrawStyleEditModeTests
{
    [TestCase("0", "PTDS_Regular")]
    [TestCase("1", "PTDS_AlphaBlend")]
    [TestCase("2", "PTDS_Modulated")]
    [TestCase("3", "PTDS_Translucent")]
    [TestCase("4", "PTDS_AlphaModulate_MightNotFogCorrectly")]
    [TestCase("5", "PTDS_Darken")]
    [TestCase("6", "PTDS_Brighten")]
    [TestCase("PTDS_AlphaBlend", "PTDS_AlphaBlend")]
    public void NormalizeDrawStyle_maps_interlude_numeric_ordinals(string raw, string expected)
    {
        Assert.AreEqual(expected, L2EffectUcEmitterParser.NormalizeDrawStyle(raw));
    }

    [Test]
    public void NormalizeStartLocationShape_omitted_means_ue_default_box()
    {
        Assert.AreEqual("PTLS_Box", L2EffectUcEmitterParser.NormalizeStartLocationShape(null));
        Assert.AreEqual("PTLS_Box", L2EffectUcEmitterParser.NormalizeStartLocationShape(""));
        Assert.AreEqual("PTLS_Box", L2EffectUcEmitterParser.NormalizeStartLocationShape("   "));
    }

    [Test]
    public void ParseText_normalizes_numeric_ue2_emitter_enums()
    {
        const string uc = @"
class test_fx extends Emitter;
defaultproperties
{
    Begin Object Class=MeshEmitter Name=MeshEmitter0
        DrawStyle=1
        StartLocationShape=2
        UseDirectionAs=4
        GetVelocityDirectionFrom=2
        UseRotationFrom=1
        CoordinateSystem=4
    End Object
    Emitters(0)=MeshEmitter'MeshEmitter0'
}";

        List<UcEmitterDefinition> emitters = L2EffectUcEmitterParser.ParseText(uc);
        Assert.AreEqual(1, emitters.Count);
        UcEmitterDefinition e = emitters[0];
        Assert.AreEqual("PTDS_AlphaBlend", e.DrawStyle);
        Assert.AreEqual("PTLS_Polar", e.StartLocationShape);
        Assert.IsTrue(e.IsPolarShape);
        Assert.AreEqual("PTDU_Normal", e.UseDirectionAs);
        Assert.AreEqual("PTVD_OwnerAndStartPosition", e.GetVelocityDirectionFrom);
        Assert.AreEqual("PTRS_Actor", e.UseRotationFrom);
        Assert.AreEqual("PTCS_Spray", e.CoordinateSystem);
    }

    [TestCase("0", (float)BlendMode.One, (float)BlendMode.Zero, 1f, 0f)]
    [TestCase("1", (float)BlendMode.SrcAlpha, (float)BlendMode.OneMinusSrcAlpha, 0f, 1f)]
    [TestCase("5", (float)BlendMode.Zero, (float)BlendMode.OneMinusSrcColor, 0f, 0f)]
    [TestCase("6", (float)BlendMode.One, (float)BlendMode.OneMinusSrcColor, 0f, 0f)]
    public void MaterialConfigurator_configures_blend_state_for_numeric_draw_style(
        string rawDrawStyle,
        float expectedSrc,
        float expectedDst,
        float expectedZWrite,
        float expectedColorFadeAlphaBlend)
    {
        Shader shader = Shader.Find(L2EffectGeneratorMaterialConfigurator.MeshShaderName);
        Assert.NotNull(shader, "MeshEmitter unified shader must exist");

        Material mat = new Material(shader);
        try
        {
            var emitter = new UcEmitterDefinition
            {
                ClassName = "MeshEmitter",
                EmitterName = "MeshEmitterTest",
                TextureReference = "Texture'LineageEffectsTextures.Particles.fx_m_t0054'",
                DrawStyle = rawDrawStyle,
                MaxParticles = 1,
            };

            L2EffectGeneratorMaterialConfigurator.Configure(mat, emitter, null, Texture2D.whiteTexture);

            Assert.AreEqual(expectedSrc, mat.GetFloat("_SrcBlend"), 1e-4f, "_SrcBlend");
            Assert.AreEqual(expectedDst, mat.GetFloat("_DstBlend"), 1e-4f, "_DstBlend");
            Assert.AreEqual(expectedZWrite, mat.GetFloat("_ZWrite"), 1e-4f, "_ZWrite");
            Assert.AreEqual(
                expectedColorFadeAlphaBlend,
                mat.GetFloat("_ColorFadeAlphaBlend"),
                1e-4f,
                "_ColorFadeAlphaBlend");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(mat);
        }
    }

    [Test]
    public void EyeOfHunter_mo_dash_ca_MeshEmitter18_uses_AlphaBlend()
    {
        const string matPath = "Assets/Resources/Data/Effects/mo_dash_v4/mo_dash_ca/MeshEmitter18.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        Assert.NotNull(mat, "Expected Eye of Hunter material at " + matPath);
        Assert.AreEqual((float)BlendMode.SrcAlpha, mat.GetFloat("_SrcBlend"), 1e-4f);
        Assert.AreEqual((float)BlendMode.OneMinusSrcAlpha, mat.GetFloat("_DstBlend"), 1e-4f);
        Assert.AreEqual(0f, mat.GetFloat("_ZWrite"), 1e-4f);
        Assert.AreEqual(1f, mat.GetFloat("_ColorFadeAlphaBlend"), 1e-4f);
    }

    [Test]
    public void All_numeric_DrawStyle_effect_materials_match_interlude_uc_blend_state()
    {
        string effectsDir = Path.Combine(Application.dataPath, "Resources", "Data", "Effects");
        string[] ucFiles = Directory.GetFiles(effectsDir, "*.uc", SearchOption.AllDirectories);
        var mismatches = new List<string>();

        foreach (string ucDiskPath in ucFiles)
        {
            string ucAssetPath = "Assets" + ucDiskPath.Substring(Application.dataPath.Length).Replace('\\', '/');
            string rawText = File.ReadAllText(ucDiskPath);
            if (!rawText.Contains("DrawStyle=0") &&
                !rawText.Contains("DrawStyle=1") &&
                !rawText.Contains("DrawStyle=2") &&
                !rawText.Contains("DrawStyle=3") &&
                !rawText.Contains("DrawStyle=4") &&
                !rawText.Contains("DrawStyle=5") &&
                !rawText.Contains("DrawStyle=6"))
            {
                continue;
            }

            List<UcEmitterDefinition> emitters = L2EffectUcEmitterParser.ParseText(rawText);
            string ucDir = Path.GetDirectoryName(ucDiskPath);
            string ucStem = Path.GetFileNameWithoutExtension(ucDiskPath);

            foreach (UcEmitterDefinition emitter in emitters)
            {
                if (L2EffectGeneratorAssetOverrides.TryGetBlackAtlasMeshAdditive(emitter))
                {
                    continue;
                }

                if (!TryExpectedBlend(emitter.DrawStyle, out float expSrc, out float expDst, out float expZw, out float expCfab))
                {
                    continue;
                }

                foreach (string candidateDir in new[] { Path.Combine(ucDir, ucStem), ucDir })
                {
                    if (!Directory.Exists(candidateDir))
                    {
                        continue;
                    }

                    var matPaths = new List<string>();
                    string exact = Path.Combine(candidateDir, emitter.EmitterName + ".mat");
                    if (File.Exists(exact))
                    {
                        matPaths.Add(exact);
                    }

                    foreach (string sub in Directory.GetFiles(candidateDir, emitter.EmitterName + "_sub*.mat"))
                    {
                        matPaths.Add(sub);
                    }

                    foreach (string mp in matPaths)
                    {
                        string assetPath = "Assets" + mp.Substring(Application.dataPath.Length).Replace('\\', '/');
                        Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
                        if (mat == null || mat.shader == null)
                        {
                            continue;
                        }

                        if (mat.shader.name != L2EffectGeneratorMaterialConfigurator.MeshShaderName &&
                            mat.shader.name != L2EffectGeneratorMaterialConfigurator.SpriteShaderName)
                        {
                            continue;
                        }

                        if (Math.Abs(mat.GetFloat("_SrcBlend") - expSrc) > 1e-4f ||
                            Math.Abs(mat.GetFloat("_DstBlend") - expDst) > 1e-4f ||
                            Math.Abs(mat.GetFloat("_ZWrite") - expZw) > 1e-4f ||
                            Math.Abs(mat.GetFloat("_ColorFadeAlphaBlend") - expCfab) > 1e-4f)
                        {
                            mismatches.Add(
                                $"{assetPath} ({emitter.DrawStyle}): got src={mat.GetFloat("_SrcBlend")} dst={mat.GetFloat("_DstBlend")} zw={mat.GetFloat("_ZWrite")} cfab={mat.GetFloat("_ColorFadeAlphaBlend")}");
                        }
                    }
                }
            }
        }

        Assert.IsEmpty(mismatches, "Mismatched numeric DrawStyle materials:\n" + string.Join("\n", mismatches));
    }

    static bool TryExpectedBlend(
        string drawStyle,
        out float src,
        out float dst,
        out float zWrite,
        out float colorFadeAlphaBlend)
    {
        src = 1f;
        dst = 1f;
        zWrite = 0f;
        colorFadeAlphaBlend = 0f;
        switch (drawStyle)
        {
            case "PTDS_Regular":
                src = (float)BlendMode.One;
                dst = (float)BlendMode.Zero;
                zWrite = 1f;
                return true;
            case "PTDS_AlphaBlend":
                src = (float)BlendMode.SrcAlpha;
                dst = (float)BlendMode.OneMinusSrcAlpha;
                colorFadeAlphaBlend = 1f;
                return true;
            case "PTDS_Modulated":
                src = (float)BlendMode.DstColor;
                dst = (float)BlendMode.SrcColor;
                return true;
            case "PTDS_Translucent":
                src = (float)BlendMode.One;
                dst = (float)BlendMode.One;
                return true;
            case "PTDS_AlphaModulate_MightNotFogCorrectly":
                src = (float)BlendMode.One;
                dst = (float)BlendMode.OneMinusSrcAlpha;
                return true;
            case "PTDS_Darken":
                src = (float)BlendMode.Zero;
                dst = (float)BlendMode.OneMinusSrcColor;
                return true;
            case "PTDS_Brighten":
                src = (float)BlendMode.One;
                dst = (float)BlendMode.OneMinusSrcColor;
                return true;
            default:
                return false;
        }
    }
}
