using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>#2844 — shield backface (UE2 TwoSided) and selective FinalBlend / bMasked cutout.</summary>
public sealed class Issue2844ShieldMaterialEditModeTests
{
    const string MatFolder = "Assets/Resources/Data/SysTextures/LineageWeaponsTex/Materials";
    const string TexFolder = "Assets/Resources/Data/SysTextures/LineageWeaponsTex";
    const string TwoSidedTsvRelative = "Data/Meta/Materials/ue2-weapon-twosided.tsv";

    static readonly (string Stem, int AlphaRef, string Source)[] RetailMaskedFourShields =
    {
        ("duskk_shield_t00_sh", L2WeaponShieldMaterial.DefaultMaskedAlphaRef, "bMasked+bTwoSided"),
        ("full_plate_shield_t00_sh", L2WeaponShieldMaterial.DefaultMaskedAlphaRef, "bMasked+bTwoSided"),
        ("glorious_shield_t00_sh", L2WeaponShieldMaterial.DefaultMaskedAlphaRef, "bMasked+bTwoSided"),
        ("Skeleton_buckler_t00_sh", L2WeaponShieldMaterial.DefaultMaskedAlphaRef, "bMasked+bTwoSided"),
        ("shield_of_victory_t00_sh", L2WeaponShieldMaterial.DefaultMaskedAlphaRef, "bMasked only (one-sided)"),
        ("sages_shield_t00_sh", L2WeaponShieldMaterial.DefaultMaskedAlphaRef, "bMasked+bTwoSided"),
    };

    [Test]
    public void Fresh_ActorModulate2X_material_has_no_cutout_until_applied()
    {
        Shader shader = Shader.Find("L2/World/ActorModulate2X");
        Assert.IsNotNull(shader);
        var mat = new Material(shader);
        Assert.AreEqual(0f, mat.GetFloat("_AlphaClip"), 0.001f);
        Assert.IsFalse(mat.IsKeywordEnabled("_ALPHATEST_ON"));
        UnityEngine.Object.DestroyImmediate(mat);
    }

    [Test]
    public void Retail_FinalBlend_and_bMasked_shields_resolve_expected_cutout_refs()
    {
        Assert.IsTrue(L2WeaponShieldMaterial.TryGetCutoutAlphaRef("shield_of_nightmare_t00_sh", out int nightmare) && nightmare == 120);
        Assert.IsTrue(L2WeaponShieldMaterial.TryGetCutoutAlphaRef("imperial_crusader_shield_t00_sh", out int crusader) && crusader == 160);

        for (int i = 0; i < RetailMaskedFourShields.Length; i++)
        {
            string stem = RetailMaskedFourShields[i].Stem;
            Assert.IsTrue(L2WeaponShieldMaterial.TryGetCutoutAlphaRef(stem, out int alphaRef),
                stem + " must be in ue2-weapon-shield-cutout.tsv (retail " + RetailMaskedFourShields[i].Source + ")");
            Assert.AreEqual(RetailMaskedFourShields[i].AlphaRef, alphaRef, stem);
        }

        Assert.IsTrue(L2WeaponShieldMaterial.TryGetCutoutAlphaRef("shield_of_imperial_warlord_zombie_t00_sh", out int zombieRef) && zombieRef == 0);
        Assert.IsTrue(L2WeaponShieldMaterial.TryGetCutoutAlphaRef("leather_shield_t00_sh", out int leatherRef) && leatherRef == 0);
        Assert.IsTrue(L2WeaponShieldMaterial.TryGetCutoutAlphaRef("imperial_crusader_shield_t01_sh", out int crusaderT01) && crusaderT01 == 0);
    }

    [Test]
    public void Imperial_warlord_zombie_shield_is_one_sided_and_cutout_would_erase_albedo()
    {
        Assert.IsTrue(L2WeaponShieldMaterial.TryGetWeaponTwoSidedFlag(
            "shield_of_imperial_warlord_zombie_t00_sh", out bool twoSided));
        Assert.IsFalse(twoSided, "Retail Shader has no TwoSided flag");

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "/shield_of_imperial_warlord_zombie_t00_sh.mat");
        Assert.IsNotNull(mat);
        Assert.AreEqual(L2TwoSidedMaterials.CullBack, mat.GetFloat("_Cull"), 0.01f);
        Assert.IsFalse(mat.IsKeywordEnabled("_ALPHATEST_ON") && mat.GetFloat("_AlphaClip") > 0.5f);

