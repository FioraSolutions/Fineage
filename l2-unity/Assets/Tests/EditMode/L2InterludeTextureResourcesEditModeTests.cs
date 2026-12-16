using System.IO;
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
        Assert.AreEqual("l2_skies.FlareSet.Sun01", skin);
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
    public void Import_ref_without_qualified_chain_is_rejected()
    {
        Assert.Throws<System.ArgumentException>(
            () => L2InterludeTextureResources.ResourcesPath("import:Engine:Texture:Sun01"));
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