using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #3538 — Oren_HEV_S.O_E_GDS_Main bare oren_hev_t textures with retail bAlphaTexture must evaluate
/// and serialize as alpha cutout (same mechanism as #2605 / #2614).
/// </summary>
public sealed class Issue3538ElvenVillageArchAlphaEditModeTests
{
    const string Package = "oren_hev_t";
    const float Cutoff127 = 0.49803922f;

    static readonly string[] AlphaArchitectureTextures =
    {
        "elf_vi_002",
        "elf_vi_006",
        "elf_vi_022",
        "elf_vi_025",
        "elf_vi_026",
        "elf_vi_034",
    };

    [Test]
    public void Plain_texture_flags_table_lists_oren_hev_alpha_architecture_textures()
    {
        foreach (string tex in AlphaArchitectureTextures)
        {
            Assert.IsTrue(
                L2Ue2PlainTextureFlags.TryGetAlphaCutout(Package, tex, out bool cutout) && cutout,
                Package + "." + tex + " must have bMasked or bAlphaTexture in ue2-world-texture-flags.tsv");
        }
    }

    [Test]
    public void BareCommittedWorldTexture_oren_hev_alpha_architecture_sets_AlphaTest_127()
    {
        foreach (string tex in AlphaArchitectureTextures)
        {
            L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.BareCommittedWorldTexture(Package, tex);
            Assert.IsTrue(eval.AlphaTest, tex + " bare eval must enable AlphaTest");
            Assert.AreEqual(127, eval.AlphaRef, tex + " AlphaRef");
        }
    }

    [TestCase("Assets/Resources/Data/Textures/oren_hev_t/Materials/elf_vi_002.mat")]
    [TestCase("Assets/Resources/Data/Textures/oren_hev_t/Materials/elf_vi_006.mat")]
    [TestCase("Assets/Resources/Data/Textures/oren_hev_t/Materials/elf_vi_022.mat")]
    [TestCase("Assets/Resources/Data/Textures/oren_hev_t/Materials/elf_vi_025.mat")]
    [TestCase("Assets/Resources/Data/Textures/oren_hev_t/Materials/elf_vi_026.mat")]
    [TestCase("Assets/Resources/Data/Textures/oren_hev_t/Materials/elf_vi_034.mat")]
    public void Committed_oren_hev_bare_materials_are_alpha_cutout(string assetPath)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        Assert.IsNotNull(mat, assetPath);
        Assert.IsTrue(L2Ue2MaterialApply.MaterialHasCommittedAlphaTest(mat), assetPath);
        Assert.IsTrue(
            L2Ue2MaterialApply.TryGetAlphaClipThreshold(mat, out float threshold)
                && threshold >= Cutoff127 - 0.02f,
            assetPath + " cutoff");
        Assert.Greater(mat.renderQueue, 2000, assetPath + " queue");
    }

    [Test]
    public void O_E_GDS_Main_slot_elf_vi_002_is_bare_texture_role_not_shader()
    {
        Assert.IsTrue(
            L2StaticMeshCommittedMatBinding.IsBareCommittedWorldTextureSlot("elf_vi_002"),
            "GDS_Main slot 16 is retail bare Texture");
        Assert.IsFalse(
            L2TwoSidedMaterials.TryGetPackageProps(Package, "elf_vi_002", out _),
            "bare slot must not have Shader props row");
    }
}