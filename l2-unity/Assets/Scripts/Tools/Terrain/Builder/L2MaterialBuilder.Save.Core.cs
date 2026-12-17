#if (UNITY_EDITOR) 
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public partial class L2MaterialBuilder
{
    const string TextureIndexRelative = "Data/Meta/Materials/ue2-texture-index.tsv";

    static readonly string[] TextureResourceExtensions = { ".png", ".tga", ".bmp", ".jpg", ".dds" };

    static List<string> _texIndexNames;
    static List<string> _texIndexPackages;
    static List<string> _texIndexPaths;
    static bool _texIndexLoaded;

    static Texture2D LoadTexture(string materialPath, string textureName) {
        string materialDirectory = Path.GetDirectoryName(materialPath);
        string parentFolder = Directory.GetParent(materialDirectory).FullName;
        string texturePath = Path.Combine(parentFolder, textureName + ".png");
        texturePath = Path.Combine("Assets", Path.GetRelativePath(Application.dataPath, texturePath));

        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
        return texture;
    }

    static void EnsureTextureIndexLoaded()
    {
        if (_texIndexLoaded)
            return;
        _texIndexNames = new List<string>();
        _texIndexPackages = new List<string>();
        _texIndexPaths = new List<string>();
        string indexPath = Path.Combine(Application.streamingAssetsPath, TextureIndexRelative);
        if (!File.Exists(indexPath))
            throw new InvalidDataException("[MaterialBuilder] texture index missing at " + indexPath);
        L2Ue2MaterialApply.LoadIndex(indexPath, _texIndexNames, _texIndexPackages, _texIndexPaths);
        _texIndexLoaded = true;
    }

    static Material BuildWorldCutoutMaterial(string texturePackage, string materialName, IReadOnlyDictionary<string, string> props)
    {
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(texturePackage, materialName, props);
        if (eval.Errors.Count > 0)
        {
            Debug.LogError("[MaterialBuilder] " + texturePackage + "." + materialName + ": "
                + string.Join("; ", eval.Errors));
            throw new InvalidDataException("[MaterialBuilder] props evaluate failed for " + texturePackage + "." + materialName);
        }
        bool needsChain = L2Ue2MaterialChain.NeedsChainShader(eval);
        string bootShaderName = needsChain
            ? L2Ue2MaterialChain.ChainShaderName
            : "Universal Render Pipeline/Lit";
        Shader bootShader = Shader.Find(bootShaderName);
        if (bootShader == null)
            throw new InvalidDataException("[MaterialBuilder] bootstrap shader missing: " + bootShaderName
                + " for " + texturePackage + "." + materialName);
        Material material = new Material(bootShader);
        material.name = materialName;
        L2Ue2MaterialApply.Apply(material, eval, 0f, reference => LoadTextureForEval(reference, texturePackage), texturePackage);
        return material;
    }

    static Texture2D LoadTextureForEval(string reference, string resolvingMaterialPackage)
    {
        if (string.IsNullOrEmpty(reference))
            return null;
        EnsureTextureIndexLoaded();
        var errors = new List<string>();
        string resourcePath = L2Ue2MaterialApply.PickTexturePath(
            _texIndexNames, _texIndexPackages, _texIndexPaths, reference, errors, resolvingMaterialPackage);
        if (resourcePath == null)
            resourcePath = TryResolveTextureResourcePathFromReference(reference, errors);
        if (resourcePath == null)
        {
            string detail = errors.Count > 0 ? string.Join("; ", errors) : "not listed in " + TextureIndexRelative;
            throw new InvalidDataException("[MaterialBuilder] texture reference '" + reference + "' missing (" + detail + ")");
        }
        string assetsRoot = Path.Combine(Application.dataPath, "Resources");
        for (int i = 0; i < TextureResourceExtensions.Length; i++)
        {
            string ext = TextureResourceExtensions[i];
            string diskPath = Path.Combine(assetsRoot, resourcePath + ext);
            string assetPath = "Assets/Resources/" + resourcePath.Replace('\\', '/') + ext;
            if (!File.Exists(diskPath))
                continue;
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (texture != null)
                return texture;
        }
        throw new InvalidDataException("[MaterialBuilder] texture reference '" + reference + "' index path Assets/Resources/"
            + resourcePath + " has no committed image on disk");
    }

    static string TryResolveTextureResourcePathFromReference(string reference, List<string> errors)
    {
        string package = L2Ue2MaterialChain.PackageName(reference);
        string shortName = L2Ue2MaterialChain.ShortName(reference);
        if (string.IsNullOrEmpty(package) || string.IsNullOrEmpty(shortName))
            return null;
        string group = L2Ue2MaterialChain.GroupSegment(reference);
        var relativeCandidates = new List<string>();
        if (!string.IsNullOrEmpty(group))
            relativeCandidates.Add("Data/Textures/" + package + "/" + group + "/" + shortName);
        relativeCandidates.Add("Data/Textures/" + package + "/" + shortName);
        string resourcesRoot = Path.Combine(Application.dataPath, "Resources");
        for (int c = 0; c < relativeCandidates.Count; c++)
        {
            string rel = relativeCandidates[c];
            string relUnderResources = rel.Substring("Data/".Length);
            for (int i = 0; i < TextureResourceExtensions.Length; i++)
            {
                string ext = TextureResourceExtensions[i];
                string diskPath = Path.Combine(resourcesRoot, relUnderResources + ext);
                if (File.Exists(diskPath))
                    return rel;
            }
        }
        errors?.Add("[Ue2Material] no image on disk for qualified texture " + reference
            + " under Assets/Resources/Data/Textures/" + package);
        return null;
    }
}
#endif