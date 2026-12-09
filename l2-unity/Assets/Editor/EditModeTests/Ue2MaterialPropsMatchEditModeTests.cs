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
    // Textures props live where the umodel export put them (import_ue2_props canonical_rel): <pkg>/Shader.
    const string LeafPropsRoot = "Assets/Resources/Data/Textures/speaking_tree_t/Shader";

    static Dictionary<string, string> LoadProps(out List<string> stems)
    {
        var props = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase);
        stems = new List<string>();
        Assert.IsTrue(Directory.Exists(LeafPropsRoot), "missing props folder " + LeafPropsRoot);
        foreach (string file in Directory.GetFiles(LeafPropsRoot, "*.props.txt"))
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

        Assert.Greater(checkedMaterials, 0, "expected at least one leaf material at " + LeafMaterialsRoot + " with props at " + LeafPropsRoot);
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

            // The committed .meta is the contract (the importer's SerializedObject has no stable name for this field).
            Assert.IsTrue(TryReadMetaAlphaRef(texturePath + ".meta", out float metaRef),
                "texture " + texturePath + ": committed .meta has no mipmaps.alphaTestReferenceValue");
            Assert.AreEqual(eval.AlphaRef / 255f, metaRef, 1e-5f,
                "importer settings of " + texturePath + " (committed .meta) do not match AlphaRef of material " + stem);
            // The real importer of the real texture: coverage preserved only where it exists.
            var importer = (TextureImporter)AssetImporter.GetAtPath(texturePath);
            Assert.IsNotNull(importer, "texture " + texturePath + " has no TextureImporter");
            bool wantCoverage = L2AlphaTestReferenceIndex.PreservesCoverage(eval.AlphaRef / 255f);
            Assert.AreEqual(wantCoverage, importer.mipMapsPreserveCoverage,
                "texture " + texturePath + " (material " + stem + ", AlphaRef " + eval.AlphaRef + "): "
                + (wantCoverage
                    ? "mip coverage must be preserved against AlphaRef/255"
                    : "AlphaRef 0 must not preserve mip coverage: the scale search zeroes mip alpha and the crown vanishes past mip0"));
            checkedTextures++;
        }

        Assert.Greater(checkedTextures, 0, "expected at least one cutout leaf texture");
    }

    static bool TryReadMetaAlphaRef(string metaPath, out float value)
    {
        value = 0f;
        if (!File.Exists(metaPath))
            return false;
        bool inMipmaps = false;
        foreach (string line in File.ReadLines(metaPath))
        {
            if (line.StartsWith("  mipmaps:"))
            {
                inMipmaps = true;
                continue;
            }
            if (inMipmaps && !line.StartsWith("    "))
                return false;
            const string key = "    alphaTestReferenceValue:";
            if (inMipmaps && line.StartsWith(key))
                return float.TryParse(line.Substring(key.Length).Trim(),
                    System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out value);
        }
        return false;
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
