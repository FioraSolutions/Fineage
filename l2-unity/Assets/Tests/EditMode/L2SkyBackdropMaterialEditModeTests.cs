using System;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Login L2Sky NSun0 / Engine.Sun01 resource binding (#2123).</summary>
public class L2SkyBackdropMaterialEditModeTests
{
    [Test]
    public void Issue2123_NSun0_qualified_Sun01_loads_and_CreateSkySun_succeeds()
    {
        Shader shader = Shader.Find(L2SkyBackdropMaterial.ShaderName);
        Assert.IsNotNull(shader, L2SkyBackdropMaterial.ShaderName + " missing");

        Texture2D texture = L2InterludeTextureResources.LoadTexture(
            L2InterludeTextureReference.QualifiedNsun0Skin);
        Assert.IsNotNull(texture);

        Material material = L2SkyBackdropMaterial.CreateSkySun(texture);
        try
        {
            Assert.AreEqual("L2Sky_Engine.Sun01", material.name);
            Assert.AreEqual(L2SkyBackdropMaterial.ShaderName, material.shader.name);
            Assert.AreSame(texture, material.GetTexture("_BaseMap"));
            Assert.AreSame(texture, material.GetTexture("_OpacityMap"));
            Assert.AreEqual((int)RenderQueue.Transparent, material.renderQueue);
            Assert.AreEqual(3, material.GetInt("_L2SkyOrder"));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(material);
        }
    }

    [Test]
    public void CreateSkySun_fail_fast_when_texture_missing()
    {
        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(
            () => L2SkyBackdropMaterial.CreateSkySun(null));
        StringAssert.Contains("Engine.Sun01", ex.Message);
    }
}