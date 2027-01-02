using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Refs #3181 PR2: weapon enchant shell (EnchantAura) + c_u000..c_u008 generator parity.
/// </summary>
public sealed class WeaponEnchantCu3181EditModeTests
{
    private const string EffectsRoot = "Assets/Resources/Data/Effects/";

    private static readonly string[] WeaponEnchantCu =
    {
        "c_u000", "c_u001", "c_u002", "c_u003", "c_u004",
        "c_u005", "c_u006", "c_u007", "c_u008",
    };

    [Test]
    public void EnchantAura_shader_is_two_sided_addititive_with_depth_write()
    {
        string shaderPath = "Assets/Resources/Data/Shaders/Effects/EnchantAura.shader";
        string text = File.ReadAllText(shaderPath);
        StringAssert.Contains("Blend One One", text);
        StringAssert.Contains("Name \"EnchantAuraDepth\"", text);
        StringAssert.Contains("ColorMask 0", text);
        StringAssert.Contains("ZWrite On", text);
        StringAssert.Contains("Name \"EnchantAura\"", text);
        StringAssert.Contains("ZWrite Off", text);
        StringAssert.Contains("_Opacity", text);
        StringAssert.Contains("Cull Off", text);
        StringAssert.DoesNotContain("Cull Back", text);

        Shader shader = Shader.Find(WeaponGlowView.EnchantAuraShaderName);
        Assert.IsNotNull(shader, "Missing shader " + WeaponGlowView.EnchantAuraShaderName);
        var mat = new Material(shader);
        try
        {
            Assert.AreEqual(3001, mat.renderQueue);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(mat);
        }
    }

    [Test]
    public void Every_baked_weapon_enchant_cu_material_matches_generator_and_retail_uc()
    {
        var mismatches = new List<string>();
        int compared = 0;
        foreach (string cls in WeaponEnchantCu)
        {
            string ucPath = EffectsRoot + cls + "/" + cls + ".uc";
            Assert.IsTrue(
                L2EffectUcEmitterParser.TryParseFileInfo(ucPath, out UcFileInfo info, out string err),
                ucPath + ": " + err);

            string dir = Path.Combine(Application.dataPath, "..", EffectsRoot + cls);
            foreach (string matDisk in Directory.GetFiles(dir, "*.mat"))
            {
                string fileName = Path.GetFileNameWithoutExtension(matDisk);
                UcEmitterDefinition emitter = info.Emitters.Find(e => e.EmitterName == fileName);
                Assert.IsNotNull(emitter, cls + ": no .uc emitter for " + fileName);

                AssertRetailSpriteEmitter(cls, emitter, fileName);

                string matPath = EffectsRoot + cls + "/" + Path.GetFileName(matDisk);
                Material baked = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                Assert.IsNotNull(baked, matPath);

                Material expected = BakeFromUc(info, emitter, cls);
                Assert.IsNotNull(expected, "Configure skipped for " + matPath);
                try
                {
                    compared++;
                    CompareEnchantmentMaterial(matPath, baked, expected, mismatches);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(expected);
                }
            }
        }

        Assert.GreaterOrEqual(compared, 12, "expected all c_u000..c_u008 sprite materials");
        Assert.IsEmpty(
            mismatches,
            "Weapon enchant c_u materials differ from L2EffectGeneratorMaterialConfigurator:\n" +
            string.Join("\n", mismatches));
    }

