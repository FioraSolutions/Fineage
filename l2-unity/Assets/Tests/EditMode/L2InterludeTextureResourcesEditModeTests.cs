using System.IO;
using Fineage.TerrainBsp;
using NUnit.Framework;
using UnityEngine;

public class L2InterludeTextureResourcesEditModeTests
{
    [Test]
    public void LoginVista_NSun0_qualified_skin_resolves_and_loads_from_l2_skies()
    {
        string assets = Application.dataPath;
        string json = File.ReadAllText(
            Path.Combine(assets, "Resources/Data/Maps/l2_lobby/Meta/LoginVista.json"));
        L2LoginVistaFile vista = L2LoginVistaPose.Parse(json);
        string skin = vista.skySun.skin;
        Assert.AreEqual(L2InterludeTextureReference.QualifiedNsun0Skin, skin);
        string path = L2InterludeTextureResources.ResourcesPath(skin);
        Assert.AreEqual("Data/Textures/l2_skies/Sun01", path);
        Texture2D texture = L2InterludeTextureResources.LoadTexture(skin);
        Assert.IsNotNull(texture);
    }

    [Test]
    public void Zone_render_lens_flare_qualified_ref_loads_from_l2_skies()
    {
        const string reference = "l2_skies.FlareSet.Flare01";
        string path = L2InterludeTextureResources.ResourcesPath(reference);
        Assert.AreEqual("Data/Textures/l2_skies/Flare01", path);
        Texture2D texture = L2InterludeTextureResources.LoadTexture(reference);
        Assert.IsNotNull(texture);
    }

    [Test]
    public void L2_Skies_package_alias_normalizes_to_l2_skies_resources_folder()
    {
        const string reference = "L2_Skies.FlareSet.Sun01";
        string path = L2InterludeTextureResources.ResourcesPath(reference);
        Assert.AreEqual("Data/Textures/l2_skies/Sun01", path);
    }

    [Test]
    public void Import_ref_without_qualified_chain_is_rejected()
    {
        Assert.Throws<System.ArgumentException>(
            () => L2InterludeTextureResources.ResourcesPath("import:Engine:Texture:Sun01"));
        Assert.Throws<System.ArgumentException>(
            () => L2BspPolyFlags.IsBrushTextureRenderable("import:Engine:Texture:Sun01"));
    }

    [Test]
    public void L2_ETC_Textures_without_dot_is_not_brush_renderable_and_does_not_throw()
    {
        Assert.IsFalse(L2BspPolyFlags.IsBrushTextureRenderable("L2_ETC_Textures"));
    }

    [Test]
    public void Single_segment_token_does_not_parse_as_qualified_storage_ref()
    {
        Assert.IsFalse(L2InterludeTextureReference.TryParseStorageFolderAndLeaf("L2_ETC_Textures", out _, out _));
        Assert.IsFalse(L2InterludeTextureReference.IsSkyTexturesStorageReference("notqualified"));
    }

    [Test]
    public void Missing_texture_throws_with_reference_and_resources_path()
    {
        const string reference = "l2_skies.FlareSet.__missing_texture_fixture__";
        FileNotFoundException ex = Assert.Throws<FileNotFoundException>(
            () => L2InterludeTextureResources.LoadTexture(reference));
        StringAssert.Contains(reference, ex.Message);
        StringAssert.Contains("Data/Textures/l2_skies/__missing_texture_fixture__", ex.Message);
    }
}