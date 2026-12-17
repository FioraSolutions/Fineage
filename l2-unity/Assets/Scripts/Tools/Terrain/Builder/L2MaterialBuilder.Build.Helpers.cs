#if (UNITY_EDITOR) 
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public partial class L2MaterialBuilder
{
    static void ClearMaterials() {
        string[] materialGUIDs = AssetDatabase.FindAssets("t:Material", new string[] { "Assets/Resources/Data/Textures", "Assets/Resources/Data/SysTextures" });
        for(int i = 0; i < materialGUIDs.Length; i++) {
            string materialPath = AssetDatabase.GUIDToAssetPath(materialGUIDs[i]);

            string ignorePath = Path.Combine(Path.GetDirectoryName(materialPath), ".ignore");
            if (File.Exists(ignorePath)) {
                continue;
            }

            AssetDatabase.DeleteAsset(materialPath);
        }
    }

    static void ProcessProps(bool overwrite) {
        string[] propsTxtGUIDs = AssetDatabase.FindAssets("t:TextAsset", new string[] { "Assets/Resources/Data/Textures" });

        for (int i = 0; i < propsTxtGUIDs.Length; i++) {
            string propsPath = AssetDatabase.GUIDToAssetPath(propsTxtGUIDs[i]);
            if (!propsPath.EndsWith(".props.txt", StringComparison.OrdinalIgnoreCase))
                continue;
            string texturePackage = L2StaticMeshMaterialRole.PackageFromResourcesPath(propsPath.Replace('\\', '/'));
            string materialName = Path.GetFileNameWithoutExtension(propsPath).Replace(".props", string.Empty);
            string materialPath = MaterialPathForPropsTextAsset(propsPath, texturePackage, materialName);

            if (File.Exists(materialPath) && !overwrite) {
                continue;
            }

            bool isTransparent = false;
            bool isSpecular = false;
            bool isDoubleFace = false;
            bool isUnlit = false;
            string textureName = null;
            string specularTextureName = null;

            using (StreamReader reader = new StreamReader(propsPath)) {
                string line;
                while ((line = reader.ReadLine()) != null) {
                    if (line.Trim().Length == 0)
                        continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0)
                        continue;
                    string key = line.Substring(0, eq).Trim();
                    string value = line.Substring(eq + 1).Trim();

                    if (key.StartsWith("Diffuse") || key.StartsWith("Material")) {
                        if (value.StartsWith("Texture")) {
                            string texRef = value.Substring(8);
                            texRef = texRef.Substring(0, texRef.Length - 1);
                            string[] texRefEntries = texRef.Split('.');
                            textureName = texRefEntries[texRefEntries.Length - 1];
                        }
                    } else if (key.StartsWith("SpecularityMask")) {
                        if (value.StartsWith("Texture")) {
                            string texRef = value.Substring(8);
                            texRef = texRef.Substring(0, texRef.Length - 1);
                            string[] texRefEntries = texRef.Split('.');
                            specularTextureName = texRefEntries[texRefEntries.Length - 1];
                            isSpecular = true;
                        }
                    } else if (key.StartsWith("TwoSided")) {
                        isDoubleFace = (value == "true");
                    } else if (key.StartsWith("AlphaTest")) {
                        if (value == "true")
                            isTransparent = true;
                    } else if (key.StartsWith("OutputBlending")) {
                        if (value.StartsWith("OB_Brighten")) {
                            isUnlit = true;
                        } else if (value.StartsWith("OB_Masked")) {
                            isTransparent = true;
                        }
                    }
                }
            }

            Texture2D texture = LoadTexture(materialPath, textureName);
            Material material;

            if (texturePackage == null
                || !L2TwoSidedMaterials.TryGetPackageChainProps(texturePackage, materialName, out IReadOnlyDictionary<string, string> propsDict))
            {
                throw new InvalidDataException("[MaterialBuilder] no package chain props for " + texturePackage + "." + materialName
                    + " (" + propsPath + ")");
            }

            if (isTransparent) {
                string role = L2StaticMeshMaterialRole.Require(texturePackage, materialName, propsPath);
                if (role == L2StaticMeshMaterialRole.RoleActor)
                {
                    throw new InvalidDataException("[MaterialBuilder] actor role cannot build world cutout "
                        + texturePackage + "." + materialName + " (" + propsPath + ")");
                }
                material = BuildWorldCutoutMaterial(texturePackage, materialName, propsDict);
            } else if (isUnlit) {
                material = BuildUnlitMaterial(isDoubleFace);
            } else {
                Texture2D specularMap = null;
                if (isSpecular) {
                    specularMap = LoadTexture(materialPath, specularTextureName);
                }
                material = BuildLitMaterial(specularMap, isDoubleFace);
            }

            material.mainTexture = texture;

            if (!Directory.Exists(Path.GetDirectoryName(materialPath))) {
                Directory.CreateDirectory(Path.GetDirectoryName(materialPath));
            }

            L2BakedAssetWriter.WriteInPlace(material, materialPath);
        }
    }

    /// <summary>In-memory material from props (EditMode); does not write .mat. For rebake use <see cref="RebakeCommittedShaderMaterial"/>.</summary>
    public static Material BuildMaterialFromShaderProps(string propsPath)
    {
        string texturePackage = L2StaticMeshMaterialRole.PackageFromResourcesPath(propsPath.Replace('\\', '/'));
        string materialName = Path.GetFileNameWithoutExtension(propsPath).Replace(".props", string.Empty);
        if (texturePackage == null
            || !L2TwoSidedMaterials.TryGetPackageChainProps(texturePackage, materialName, out IReadOnlyDictionary<string, string> props))
        {
            throw new InvalidDataException("[MaterialBuilder] no package chain props for " + texturePackage + "." + materialName
                + " (" + propsPath + ")");
        }
        string role = L2StaticMeshMaterialRole.Require(texturePackage, materialName, propsPath);
        if (role == L2StaticMeshMaterialRole.RoleActor)
            throw new InvalidDataException("[MaterialBuilder] actor role cannot build world cutout " + texturePackage + "." + materialName);
        return BuildWorldCutoutMaterial(texturePackage, materialName, props);
    }

    /// <summary>One Shader props file through ProcessProps (writes &lt;pkg&gt;/Materials/*.mat in place).</summary>
    public static void RebakeCommittedShaderMaterial(string propsPath)
    {
        if (string.IsNullOrEmpty(propsPath) || !File.Exists(propsPath))
            throw new InvalidDataException("[MaterialBuilder] missing props " + propsPath);

        string texturePackage = L2StaticMeshMaterialRole.PackageFromResourcesPath(propsPath.Replace('\\', '/'));
        string materialName = Path.GetFileNameWithoutExtension(propsPath).Replace(".props", string.Empty);
        if (L2WaterMaterial.IsWaterMaterialName(materialName))
            return;
        string materialPath = MaterialPathForPropsTextAsset(propsPath, texturePackage, materialName);
        bool isTransparent = false;
        bool isSpecular = false;
        bool isDoubleFace = false;
        bool isUnlit = false;
        string textureName = null;
        string specularTextureName = null;

        using (StreamReader reader = new StreamReader(propsPath))
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                if (line.Trim().Length == 0)
                    continue;
                int eq = line.IndexOf('=');
                if (eq <= 0)
                    continue;
                string key = line.Substring(0, eq).Trim();
                string value = line.Substring(eq + 1).Trim();

                if (key.StartsWith("Diffuse") || key.StartsWith("Material"))
                {
                    if (value.StartsWith("Texture"))
                    {
                        string texRef = value.Substring(8);
                        texRef = texRef.Substring(0, texRef.Length - 1);
                        string[] texRefEntries = texRef.Split('.');
                        textureName = texRefEntries[texRefEntries.Length - 1];
                    }
                }
                else if (key.StartsWith("SpecularityMask"))
                {
                    if (value.StartsWith("Texture"))
                    {
                        string texRef = value.Substring(8);
                        texRef = texRef.Substring(0, texRef.Length - 1);
                        string[] texRefEntries = texRef.Split('.');
                        specularTextureName = texRefEntries[texRefEntries.Length - 1];
                        isSpecular = true;
                    }
                }
                else if (key.StartsWith("TwoSided"))
                    isDoubleFace = (value == "true");
                else if (key.StartsWith("AlphaTest"))
                {
                    if (value == "true")
                        isTransparent = true;
                }
                else if (key.StartsWith("OutputBlending"))
                {
                    if (value.StartsWith("OB_Brighten"))
                        isUnlit = true;
                    else if (value.StartsWith("OB_Masked"))
                        isTransparent = true;
                }
            }
        }

        Texture2D texture = LoadTexture(materialPath, textureName);
        if (texturePackage == null
            || !L2TwoSidedMaterials.TryGetPackageChainProps(texturePackage, materialName, out IReadOnlyDictionary<string, string> propsDict))
        {
            throw new InvalidDataException("[MaterialBuilder] no package chain props for " + texturePackage + "." + materialName
                + " (" + propsPath + ")");
        }

        L2Ue2MaterialChain.Eval probe = L2Ue2MaterialChain.Evaluate(texturePackage, materialName, propsDict);
        if (probe.Errors.Count > 0)
        {
            Debug.LogError("[MaterialBuilder] " + texturePackage + "." + materialName + ": "
                + string.Join("; ", probe.Errors));
            throw new InvalidDataException("[MaterialBuilder] props evaluate failed for " + texturePackage + "." + materialName);
        }

        string role = L2StaticMeshMaterialRole.Require(texturePackage, materialName, propsPath);
        if (role == L2StaticMeshMaterialRole.RoleActor)
            throw new InvalidDataException("[MaterialBuilder] actor role cannot build world cutout " + texturePackage + "." + materialName);

        Material material;
        bool worldCutoutRole = role == L2StaticMeshMaterialRole.RoleStaticMesh || role == L2StaticMeshMaterialRole.RoleTreeLeaf
            || role == L2StaticMeshMaterialRole.RoleDecoGrass;
        if (worldCutoutRole)
            material = BuildWorldCutoutMaterial(texturePackage, materialName, propsDict);
        else if (isUnlit)
            material = BuildUnlitMaterial(isDoubleFace);
        else
        {
            Texture2D specularMap = null;
            if (isSpecular)
                specularMap = LoadTexture(materialPath, specularTextureName);
            material = BuildLitMaterial(specularMap, isDoubleFace);
        }

        if (!worldCutoutRole)
            material.mainTexture = texture;

        if (!Directory.Exists(Path.GetDirectoryName(materialPath)))
            Directory.CreateDirectory(Path.GetDirectoryName(materialPath));

        L2BakedAssetWriter.WriteInPlace(material, materialPath);
    }

    /// <summary>Props path from <see cref="L2TwoSidedMaterials.PropsIndexRelative"/> for a shader-role row.</summary>
    public static string ResolveShaderPropsPathForRoleEntry(string package, string shaderMaterialName)
    {
        return L2TwoSidedMaterials.RequireShaderPropsAssetPath(package, shaderMaterialName);
    }

    static string MaterialPathForPropsTextAsset(string propsPath, string package, string materialName)
    {
        if (string.IsNullOrEmpty(package) || string.IsNullOrEmpty(materialName))
            throw new InvalidDataException("[MaterialBuilder] cannot resolve .mat path for " + propsPath);
        if (L2StaticMeshMaterialRole.TryGetCommittedMatAssetPath(package, materialName, out string committed))
            return committed;
        string normalized = propsPath.Replace('\\', '/');
        string packageRoot;
        if (normalized.IndexOf("/Data/Textures/", StringComparison.Ordinal) >= 0)
            packageRoot = "Assets/Resources/Data/Textures/" + package;
        else if (normalized.IndexOf("/Data/SysTextures/", StringComparison.Ordinal) >= 0)
            packageRoot = "Assets/Resources/Data/SysTextures/" + package;
        else
            throw new InvalidDataException("[MaterialBuilder] props outside Textures/SysTextures: " + propsPath);
        return packageRoot + "/Materials/" + materialName + ".mat";
    }

    /// <summary>Batchmode: rebake one shader-role row (FINEAGE_ROLE_PACKAGE + FINEAGE_ROLE_SHADER).</summary>
    public static void RebakeRoleShaderCli()
    {
        string package = Environment.GetEnvironmentVariable("FINEAGE_ROLE_PACKAGE");
        string shader = Environment.GetEnvironmentVariable("FINEAGE_ROLE_SHADER");
        if (string.IsNullOrEmpty(package) || string.IsNullOrEmpty(shader))
        {
            Debug.LogError("[MaterialBuilder] set FINEAGE_ROLE_PACKAGE and FINEAGE_ROLE_SHADER");
            EditorApplication.Exit(2);
            return;
        }
        RebakeCommittedShaderMaterial(ResolveShaderPropsPathForRoleEntry(package, shader));
        AssetDatabase.SaveAssets();
        EditorApplication.Exit(0);
    }
}
#endif