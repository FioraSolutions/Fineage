#if UNITY_EDITOR
using NUnit.Framework;

/// <summary>
/// Alpha-cutout world textures (bridge bars, NPC hair cards) must use the DXT5 rule,
/// not BC7 from the opaque world-map/world-character rules (#1520 regression).
///
/// <para>
/// Rule selection reads the alpha of the actual texels through <see cref="SourceAlpha"/>; there is no
/// caller-supplied "has alpha" argument any more (#2211), so these tests assert the real files.
/// </para>
/// </summary>
public sealed class WorldAlphaCutoutImportEditModeTests
{
    const string BridgeBar = "Assets/Resources/Data/Textures/giran_port_t/Giran_port_bridgebar.png";
    const string ElfNpcFace = "Assets/Resources/Data/SysTextures/LineageNpcsTex/a_common_people_FElf_m00_t00_f.png";
    const string Splat = "Assets/Resources/Data/Textures/T_24_12/24_12_splat1.png";

    [Test]
    public void Bridgebar_matches_world_alpha_cutout_rule()
    {
        Assert.IsTrue(FineageAssetImportRules.SourceAlphaOf(BridgeBar), "bridge bar has no transparent texel");
        var rule = FineageAssetImportRules.ResolveTextureRule(BridgeBar);
        Assert.NotNull(rule);
        Assert.AreEqual("world-alpha-cutout", rule.id);
    }

    [Test]
    public void Splat_png_uses_terrain_splat_rule_not_alpha_cutout()
    {
        var rule = FineageAssetImportRules.ResolveTextureRule(Splat);
        Assert.NotNull(rule);
        Assert.AreEqual("terrain-splat", rule.id);
    }

    [Test]
    public void Elf_npc_face_with_alpha_uses_cutout_rule()
    {
        Assert.IsTrue(FineageAssetImportRules.SourceAlphaOf(ElfNpcFace), "elf NPC face has no transparent texel");
        var rule = FineageAssetImportRules.ResolveTextureRule(ElfNpcFace);
        Assert.NotNull(rule);
        Assert.AreEqual("world-alpha-cutout", rule.id);
    }
}
#endif
