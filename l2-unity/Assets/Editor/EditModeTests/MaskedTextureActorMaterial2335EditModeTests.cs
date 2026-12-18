using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2335: plain UE2 Texture skins with bMasked (Sentry a_guard_FDarkElf_m00_t00_b01, cloak/back)
/// must be alpha cutout even though they have no Shader props and the name does not imply cutout.
/// </summary>
public class MaskedTextureActorMaterial2335EditModeTests
{
    static string Mat(string pkg, string name) =>
        Path.Combine(Application.dataPath, "Resources/Data/SysTextures", pkg, "Materials", name + ".mat");

    [Test]
    public void OriginalMaskedTable_lists_sentry_body_b01()
    {
        Assert.IsTrue(L2ActorMaterialSetup.IsOriginalMaskedTexture("a_guard_FDarkElf_m00_t00_b01"));
        Assert.IsTrue(L2ActorMaterialSetup.IsOriginalMaskedTexture("a_guard_FDarkelf_m00_t00_b01"));
    }

    [Test]
    public void Resolve_masked_plain_texture_without_props_is_cutout()
    {
        var empty = new Dictionary<string, string>();
        var r = L2ActorMaterialSetup.Resolve("a_guard_FDarkElf_m00_t00_b01", empty);
        Assert.AreEqual(L2ActorMaterialSetup.SurfaceMode.AlphaCutout, r.mode, r.detail);
        Assert.IsFalse(L2ActorMaterialSetup.NamingImpliesCutout("a_guard_FDarkElf_m00_t00_b01"));
    }

    [Test]
    public void Resolve_unmasked_body_without_props_stays_opaque()
    {
        var empty = new Dictionary<string, string>();
        var r = L2ActorMaterialSetup.Resolve("a_guard_MHuman_m00_t00_b01", empty);
        Assert.AreEqual(L2ActorMaterialSetup.SurfaceMode.OpaqueBody, r.mode, r.detail);
    }

    [Test]
    public void Committed_sentry_b01_material_has_alpha_test()
    {
        string path = Mat("LineageNpcsTex", "a_guard_FDarkelf_m00_t00_b01");
        Assert.IsTrue(File.Exists(path), path);
        string text = File.ReadAllText(path);
        StringAssert.Contains("_ALPHATEST_ON", text);
        StringAssert.Contains("- _AlphaClip: 1", text);
    }
}
