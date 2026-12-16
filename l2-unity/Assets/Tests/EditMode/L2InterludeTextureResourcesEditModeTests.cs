using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

public class L2InterludeTextureResourcesEditModeTests
{
    [Test]
    public void Engine_Sun01_resolves_and_loads_from_Engine_folder()
    {
        const string reference = "Engine.Sun01";
        string path = L2InterludeTextureResources.ResourcesPath(reference);
        Assert.AreEqual("Data/Textures/Engine/Sun01", path);
        Texture2D texture = L2InterludeTextureResources.LoadTexture(reference);
        Assert.IsNotNull(texture);
    }

    [Test]
    public void Engine_Flare01_resolves_and_loads_from_Engine_folder()
    {
        const string reference = "Engine.Flare01";
        string path = L2InterludeTextureResources.ResourcesPath(reference);
        Assert.AreEqual("Data/Textures/Engine/Flare01", path);
        Texture2D texture = L2InterludeTextureResources.LoadTexture(reference);
        Assert.IsNotNull(texture);
    }

    [Test]
    public void Missing_texture_throws_with_reference_and_resources_path()
    {
        const string reference = "Engine.__missing_texture_fixture__";
        string path = L2InterludeTextureResources.ResourcesPath(reference);
        FileNotFoundException ex = Assert.Throws<FileNotFoundException>(
            () => L2InterludeTextureResources.LoadTexture(reference));
        StringAssert.Contains(reference, ex.Message);
        StringAssert.Contains("Resources/" + path, ex.Message);
    }
}