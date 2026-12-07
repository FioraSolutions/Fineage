using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The committed leaf <c>.mat</c> files are a cache of what the evaluator derives from the
/// UE2 props, not a second source of truth. When the two drift apart a crown renders one way
/// in a baked scene and another way after a runtime rebuild, which cannot be debugged from a
/// screenshot. These tests re-run the same evaluator and the same queue rule the runtime
/// uses over every speaking_tree_t leaf material that has a props dump, and fail naming the
/// material and the field. They never write; the fix for a failure is
/// <c>L2/World/Trees/Rebake leaf materials from UE2 props</c>.
/// </summary>
public sealed class Ue2MaterialPropsMatchEditModeTests
{
    const string LeafMaterialsRoot = "Assets/Resources/Data/Textures/speaking_tree_t/Materials";

    static Dictionary<string, string> LoadProps(out List<string> stems)
    {
        var props = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase);
        stems = new List<string>();
        Assert.IsTrue(Directory.Exists(LeafMaterialsRoot), "missing folder " + LeafMaterialsRoot);
        foreach (string file in Directory.GetFiles(LeafMaterialsRoot, "*.props.txt"))
        {
            string stem = Path.GetFileName(file);
            stem = stem.Substring(0, stem.Length - ".props.txt".Length);
            props[stem] = File.ReadAllText(file);
            stems.Add(stem);
        }
        return props;
    }

    [Test]
    public void Leaf_material_assets_match_their_props_evaluation()
    {
        Dictionary<string, string> props = LoadProps(out List<string> stems);
        int checkedMaterials = 0;
        foreach (string stem in stems)
        {
            string matPath = LeafMaterialsRoot + "/" + stem + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            Assert.IsNotNull(mat, "props " + stem + ".props.txt has no material at " + matPath);
            if (mat.shader == null || mat.shader.name != L2Ue2MaterialApply.TreeLeafShaderName)
                continue; // bark and other shaders are outside this guard

            L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(stem, props);
            string id = "material " + stem + " (" + matPath + ")";
            Assert.AreEqual(0, eval.Errors.Count, id + " props evaluation: " + string.Join("; ", eval.Errors));

            Assert.AreEqual(L2TwoSidedMaterials.CullFor(eval.TwoSided), mat.GetFloat("_Cull"), 0.001f,
                id + ": _Cull must come from Shader.TwoSided only");
            Assert.AreEqual(eval.ZWrite ? 1f : 0f, mat.GetFloat("_ZWrite"), 0.001f,
                id + ": _ZWrite must come from Shader.ZWrite");
            Assert.AreEqual((float)eval.SrcBlend, mat.GetFloat("_SrcBlend"), 0.001f,
                id + ": _SrcBlend must come from Shader.OutputBlending");
            Assert.AreEqual((float)eval.DstBlend, mat.GetFloat("_DstBlend"), 0.001f,
                id + ": _DstBlend must come from Shader.OutputBlending");
            Assert.AreEqual(eval.TreatAsTwoSided ? 1f : 0f,
                mat.GetFloat(L2Ue2MaterialApply.TreatAsTwoSidedProperty), 0.001f,
                id + ": TreatAsTwoSided is its own lighting flag");
            if (eval.AlphaTest)
            {
                Assert.IsTrue(eval.HasAlphaRef, id + ": AlphaTest=true without AlphaRef in " + stem + ".props.txt");
                Assert.AreEqual(eval.AlphaRef / 255f, mat.GetFloat("_Cutoff"), 1e-5f,
                    id + ": _Cutoff must be AlphaRef/255 (AlphaFunc GREATER)");
            }
            Assert.AreEqual(L2Ue2MaterialApply.RenderQueueFor(eval), mat.renderQueue,
                id + ": queue must follow blend, then alpha test");
            Assert.AreEqual(L2Ue2MaterialApply.RenderTypeFor(eval), mat.GetTag("RenderType", false),
                id + ": RenderType tag must follow the same rule as the queue");
            checkedMaterials++;
        }

        Assert.Greater(checkedMaterials, 0, "expected at least one leaf material with props at " + LeafMaterialsRoot);
    }

    /// <summary>
    /// Mip coverage is preserved against the AlphaRef the cutout materials test with, so
    /// the importer value and the material _Cutoff are the same byte.
    /// </summary>
    [Test]
    public void Mip_alpha_reference_equals_the_material_alpha_ref()
    {
        Dictionary<string, string> props = LoadProps(out List<string> stems);
        int checkedTextures = 0;
        foreach (string stem in stems)
        {
            L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(stem, props);
            if (!eval.AlphaTest || !eval.HasAlphaRef || string.IsNullOrEmpty(eval.DiffuseTexture))
                continue;
            string textureName = L2Ue2MaterialChain.ShortName(eval.DiffuseTexture);
            string texturePath = FindTexturePath(textureName);
            Assert.IsNotNull(texturePath, "material " + stem + ": texture " + textureName
                + " not found under Assets/Resources/Data/Textures");
            Assert.IsTrue(L2AlphaTestReferenceIndex.TryGet(texturePath, out float reference),
                "texture " + texturePath + " is used by cutout material " + stem + " but has no alpha reference");
            Assert.AreEqual(eval.AlphaRef / 255f, reference, 1e-5f,
                "texture " + texturePath + ": mip alpha reference must equal AlphaRef/255 of material " + stem);

            // Same public API FineageAssetImportRules writes. The dotted SerializedProperty
            // path "mipmapSettings.alphaTestReferenceValue" is null on Unity 6000.3
            // (the field is in the .meta; FindProperty does not see it), which is why
            // this test failed on leaf21.png — a texture used by Leaf21_1.props, not an
            // uncovered asset.
            var importer = AssetImporter.GetAtPath(texturePath) as TextureImporter;
            Assert.IsNotNull(importer, "no TextureImporter at " + texturePath);
            Assert.IsTrue(importer.mipMapsPreserveCoverage,
                "importer of " + texturePath + " must preserve mip coverage for a cutout texture");
            Assert.AreEqual(eval.AlphaRef / 255f, importer.alphaTestReferenceValue, 1e-5f,
                "importer settings of " + texturePath + " do not match AlphaRef of material " + stem);
            checkedTextures++;
        }

        Assert.Greater(checkedTextures, 0, "expected at least one cutout leaf texture");
    }

    static string FindTexturePath(string name)
    {
        foreach (string guid in AssetDatabase.FindAssets(name + " t:Texture2D", new[] { "Assets/Resources/Data/Textures" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (string.Equals(Path.GetFileNameWithoutExtension(path), name, System.StringComparison.OrdinalIgnoreCase))
                return path;
        }
        return null;
    }
}
