#if (UNITY_EDITOR) 
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public partial class L2MaterialBuilder
{
    static Texture2D LoadTexture(string materialPath, string textureName) {
        string materialDirectory = Path.GetDirectoryName(materialPath);
        string parentFolder = Directory.GetParent(materialDirectory).FullName;
        string texturePath = Path.Combine(parentFolder, textureName + ".png");
        texturePath = Path.Combine("Assets", Path.GetRelativePath(Application.dataPath, texturePath));

        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
        return texture;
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
        Material material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        L2Ue2MaterialApply.Apply(material, eval, 0f, reference => LoadTextureForEval(reference, texturePackage), texturePackage);
        return material;
    }

    static Texture2D LoadTextureForEval(string reference, string texturePackage)
    {
        if (string.IsNullOrEmpty(reference))
            return null;
        string[] parts = reference.Split('.');
        string texName = parts[parts.Length - 1];
        string path = "Assets/Resources/Data/Textures/" + texturePackage + "/" + texName + ".png";
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
}
#endif