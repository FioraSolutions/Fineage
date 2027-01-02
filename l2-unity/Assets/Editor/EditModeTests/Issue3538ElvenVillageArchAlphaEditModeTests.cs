using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #3538 / retail plain UTexture flags: <c>bMasked</c> = hard cutout; <c>bAlphaTexture</c> alone =
/// bare alpha blend (not AlphaTest). Uses real <c>run8-utx-dumps</c> catalog rows until
/// <c>oren_hev_t.utx</c> is dumped on Mac.
/// </summary>
public sealed class Issue3538ElvenVillageArchAlphaEditModeTests
{
    const string GodadPkg = "godad_catacomb_t";
    const float Cutoff127 = 0.49803922f;

    [Test]
    public void Godad_cataking_light001_bMasked_is_cutout_not_alpha_blend()
    {
        const string tex = "cataking_light001";
        Assert.IsTrue(L2Ue2PlainTextureFlags.TryHasTableRow(GodadPkg, tex));
        Assert.IsTrue(L2Ue2PlainTextureFlags.TryGetMaskedCutout(GodadPkg, tex, out bool cutout) && cutout);
        Assert.IsFalse(L2Ue2PlainTextureFlags.TryGetBareAlphaBlend(GodadPkg, tex, out bool blend) && blend);

        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.BareCommittedWorldTexture(GodadPkg, tex);
        Assert.IsTrue(eval.AlphaTest);
        Assert.AreEqual(127, eval.AlphaRef);
        Assert.IsFalse(L2Ue2MaterialApply.IsBlended(eval));
    }

    [Test]
    public void Godad_cata_room_deco_f01_bAlphaTexture_is_blend_not_cutout()
    {
        const string tex = "godad_cata_room_deco_f01";
        Assert.IsTrue(L2Ue2PlainTextureFlags.TryHasTableRow(GodadPkg, tex));
        Assert.IsFalse(L2Ue2PlainTextureFlags.TryGetMaskedCutout(GodadPkg, tex, out bool cutout) && cutout);
        Assert.IsTrue(L2Ue2PlainTextureFlags.TryGetBareAlphaBlend(GodadPkg, tex, out bool blend) && blend);

        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.BareCommittedWorldTexture(GodadPkg, tex);
        Assert.IsFalse(eval.AlphaTest);
        Assert.IsTrue(L2Ue2MaterialApply.IsBlended(eval));
    }

    [TestCase("Assets/Resources/Data/Textures/godad_catacomb_t/Materials/cataking_light001.mat")]
    public void Committed_bMasked_bare_material_is_alpha_cutout(string assetPath)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        Assert.IsNotNull(mat, assetPath);
        Assert.IsTrue(L2Ue2MaterialApply.MaterialHasCommittedAlphaTest(mat), assetPath);
        Assert.IsTrue(
            L2Ue2MaterialApply.TryGetAlphaClipThreshold(mat, out float threshold)
                && threshold >= Cutoff127 - 0.02f,
            assetPath + " cutoff");
    }

    [Test]
    public void O_E_GDS_Main_slot_elf_vi_002_is_bare_texture_role_not_shader()
    {
        Assert.IsTrue(
            L2StaticMeshCommittedMatBinding.IsBareCommittedWorldTextureSlot("elf_vi_002"),
            "GDS_Main slot 16 is retail bare Texture");
        Assert.IsFalse(
            L2TwoSidedMaterials.TryGetPackageProps("oren_hev_t", "elf_vi_002", out _),
            "bare slot must not have Shader props row");
    }

    [Test]
    public void Oren_hev_t_elf_vi_002_has_no_flags_row_until_utx_dump()
    {
        Assert.IsFalse(
            L2Ue2PlainTextureFlags.TryHasTableRow("oren_hev_t", "elf_vi_002"),
            "Run ExportPackageProperties on oren_hev_t.utx on Mac, rebuild ue2-world-texture-flags.tsv");
    }
}