        const string texAssetPath = TexFolder + "/shield_of_imperial_warlord_zombie_t00_sh.png";
        Texture2D readable = LoadPixelsFromAssetOrDisk(texAssetPath);
        try
        {
            Assert.AreEqual(0, L2WeaponShieldMaterial.CountPixelsWithAlpha(readable, 255),
                "Diffuse is not a masked cutout texture (no alpha=255 coverage islands)");
            float coverage = L2WeaponShieldMaterial.EstimateAlbedoCoverageAfterAlphaClip(readable, 160);
            Assert.GreaterOrEqual(coverage, 0f, "Could not sample texture pixels");
            Assert.Less(coverage, 0.05f,
                "FinalBlend-style AlphaRef 160 would remove >95% of visible albedo (effectively invisible)");
        }
        finally
        {
            if (readable != null && !AssetDatabase.GetAssetPath(readable).Equals(texAssetPath, StringComparison.Ordinal))
                UnityEngine.Object.DestroyImmediate(readable);
        }
    }

    [Test]
    public void All_committed_shield_materials_match_twosided_and_cutout_tables()
    {
        string[] guids = AssetDatabase.FindAssets("t:Material", new[] { MatFolder });
        var failures = new List<string>();
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            string stem = Path.GetFileNameWithoutExtension(path);
            if (!stem.EndsWith("_sh", StringComparison.Ordinal))
                continue;

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null || mat.shader == null || mat.shader.name.IndexOf("ActorModulate2X", StringComparison.Ordinal) < 0)
                continue;

            if (!L2WeaponShieldMaterial.TryGetWeaponTwoSidedFlag(stem, out bool expectTwoSided))
            {
                failures.Add(stem + ": missing from ue2-weapon-twosided.tsv");
                continue;
            }

            if (!L2WeaponShieldMaterial.TryGetCutoutAlphaRef(stem, out int cutoutAlphaRef))
            {
                failures.Add(stem + ": missing from ue2-weapon-shield-cutout.tsv");
                continue;
            }

            float expectCull = L2TwoSidedMaterials.CullFor(expectTwoSided);
            if (Mathf.Abs(mat.GetFloat("_Cull") - expectCull) > 0.01f)
                failures.Add(stem + ": _Cull=" + mat.GetFloat("_Cull") + " expected " + expectCull);

            bool expectClip = L2WeaponShieldMaterial.ShieldNeedsCutout(cutoutAlphaRef);
            bool hasClip = mat.IsKeywordEnabled("_ALPHATEST_ON") && mat.GetFloat("_AlphaClip") > 0.5f;
            if (expectClip != hasClip)
                failures.Add(stem + ": cutout on=" + hasClip + " expected " + expectClip);
            else if (expectClip && Mathf.Abs(mat.GetFloat("_Cutoff") - L2WeaponShieldMaterial.CutoffForAlphaRef(cutoutAlphaRef)) > 0.002f)
                failures.Add(stem + ": _Cutoff=" + mat.GetFloat("_Cutoff") + " expected ref " + cutoutAlphaRef);
        }

        Assert.IsEmpty(failures, "Shield material flag drift:\n" + string.Join("\n", failures));
    }

    /// <summary>Asset textures are often non-readable; decode the on-disk PNG instead.</summary>
    static Texture2D LoadPixelsFromAssetOrDisk(string assetPath)
    {
        Texture2D assetTex = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        if (assetTex != null && assetTex.isReadable)
            return assetTex;

        string full = Path.GetFullPath(assetPath);
        Assert.IsTrue(File.Exists(full), "Missing texture file for pixel probe: " + full);
        var decoded = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        Assert.IsTrue(decoded.LoadImage(File.ReadAllBytes(full)), "LoadImage failed for " + full);
        return decoded;
    }
}