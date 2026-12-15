using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2274: BSP brushes can reference a UE2 Shader object (Oren_DEV_T.Iron_net_1),
/// not a Texture. The brush bake must resolve such a reference through its props
/// chain (Diffuse = Iron_net) instead of falling back to gray, and must throw
/// when neither a material nor a chain diffuse exists.
/// </summary>
public sealed class BspShaderTextureChainEditModeTests
{
    static Dictionary<string, string> Props(string name, string body) =>
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { [name] = body };

    [Test]
    public void Shader_reference_resolves_to_its_diffuse_texture()
    {
        var props = Props("Iron_net_1",
            "Diffuse = Texture'Iron_net'\nOpacity = Texture'Iron_net'\n"
            + "OutputBlending = OB_Masked (1)\nTwoSided = true\nAlphaTest = false\nAlphaRef = 0\n");
        var eval = L2Ue2MaterialChain.Evaluate("Iron_net_1", props);
        Assert.AreEqual(0, eval.Errors.Count, string.Join("; ", eval.Errors));
        Assert.AreEqual("Iron_net", eval.DiffuseTexture);
        Assert.IsTrue(eval.AlphaTest, "OB_Masked must set AlphaTest");
        Assert.IsTrue(eval.TwoSided);
    }

    [Test]
    public void Iron_net_1_committed_props_resolve_to_Iron_net_texture()
    {
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string propsPath = Path.Combine(projectRoot, "Assets", "Resources", "Data", "Textures",
            "oren_dev_t", "Shader", "Iron_net_1.props.txt");
        Assert.IsTrue(File.Exists(propsPath), "missing committed props " + propsPath);
        var props = Props("Iron_net_1", File.ReadAllText(propsPath));
        var eval = L2Ue2MaterialChain.Evaluate("Iron_net_1", props);
        Assert.AreEqual(0, eval.Errors.Count, string.Join("; ", eval.Errors));
        Assert.AreEqual("Iron_net", eval.DiffuseTexture);
        Assert.IsTrue(File.Exists(Path.Combine(projectRoot, "Assets", "Resources", "Data", "Textures",
            "oren_dev_t", "Iron_net.png")), "Iron_net.png missing next to its props");
    }

    [Test]
    public void Committed_texture_index_resolves_the_chain_diffuse_uniquely()
    {
        string indexPath = Path.Combine(Application.dataPath, "..",
            "Assets/StreamingAssets/Data/Meta/Materials/ue2-texture-index.tsv");
        indexPath = Path.GetFullPath(indexPath);
        var names = new List<string>();
        var packages = new List<string>();
        var paths = new List<string>();
        L2Ue2MaterialApply.LoadIndex(indexPath, names, packages, paths);
        var errors = new List<string>();
        string picked = L2Ue2MaterialApply.PickTexturePath(names, packages, paths, "Iron_net", errors, "Iron_net_1");
        Assert.AreEqual("Data/Textures/oren_dev_t/Iron_net", picked, string.Join("; ", errors));
    }
}
