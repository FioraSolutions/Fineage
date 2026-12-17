using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The login and world foliage is drawn by the one leaf shader
/// (<see cref="L2Ue2MaterialApply.TreeLeafShaderName"/>), after
/// <see cref="L2Ue2MaterialRuntime"/> runs the same <see cref="L2Ue2MaterialApply.Apply"/>
/// the game uses. A mismatch between AlphaRef, the shader's clip property and the
/// mip-coverage reference makes a crown vanish at ordinary viewing distance (mips
/// were rebuilt against AlphaRef while a second leaf Shader Graph still clipped at 0.49).
/// These tests re-run that path over every such leaf material that has props, and
/// fail naming the material and the field. They never write the asset.
/// </summary>
public sealed class Ue2LeafRenderPathEditModeTests
{
    const string TexturesRoot = "Assets/Resources/Data/Textures";

    [Test]
    public void Leaf_materials_match_the_runtime_apply_path()
    {
        string[] guids = AssetDatabase.FindAssets("t:Material", new[] { TexturesRoot });
        int checkedMaterials = 0;
        int visibleTextures = 0;
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var source = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (source == null || !IsLeafMaterialUnderTest(source))
                continue;

            bool hasProps = L2TwoSidedMaterials.TryGetChainProps(source, out string name, out string package,
                out IReadOnlyDictionary<string, string> props);
            if (!hasProps)
            {
                // UE2 shader objects are the *_1 assets. The baseless copy is not
                // driven by the runtime and is not this guard.
                if (source.name.EndsWith("_1"))
                    Assert.Fail("leaf material " + source.name + " (" + path + ") has no UE2 props");
                continue;
            }

            L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(name, props);
            string id = "material " + name + " (" + path + ", shader " + source.shader.name + ")";
            Assert.AreEqual(0, eval.Errors.Count, id + " props evaluation: " + string.Join("; ", eval.Errors));

            var instance = new Material(source);
            try
            {
                L2Ue2MaterialApply.Apply(instance, eval, 0f, _ => null, package);

                Assert.IsTrue(L2Ue2MaterialApply.IsLeafShader(instance.shader),
                    id + ": Apply must not replace the bound leaf shader (now "
                    + (instance.shader != null ? instance.shader.name : "<null>") + ")");

                Assert.AreEqual(L2Ue2MaterialApply.RenderQueueFor(eval), instance.renderQueue,
                    id + ": queue must follow blend, then alpha test");
                Assert.AreEqual(L2Ue2MaterialApply.RenderTypeFor(eval), instance.GetTag("RenderType", false),
                    id + ": RenderType tag must follow the same rule as the queue");

                Assert.AreEqual(L2TwoSidedMaterials.CullFor(eval.TwoSided), instance.GetFloat("_Cull"), 0.001f,
                    id + ": _Cull must come from Shader.TwoSided only");

                if (eval.AlphaTest)
                {
                    Assert.IsTrue(eval.HasAlphaRef, id + ": AlphaTest=true without AlphaRef");
                    float want = eval.AlphaRef / 255f;
                    Assert.IsTrue(L2Ue2MaterialApply.TryGetAlphaClipThreshold(instance, out float got),
                        id + ": shader has AlphaTest but no clip-threshold property after Apply");
                    Assert.AreEqual(want, got, 1e-5f,
                        id + ": clip threshold must be AlphaRef/255, not the shader default 0.5 / 0.49");
                    // TreeLeafModulate2X clips in the shader body; _ALPHATEST_ON
                    // is a URP material keyword only when the shader actually exposes it.
                    if (ShaderHasKeyword(instance.shader, "_ALPHATEST_ON"))
                    {
                        Assert.IsTrue(instance.IsKeywordEnabled("_ALPHATEST_ON"),
                            id + ": _ALPHATEST_ON must be on for an AlphaTest leaf");
                    }

                    if (TrySamplePassingFraction(instance, got, out float passing, out string texturePath))
                    {
                        Assert.Greater(passing, 0f,
                            id + ": texture " + texturePath + " would be fully invisible at clip "
                            + got + " (AlphaRef " + eval.AlphaRef + ")");
                        visibleTextures++;
                    }

                    if (!string.IsNullOrEmpty(eval.DiffuseTexture))
                    {
                        string textureName = L2Ue2MaterialChain.ShortName(eval.DiffuseTexture);
                        string texPath = FindTexturePath(textureName);
                        if (texPath != null && L2AlphaTestReferenceIndex.TryGet(texPath, out float mipRef))
                        {
                            Assert.AreEqual(want, mipRef, 1e-5f,
                                id + ": mip coverage reference of " + texPath
                                + " must equal the shader clip (AlphaRef/255), otherwise distant mips vanish");
                        }
                    }
                }

                checkedMaterials++;
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        Assert.Greater(checkedMaterials, 0, "expected leaf materials with props under " + TexturesRoot);
        Assert.Greater(visibleTextures, 0,
            "expected at least one readable leaf texture with texels that pass the AlphaRef clip");
    }

    /// <summary>
    /// The committed leaf .mat is a cache of Apply, not a second truth: cull, clip, blend,
    /// ZWrite and queue serialized in the asset equal what Apply writes from the props.
    /// </summary>
    [Test]
    public void Committed_leaf_materials_equal_the_apply_output()
    {
        int checkedMaterials = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { TexturesRoot }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var source = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (source == null || !IsLeafMaterialUnderTest(source))
                continue;
            if (!L2TwoSidedMaterials.TryGetChainProps(source, out string name, out string package,
                    out IReadOnlyDictionary<string, string> props))
                continue;
            L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(name, props);
            var instance = new Material(source);
            try
            {
                L2Ue2MaterialApply.Apply(instance, eval, 0f, _ => null, package);
                string id = "material " + name + " (" + path + ")";
                foreach (string prop in new[] { "_Cull", "_Cutoff", "_SrcBlend", "_DstBlend", "_ZWrite", L2Ue2MaterialApply.TreatAsTwoSidedProperty })
                {
                    Assert.AreEqual(instance.GetFloat(prop), source.GetFloat(prop), 1e-5f,
                        id + ": committed " + prop + " differs from Apply; run L2/World/Trees/Rebake leaf materials from UE2 props");
                }
                Assert.AreEqual(instance.renderQueue, source.renderQueue, id + ": committed render queue differs from Apply");
                Assert.AreEqual(instance.GetTag("RenderType", false), source.GetTag("RenderType", false),
                    id + ": committed RenderType differs from Apply");
                checkedMaterials++;
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }
        Assert.Greater(checkedMaterials, 0, "expected leaf materials with props under " + TexturesRoot);
    }

    /// <summary>Bark is a bare UE2 UTexture: Apply gives one-sided opaque, and the committed bark .mat agrees.</summary>
    [Test]
    public void Bark_materials_are_bare_textures_through_apply()
    {
        int checkedMaterials = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { TexturesRoot }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var source = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (source == null || source.shader == null || source.shader.name != "L2/World/TreeModulate2X")
                continue;
            var instance = new Material(source);
            try
            {
                string id = "bark " + source.name + " (" + path + ")";
                string pkg = L2StaticMeshMaterialRole.PackageFromResourcesPath(path);
                Assert.IsNotNull(pkg, id + ": cannot derive texture package from asset path");
                L2Ue2MaterialApply.Apply(instance, L2Ue2MaterialChain.BareTexture(source.name), 0f, _ => null, pkg);
                Assert.AreEqual(L2TwoSidedMaterials.CullFor(false), instance.GetFloat("_Cull"), 0.001f, id + ": bare texture is one-sided");
                Assert.AreEqual((int)UnityEngine.Rendering.RenderQueue.Geometry, instance.renderQueue, id + ": bare texture is opaque");
                Assert.AreEqual(instance.GetFloat("_Cull"), source.GetFloat("_Cull"), 0.001f, id + ": committed _Cull differs from Apply");
                checkedMaterials++;
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }
        Assert.Greater(checkedMaterials, 0, "expected bark materials on L2/World/TreeModulate2X under " + TexturesRoot);
    }

    static bool TrySamplePassingFraction(Material material, float cutoff, out float passing, out string texturePath)
    {
        passing = 0f;
        texturePath = null;
        Texture tex = null;
        if (material.HasProperty("_BaseMap"))
            tex = material.GetTexture("_BaseMap");
        if (tex == null && material.HasProperty("_MainTex"))
            tex = material.GetTexture("_MainTex");
        if (tex == null)
            return false;
        texturePath = AssetDatabase.GetAssetPath(tex);
        if (string.IsNullOrEmpty(texturePath) || !texturePath.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase))
            return false;
        if (!File.Exists(texturePath))
            return false;

        var readable = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            if (!readable.LoadImage(File.ReadAllBytes(texturePath)))
                return false;
            Color32[] pixels = readable.GetPixels32();
            if (pixels.Length == 0)
                return false;
            int passed = 0;
            // D3D9 AlphaFunc GREATER: a texel lives when alpha > cutoff (byte compare via 0..1).
            float byteCutoff = cutoff * 255f;
            for (int i = 0; i < pixels.Length; i++)
            {
                if (pixels[i].a > byteCutoff)
                    passed++;
            }
            passing = passed / (float)pixels.Length;
            return true;
        }
        finally
        {
            Object.DestroyImmediate(readable);
        }
    }

    static bool IsLeafMaterialUnderTest(Material material)
    {
        return L2Ue2MaterialApply.IsLeafShader(material.shader);
    }

    static bool ShaderHasKeyword(Shader shader, string keyword)
    {
        if (shader == null)
            return false;
        UnityEngine.Rendering.LocalKeyword found = shader.keywordSpace.FindKeyword(keyword);
        return found.isValid;
    }

    static string FindTexturePath(string name)
    {
        foreach (string guid in AssetDatabase.FindAssets(name + " t:Texture2D", new[] { TexturesRoot }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (string.Equals(Path.GetFileNameWithoutExtension(path), name, System.StringComparison.OrdinalIgnoreCase))
                return path;
        }
        return null;
    }
}
