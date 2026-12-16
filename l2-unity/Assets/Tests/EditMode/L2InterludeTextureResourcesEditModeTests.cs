using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

public class L2InterludeTextureResourcesEditModeTests
{
    [SetUp]
    public void SetUp() => L2InterludeTextureExportIndex.ResetForTests();

    [Test]
    public void Engine_Sun01_resolves_and_loads_from_l2_skies_storage()
    {
        const string reference = "import:Engine:Texture:Sun01";
        string path = L2InterludeTextureResources.ResourcesPath(reference);
        Assert.AreEqual("Data/Textures/l2_skies/Sun01", path);
        Texture2D texture = L2InterludeTextureResources.LoadTexture(reference);
        Assert.IsNotNull(texture);
    }

    [Test]
    public void Engine_Flare01_resolves_and_loads_from_l2_skies_storage()
    {
        const string reference = "Engine.Flare01";
        string path = L2InterludeTextureResources.ResourcesPath(reference);
        Assert.AreEqual("Data/Textures/l2_skies/Flare01", path);
        Texture2D texture = L2InterludeTextureResources.LoadTexture(reference);
        Assert.IsNotNull(texture);
    }

    [Test]
    public void Engine_DefaultTexture_resolves_and_loads_from_Engine_u_storage()
    {
        const string reference = "Engine.DefaultTexture";
        string path = L2InterludeTextureResources.ResourcesPath(reference);
        Assert.AreEqual("Data/Textures/Engine/DefaultTexture", path);
        Texture2D texture = L2InterludeTextureResources.LoadTexture(reference);
        Assert.IsNotNull(texture);
    }

    [Test]
    public void Missing_texture_throws_with_reference_and_resources_path()
    {
        const string reference = "Engine.__missing_texture_fixture__";
        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(
            () => L2InterludeTextureResources.ResourcesPath(reference));
        StringAssert.Contains(reference, ex.Message);
    }
}