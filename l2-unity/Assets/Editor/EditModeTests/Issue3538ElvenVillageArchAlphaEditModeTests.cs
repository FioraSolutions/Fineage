using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #3538 Elven Village arch decals: retail <c>O_E_GDS_Main</c> slots reference plain
/// <c>Texture'oren_hev_t.elf_vi_*'</c> while cutout/blend is defined on sibling
/// <c>Shader</c> rows (<c>elf_vi_0002</c>, …) with Diffuse+Opacity on the same texture.
/// </summary>
public sealed class Issue3538ElvenVillageArchAlphaEditModeTests
{
    const string OrenPkg = "oren_hev_t";
    const string GodadPkg = "godad_catacomb_t";
    const float Cutoff127 = 0.49803922f;

    static readonly string[] OrenBareDecalTextures =
    {
        "elf_vi_002", "elf_vi_006", "elf_vi_022", "elf_vi_025", "elf_vi_026", "elf_vi_034",
    };

    static readonly string[] OrenOpacityShaderByTexture =
    {
        "elf_vi_0002", "elf_vi_0006", "efl_vi_022_shader", "elf_vi_025_shader", "elf_vi_026_shader", "elf_vi_034_shader",
    };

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
            "retail StaticMesh props bind Texture, not Shader object name");
        Assert.IsFalse(
            L2TwoSidedMaterials.TryGetPackageProps(OrenPkg, "elf_vi_002", out _),
            "bare slot must not have Shader props row");
    }

    [Test]
    public void Oren_elf_vi_002_texture_has_plain_utx_flags_not_masked()
    {
        Assert.IsTrue(L2Ue2PlainTextureFlags.TryHasTableRow(OrenPkg, "elf_vi_002"));
        Assert.IsFalse(L2Ue2PlainTextureFlags.TryGetMaskedCutout(OrenPkg, "elf_vi_002", out bool cutout) && cutout);
        Assert.IsFalse(L2Ue2PlainTextureFlags.TryGetBareAlphaBlend(OrenPkg, "elf_vi_002", out bool blend) && blend);
    }

    [TestCase("Assets/Resources/Data/Textures/oren_hev_t/Materials/elf_vi_002.mat")]
    public void Oren_elf_vi_002_committed_mat_is_not_alpha_cutout(string assetPath)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        Assert.IsNotNull(mat, assetPath);
        Assert.IsFalse(L2Ue2MaterialApply.MaterialHasCommittedAlphaTest(mat), assetPath);
    }

    [TestCaseSource(nameof(OrenBareDecalTextures))]
    public void Oren_bare_decals_upgrade_to_opacity_shader_chain(string bareTexture)
    {
        int i = System.Array.IndexOf(OrenBareDecalTextures, bareTexture);
        string shaderName = OrenOpacityShaderByTexture[i];
        Assert.IsTrue(
            L2TwoSidedMaterials.TryGetOpacityShaderForBareTexture(OrenPkg, bareTexture, out string mapped)
                && mapped == shaderName,
            bareTexture + " → " + shaderName);

        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.BareCommittedWorldTexture(OrenPkg, bareTexture);
        Assert.IsFalse(eval.AlphaTest, bareTexture + " must not AlphaTest via paired " + shaderName);
        Assert.IsTrue(L2Ue2MaterialApply.IsBlended(eval), bareTexture + " OB_Normal Opacity blend");
        Assert.IsTrue(eval.TwoSided, shaderName + " TwoSided");
    }
}