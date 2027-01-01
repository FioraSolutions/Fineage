using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

public sealed class Ue2ShaderPropsOpacityEditModeTests
{
    [Test]
    public void Analyze_elf_vi_0002_does_not_classify_opacity_as_masked_cutout()
    {
        string path = Path.Combine(
            Application.dataPath,
            "Resources/Data/Textures/oren_hev_t/Shader/elf_vi_0002.props.txt");
        Assert.IsTrue(File.Exists(path), path);
        var props = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase)
        {
            { "elf_vi_0002", path },
        };
        L2Ue2ShaderProps.PropsInfo info = L2Ue2ShaderProps.Analyze("elf_vi_0002", props);
        Assert.AreNotEqual(L2Ue2ShaderProps.RenderMode.MaskedCutout, info.mode);
        Assert.IsFalse(info.alphaTest);
    }
}