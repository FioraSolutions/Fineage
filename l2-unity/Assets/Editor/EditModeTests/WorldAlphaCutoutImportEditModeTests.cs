#if UNITY_EDITOR
using NUnit.Framework;

/// <summary>
/// A world texture is cutout exactly when its source has a transparent texel; when it does not, BC7
/// from the opaque world rules is correct (#1520, #2211).
///
/// <para>
/// Two of these cases used to assert the opposite. <c>Giran_port_bridgebar.png</c> and
/// <c>a_common_people_FElf_m00_t00_f.png</c> are RGB PNGs with no alpha channel at all, and the metas
/// in dev already carry BC7 (25), not DXT5 (12) — the test was pinned to a rule the importer never
/// produced. Rule selection now reads the texels through <see cref="SourceAlpha"/>, so the fixture has
/// to be a texture that really is cutout.
/// </para>
/// </summary>
public sealed class WorldAlphaCutoutImportEditModeTests
{
    // Really transparent (FCutout dwarven battle armour) and really opaque (RGB bridge bar, RGB elf face).
    const string CutoutDwarfArmour = "Assets/Resources/Data/SysTextures/FDarkElf/FDarkElf_m001_t03_m00_bh.png";
    const string OpaqueBridgeBar = "Assets/Resources/Data/Textures/giran_port_t/Giran_port_bridgebar.png";
    const string OpaqueElfNpcFace = "Assets/Resources/Data/SysTextures/LineageNpcsTex/a_common_people_FElf_m00_t00_f.png";
    const string OpaqueSplat = "Assets/Resources/Data/Textures/T_24_12/24_12_splat1.png";

    [Test]
    public void Transparent_world_texture_uses_alpha_cutout_rule()
    {
        Assert.IsTrue(FineageAssetImportRules.SourceAlphaOf(CutoutDwarfArmour), "fixture has no transparent texel");
        var rule = FineageAssetImportRules.ResolveTextureRule(CutoutDwarfArmour);
        Assert.NotNull(rule);
        Assert.AreEqual("world-alpha-cutout", rule.id);
    }

    [Test]
    public void Opaque_bridge_bar_does_not_use_alpha_cutout_rule()    {
        // RGB, no alpha channel: asking for DXT5 here drops the texture on the wrong rule.
        Assert.IsFalse(FineageAssetImportRules.SourceAlphaOf(OpaqueBridgeBar), "bridge bar is not RGB");
        var rule = FineageAssetImportRules.ResolveTextureRule(OpaqueBridgeBar);
        Assert.NotNull(rule);
        Assert.AreEqual("world-map", rule.id);
    }

    [Test]
    public void Opaque_splat_uses_terrain_splat_rule_not_alpha_cutout()
    {
        var rule = FineageAssetImportRules.ResolveTextureRule(OpaqueSplat);
        Assert.NotNull(rule);
        Assert.AreEqual("terrain-splat", rule.id);
    }

    [Test]
    public void Opaque_elf_npc_face_does_not_use_alpha_cutout_rule()
    {
        Assert.IsFalse(FineageAssetImportRules.SourceAlphaOf(OpaqueElfNpcFace), "elf face is not RGB");
        var rule = FineageAssetImportRules.ResolveTextureRule(OpaqueElfNpcFace);
        Assert.NotNull(rule);
        Assert.AreEqual("world-character", rule.id);
    }
}
#endif
