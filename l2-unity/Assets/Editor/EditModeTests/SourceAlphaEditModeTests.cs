#if UNITY_EDITOR
using System.IO;
using NUnit.Framework;

/// <summary>
/// The source-alpha detector, asserted against the same fixture set as
/// <c>scripts/test_source_alpha.py</c> (#2211).
///
/// <para>
/// CI runs the Python checker and the Editor picks the import rule; if the two disagree about one file,
/// the checked-in meta and what Unity writes can never match. These tests pin C# to the shared set.
/// </para>
/// </summary>
public sealed class SourceAlphaEditModeTests
{
    // The shared fixture set. Keep in step with ALPHA_FIXTURES in scripts/test_source_alpha.py.
    const string OpaqueRgba = "Assets/Resources/Data/SysTextures/FDwarf/FDwarf_m005_t06_g.png";
    const string PaletteTrns = "Assets/Resources/Data/SysTextures/FDarkElf/FDarkElf_m010_t1005_b.png";
    const string RealTransparency = "Assets/Plugins/FMOD/images/AddIcon.png";
    const string NoAlpha = "Assets/Plugins/FMOD/images/SelectedAlt.png";

    [Test]
    public void Rgba_with_every_texel_opaque_has_no_transparent_texel()
    {
        // colorType 6 says the channel exists; the texels say it is not used. This is the file that
        // sent the import to DXT5 while BC7 was checked in.
        Assert.IsFalse(FineageAssetImportRules.SourceAlphaOf(OpaqueRgba));
    }

    [Test]
    public void Palette_png_with_trns_has_transparent_texels()
    {
        // colorType 3 carries its transparency in tRNS, which the header never mentions.
        Assert.IsTrue(FineageAssetImportRules.SourceAlphaOf(PaletteTrns));
    }

    [Test]
    public void Rgba_with_real_transparency_has_transparent_texels()
    {
        Assert.IsTrue(FineageAssetImportRules.SourceAlphaOf(RealTransparency));
    }

    [Test]
    public void Rgb_without_alpha_has_no_transparent_texel()
    {
        Assert.IsFalse(FineageAssetImportRules.SourceAlphaOf(NoAlpha));
    }

    [Test]
    public void Rule_selection_follows_the_detector_not_the_header()
    {
        Assert.AreEqual("world-character", FineageAssetImportRules.ResolveTextureRule(OpaqueRgba).id);
        Assert.AreEqual("world-alpha-cutout", FineageAssetImportRules.ResolveTextureRule(PaletteTrns).id);
    }

    [Test]
    public void Missing_source_fails_naming_the_path()
    {
        const string missing = "Assets/Resources/Data/SysTextures/__missing_fixture__.png";
        var ex = Assert.Throws<FileNotFoundException>(() => FineageAssetImportRules.SourceAlphaOf(missing));
        StringAssert.Contains("__missing_fixture__", ex.Message);
    }
}
#endif
