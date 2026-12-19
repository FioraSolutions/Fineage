using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2499: UE2 Shader materials with OutputBlending=OB_Normal, AlphaTest=false, Opacity=None,
/// and SpecularityMask != None (Olympiad Manager helmet a_fighterguild_master_MHuman_m00_t00_h
/// and sword claymore_t00_wp, plus guard helmets and monster *_t01 specular shaders) store their
/// specularity mask in texture alpha, NOT transparency. They must never be exported with AlphaClip.
/// </summary>
public class OpaqueSpecularShaderMaterial2499EditModeTests
{
    const string ActorEnvSpecularGuid = "e8f4c21a6b3d49f0a7c15d8e90b47c33";

    static string Mat(string pkg, string name) =>
        Path.Combine(Application.dataPath, "Resources/Data/SysTextures", pkg, "Materials", name + ".mat");

    [Test]
    public void OpaqueSpecularTable_lists_olympiad_manager_helmet_and_sword()
    {
        Assert.IsTrue(L2ActorMaterialSetup.IsOriginalOpaqueSpecularShader("a_fighterguild_master_MHuman_m00_t00_h"));
        Assert.IsTrue(L2ActorMaterialSetup.IsOriginalOpaqueSpecularShader("claymore_t00_wp"));
        Assert.IsTrue(L2ActorMaterialSetup.IsOriginalOpaqueSpecularShader("a_guard_MHuman_m00_t00_h"));
        Assert.IsTrue(L2ActorMaterialSetup.IsOriginalOpaqueSpecularShader("e_guard_MOrc_m00_t00_h"));
        Assert.IsTrue(L2ActorMaterialSetup.IsOriginalOpaqueSpecularShader("iron_golem_t01"));
    }

    [Test]
    public void Resolve_opaque_specular_shader_overrides_cutout_naming_heuristic()
    {
        var empty = new Dictionary<string, string>();
        Assert.IsTrue(L2ActorMaterialSetup.NamingImpliesCutout("a_fighterguild_master_MHuman_m00_t00_h"));
        Assert.IsTrue(L2ActorMaterialSetup.NamingImpliesCutout("iron_golem_t01"));

        var helmet = L2ActorMaterialSetup.Resolve("a_fighterguild_master_MHuman_m00_t00_h", empty);
        Assert.AreEqual(L2ActorMaterialSetup.SurfaceMode.OpaqueBody, helmet.mode, helmet.detail);

        var golem = L2ActorMaterialSetup.Resolve("iron_golem_t01", empty);
        Assert.AreEqual(L2ActorMaterialSetup.SurfaceMode.OpaqueBody, golem.mode, golem.detail);
    }

    [Test]
    public void Runtime_opaque_mismatch_check_allows_opaque_specular_helmet()
    {
        Shader envSpec = Shader.Find("L2/World/ActorEnvSpecular");
        Assert.IsNotNull(envSpec, "L2/World/ActorEnvSpecular shader missing");
        var mat = new Material(envSpec) { name = "a_fighterguild_master_MHuman_m00_t00_h" };
        try
        {
            mat.SetFloat("_AlphaClip", 0f);
            mat.DisableKeyword("_ALPHATEST_ON");
            Assert.IsFalse(L2ActorMaterialSetup.MaterialLooksLikeActorOpaqueMismatch(mat));
        }
        finally
        {
            Object.DestroyImmediate(mat);
        }
    }

    [Test]
    public void Committed_olympiad_manager_helmet_and_sword_are_opaque_env_specular()
    {
        string helmetPath = Mat("LineageNpcsTex", "a_fighterguild_master_MHuman_m00_t00_h");
        Assert.IsTrue(File.Exists(helmetPath), helmetPath);
        string helmetText = File.ReadAllText(helmetPath);
        StringAssert.Contains(ActorEnvSpecularGuid, helmetText);
        StringAssert.DoesNotContain("_ALPHATEST_ON", helmetText);
        StringAssert.Contains("- _AlphaClip: 0", helmetText);

        string swordPath = Mat("LineageWeaponsTex", "claymore_t00_wp");
        Assert.IsTrue(File.Exists(swordPath), swordPath);
        string swordText = File.ReadAllText(swordPath);
        StringAssert.Contains(ActorEnvSpecularGuid, swordText);
        StringAssert.DoesNotContain("_ALPHATEST_ON", swordText);
        StringAssert.Contains("- _AlphaClip: 0", swordText);
        StringAssert.Contains("- _SpecFromAlpha: 1", swordText);
    }

    [Test]
    public void All_committed_opaque_specular_shader_materials_have_alpha_clip_disabled()
    {
        string tablePath = Path.Combine(
            Application.streamingAssetsPath,
            L2ActorMaterialSetup.OpaqueSpecularShaderTableRelative);
        Assert.IsTrue(File.Exists(tablePath), tablePath);

        var offenders = new List<string>();
        int checkedCount = 0;
        foreach (string line in File.ReadAllLines(tablePath))
        {
            string[] cells = line.Split('	');
            if (cells.Length < 2 || cells[0] == "package")
                continue;
            string pkg = cells[0].Trim();
            string shaderName = cells[1].Trim();
            string matPath = Mat(pkg, shaderName);
            if (!File.Exists(matPath))
                continue;

            checkedCount++;
            string text = File.ReadAllText(matPath);
            if (text.Contains("_ALPHATEST_ON") || Regex.IsMatch(text, @"- _AlphaClip:\s*1"))
                offenders.Add(pkg + "/" + shaderName);
        }

        Assert.Greater(checkedCount, 100, "Expected to verify >100 committed opaque specular materials");
        Assert.IsEmpty(
            offenders,
            "Opaque UE2 SpecularityMask shader materials must not have AlphaClip enabled: "
            + string.Join(", ", offenders));
    }
}
