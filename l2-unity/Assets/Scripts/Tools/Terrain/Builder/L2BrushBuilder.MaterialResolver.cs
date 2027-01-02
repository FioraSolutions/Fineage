#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The single BSP material resolver for the brush bake (#2274): one
/// package-scoped lookup owns every texture reference a tile's brushes name.
///
/// Rules (agent-1 directive):
///  - The UE2 texture index (ue2-texture-index.tsv) is loaded ONCE per bake
///    and cached on the resolver instance; lookups are (package, name) keyed.
///  - No AssetDatabase.FindAssets, no first-match-by-filename heuristics, no
///    URP Lit material invented for a same-named texture.
///  - Materials are created in a dedicated PRE-GEOMETRY step: BuildMerged
///    resolves every referenced material before it emits a single vertex.
///  - Missing texture, missing props chain entry, missing file on disk, or a
///    null Shader.Find all THROW InvalidDataException naming the reference,
///    its package, and the expected path. Nothing logs-and-continues.
/// </summary>
public sealed class L2BrushMaterialResolver
{
    sealed class Index
    {
        public readonly List<string> Names = new List<string>();
        public readonly List<string> Packages = new List<string>();
        public readonly List<string> Paths = new List<string>();
    }

    readonly Index index;
    readonly string projectRoot;
    readonly string tileId;
    readonly Dictionary<string, Material> cache =
        new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

    L2BrushMaterialResolver(Index index, string projectRoot, string tileId)
    {
        this.index = index;
        this.projectRoot = projectRoot;
        this.tileId = tileId;
    }

    /// <summary>Load the texture index once and hand out a per-bake resolver.</summary>
    public static L2BrushMaterialResolver Create(string tileId)
    {
        string indexPath = Path.GetFullPath(Path.Combine(
            Application.streamingAssetsPath, "Data/Meta/Materials/ue2-texture-index.tsv"));
        if (!File.Exists(indexPath))
            throw new InvalidDataException("[Brushes] UE2 texture index missing at '" + indexPath
                + "' (tile " + tileId + "); extract the texture index before baking brushes");
        var idx = new Index();
        L2Ue2MaterialApply.LoadIndex(indexPath, idx.Names, idx.Packages, idx.Paths);
        // LoadIndex logs-and-returns on a missing file; the Exists check above
        // is the throw. An empty index means the file was truncated: refuse.
        if (idx.Names.Count == 0)
            throw new InvalidDataException("[Brushes] UE2 texture index at '" + indexPath
                + "' is empty (tile " + tileId + ")");
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..")).Replace('\\', '/');
        return new L2BrushMaterialResolver(idx, projectRoot, tileId);
    }

    public Material Resolve(string textureReference, string brushName)
    {
        if (string.IsNullOrEmpty(textureReference))
            throw new InvalidDataException("[Brushes] empty BSP texture reference on brush '" + brushName
                + "' (tile " + tileId + ")");
        if (cache.TryGetValue(textureReference, out Material cached))
            return cached;
        Material mat = ResolveUncached(textureReference, brushName);
        cache[textureReference] = mat;
        return mat;
    }

    /// <summary>Resolve every distinct reference up front (pre-geometry step).</summary>
    public void ResolveAll(IEnumerable<(string Texture, string BrushName)> references)
    {
        foreach (var (texture, brushName) in references)
            Resolve(texture, brushName);
    }

    Material ResolveUncached(string textureReference, string brushName)
    {
        // 1) Direct .mat beside the texture, package-scoped path only.
        string matPath = TextureUtils.GetMaterialPath(textureReference);
        if (matPath == null)
            throw new InvalidDataException("[Brushes] BSP texture '" + textureReference + "' on brush '" + brushName
                + "' (tile " + tileId + "): cannot derive the material path (expected Assets/Resources/Data/Textures/<package>/Materials/<name>.mat)");
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (existing != null)
            return existing;

        // 2) UE2 Shader-object reference: build from its props chain.
        Material chainMat = CreateMaterialFromShaderChain(textureReference, brushName);
        if (chainMat != null)
            return chainMat;

        Material bareMat = CreateMaterialFromBareTexture(textureReference, brushName, matPath);
        if (bareMat != null)
            return bareMat;

        // 3) Nothing exists: throw naming reference, package, and expected paths.
        string[] parts = textureReference.Split('.');
        string pkg = parts.Length > 0 ? parts[0] : "";
        string file = parts.Length > 0 ? parts[parts.Length - 1] : textureReference;
        string texPath = TextureUtils.GetTexturePath(textureReference);
        throw new InvalidDataException("[Brushes] BSP texture '" + textureReference + "' on brush '" + brushName
            + "' (tile " + tileId + ", package '" + pkg + "'): no material at '" + matPath
            + "', no UE2 Shader props chain for '" + file + "', and no imported texture at '" + texPath
            + "'; extract it from the retail package and rebake");
    }