    [Test]
    public void Weapon_enchant_cu_baked_materials_use_retail_blend_and_weapon_view_draws_after_shell()
    {
        Assert.Greater(
            WeaponGlowView.EffectRenderQueue,
            WeaponGlowView.ShellRenderQueue,
            "weapon c_u must composite after EnchantAura shell");

        foreach (string cls in WeaponEnchantCu)
        {
            GameObject prefab = Resources.Load<GameObject>("Data/Effects/" + cls + "/" + cls);
            Assert.IsNotNull(prefab, "Missing prefab " + cls);
            foreach (Renderer r in prefab.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material m in r.sharedMaterials)
                {
                    if (m == null)
                    {
                        continue;
                    }

                    Assert.AreEqual(
                        (int)RenderQueue.Transparent,
                        m.renderQueue,
                        cls + " baked material stays default Transparent until WeaponGlowView applies it");
                    Assert.AreEqual(
                        (float)BlendMode.One,
                        m.GetFloat("_SrcBlend"),
                        1e-4f,
                        cls + " retail DrawStyle default PTDS_Translucent -> Src One");
                    Assert.AreEqual(
                        (float)BlendMode.One,
                        m.GetFloat("_DstBlend"),
                        1e-4f,
                        cls + " retail DrawStyle default PTDS_Translucent -> Dst One");
                    Assert.AreEqual(0f, m.GetFloat("_ZWrite"), 1e-4f, cls + " sprite ZWrite off");
                }
            }
        }
    }

    static void AssertRetailSpriteEmitter(string cls, UcEmitterDefinition emitter, string emitterName)
    {
        string drawStyle = L2EffectUcEmitterParser.NormalizeDrawStyle(emitter.DrawStyle);
        Assert.AreEqual("PTDS_Translucent", drawStyle, cls + "/" + emitterName + " DrawStyle");
        Assert.AreEqual(0.5f, emitter.Opacity, 1e-4f, cls + "/" + emitterName + " Opacity");
        if (emitter.ColorScaleKeys.Count > 0)
        {
            Assert.Greater(
                emitter.ColorScaleKeys.Count,
                0,
                cls + "/" + emitterName + " retail ColorScale keys");
        }
    }

    static Material BakeFromUc(UcFileInfo info, UcEmitterDefinition emitter, string cls)
    {
        Shader shader = L2EffectGeneratorMaterialConfigurator.ResolveShader(emitter.ClassName);
        if (shader == null)
        {
            return null;
        }

        var mat = new Material(shader);
        L2EffectGeneratorMaterialConfigurator.Configure(mat, emitter, null, null, cls, info.ExtendsClass);
        return mat;
    }

    static void CompareEnchantmentMaterial(
        string matPath,
        Material baked,
        Material expected,
        List<string> mismatches)
    {
        CompareFloat(mismatches, matPath, baked, expected, "_SrcBlend");
        CompareFloat(mismatches, matPath, baked, expected, "_DstBlend");
        CompareFloat(mismatches, matPath, baked, expected, "_ZWrite");
        CompareFloat(mismatches, matPath, baked, expected, "_Cull");
        CompareFloat(mismatches, matPath, baked, expected, "_Opacity");
        CompareFloat(mismatches, matPath, baked, expected, "_ColorScaleCount");
        for (int i = 0; i < 4; i++)
        {
            CompareColor(mismatches, matPath, baked, expected, "_ColorKey" + i);
            if (i > 0)
            {
                CompareFloat(mismatches, matPath, baked, expected, "_ColorKey" + i + "Time");
            }
        }
    }

    static void CompareFloat(
        List<string> mismatches,
        string matPath,
        Material baked,
        Material expected,
        string prop)
    {
        if (!baked.HasProperty(prop) || !expected.HasProperty(prop))
        {
            return;
        }

        float a = baked.GetFloat(prop);
        float b = expected.GetFloat(prop);
        if (Mathf.Abs(a - b) > 1e-4f)
        {
            mismatches.Add(matPath + " " + prop + " baked=" + a.ToString(CultureInfo.InvariantCulture) +
                           " expected=" + b.ToString(CultureInfo.InvariantCulture));
        }
    }

    static void CompareColor(
        List<string> mismatches,
        string matPath,
        Material baked,
        Material expected,
        string prop)
    {
        if (!baked.HasProperty(prop) || !expected.HasProperty(prop))
        {
            return;
        }

        Color a = baked.GetColor(prop);
        Color b = expected.GetColor(prop);
        if (!ColorsClose(a, b))
        {
            mismatches.Add(matPath + " " + prop + " baked=" + a + " expected=" + b);
        }
    }

    static bool ColorsClose(Color a, Color b)
    {
        return Mathf.Abs(a.r - b.r) < 1e-3f &&
               Mathf.Abs(a.g - b.g) < 1e-3f &&
               Mathf.Abs(a.b - b.b) < 1e-3f &&
               Mathf.Abs(a.a - b.a) < 1e-3f;
    }
}