    /// <summary>
    /// Build the material for a BSP Shader-object reference from its committed
    /// props chain, package-scoped. Returns null only when the reference has
    /// no props entry in its own package (a plain texture reference).
    /// Throws when the chain exists but is broken (eval errors, no diffuse,
    /// diffuse texture missing).
    /// </summary>
    Material CreateMaterialFromShaderChain(string textureReference, string brushName)
    {
        string shortName = L2Ue2MaterialChain.ShortName(textureReference);
        if (string.IsNullOrEmpty(shortName))
            return null;
        string package = L2Ue2MaterialChain.PackageName(textureReference);
        if (string.IsNullOrEmpty(package))
            return null;
        if (!L2TwoSidedMaterials.TryGetPackageProps(package, shortName, out _))
            return null;
        IReadOnlyDictionary<string, string> props = L2TwoSidedMaterials.RequirePackageChainProps(package, shortName);

        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(package, shortName, props);
        if (eval.Errors.Count > 0)
            throw new InvalidDataException("[Brushes] BSP shader '" + textureReference + "' on brush '" + brushName
                + "' (tile " + tileId + "): props evaluation failed: " + string.Join("; ", eval.Errors));
        if (string.IsNullOrEmpty(eval.DiffuseTexture))
            throw new InvalidDataException("[Brushes] BSP shader '" + textureReference + "' on brush '" + brushName
                + "' (tile " + tileId + "): no diffuse texture in its props chain");

        string diffusePath = ResolveChainTexturePath(eval.DiffuseTexture, textureReference, brushName);
        var diffuse = AssetDatabase.LoadAssetAtPath<Texture2D>(diffusePath);
        if (diffuse == null)
            throw new InvalidDataException("[Brushes] BSP shader '" + textureReference + "' on brush '" + brushName
                + "' (tile " + tileId + "): diffuse '" + eval.DiffuseTexture + "' texture missing at " + diffusePath);

        // Material lives next to the diffuse texture, named after the BSP
        // reference (Iron_net_1.mat beside Iron_net.png), so GetMaterialPath
        // finds it on the next bake.
        string texDir = Path.GetDirectoryName(diffusePath).Replace('\\', '/');
        string matDir = texDir + "/Materials";
        if (!AssetDatabase.IsValidFolder(matDir))
            AssetDatabase.CreateFolder(texDir, "Materials");
        string matPath = matDir + "/" + shortName + ".mat";
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            throw new InvalidDataException("[Brushes] BSP shader '" + textureReference + "' (tile " + tileId
                + "): Unity shader 'Universal Render Pipeline/Lit' not found (Shader.Find returned null)");
        var mat = new Material(shader) { name = shortName };
        mat = L2BakedAssetWriter.WriteInPlace(mat, matPath);
        L2Ue2MaterialApply.Apply(mat, eval, 0f, reference =>
            string.Equals(reference, eval.DiffuseTexture, StringComparison.OrdinalIgnoreCase)
                ? (Texture)diffuse
                : AssetDatabase.LoadAssetAtPath<Texture2D>(ResolveChainTexturePath(reference, textureReference, brushName)),
            package);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>Plain UTexture BSP reference: indexed diffuse exists but no .mat yet.</summary>
    Material CreateMaterialFromBareTexture(string textureReference, string brushName, string matPath)
    {
        var errors = new List<string>();
        string indexedPath = L2Ue2MaterialApply.PickTexturePath(
            index.Names, index.Packages, index.Paths, textureReference, errors, textureReference);
        if (indexedPath == null)
            return null;

        string texPath = TextureUtils.GetTexturePath(textureReference);
        if (texPath == null)
            return null;
        var diffuse = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        if (diffuse == null)
            return null;

        string texDir = Path.GetDirectoryName(texPath).Replace('\\', '/');
        string materialsFolder = texDir + "/Materials";
        if (!AssetDatabase.IsValidFolder(materialsFolder))
            AssetDatabase.CreateFolder(texDir, "Materials");

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            throw new InvalidDataException("[Brushes] BSP texture '" + textureReference + "' on brush '" + brushName
                + "' (tile " + tileId + "): Unity shader 'Universal Render Pipeline/Lit' not found");
        string matName = L2Ue2MaterialChain.ShortName(textureReference);
        var mat = new Material(shader) { name = matName };
        mat.SetTexture("_BaseMap", diffuse);
        mat.SetTexture("_MainTex", diffuse);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetColor("_Color", Color.white);
        mat.SetFloat("_Smoothness", 0f);
        mat = L2BakedAssetWriter.WriteInPlace(mat, matPath);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>Index path for a chain texture reference; throws naming the reference when absent or ambiguous.</summary>
    string ResolveChainTexturePath(string reference, string forMaterial, string brushName)
    {
        var errors = new List<string>();
        string picked = L2Ue2MaterialApply.PickTexturePath(index.Names, index.Packages, index.Paths,
            reference, errors, forMaterial);
        if (picked == null)
            throw new InvalidDataException("[Brushes] chain texture '" + reference + "' for '" + forMaterial
                + "' on brush '" + brushName + "' (tile " + tileId + "): not resolved: "
                + (errors.Count > 0 ? string.Join("; ", errors) : "no index entry"));
        // Index paths carry no extension; LoadAssetAtPath needs the real file.
        foreach (string ext in new[] { ".png", ".tga", ".jpg", ".jpeg", ".bmp", ".psd", ".exr", ".hdr", ".tif", ".tiff" })
        {
            string candidate = picked + ext;
            if (File.Exists(Path.Combine(projectRoot, "Assets/Resources", candidate.Replace('/', Path.DirectorySeparatorChar))))
                return "Assets/Resources/" + candidate;
        }
        throw new InvalidDataException("[Brushes] chain texture '" + reference + "' for '" + forMaterial
            + "' (tile " + tileId + "): resolved to index path '" + picked
            + "' but no texture file exists under Assets/Resources/" + picked
            + " with a known texture extension (.png/.tga/.jpg/...)");
    }
}
#endif
