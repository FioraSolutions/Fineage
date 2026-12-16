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
        string[] propsTxtGUIDs = AssetDatabase.FindAssets("t:TextAsset", new string[] { "Assets/Resources/Data/Textures", "Assets/Resources/Data/SysTextures" });

        for (int i = 0; i < propsTxtGUIDs.Length; i++) {
            string propsPath = AssetDatabase.GUIDToAssetPath(propsTxtGUIDs[i]);
            string materialPath = MaterialPathForPropsTextAsset(propsPath);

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

            string texturePackage = L2StaticMeshMaterialRole.PackageFromResourcesPath(propsPath.Replace('\\', '/'));
            string materialName = Path.GetFileNameWithoutExtension(propsPath).Replace(".props", string.Empty);
            if (texturePackage == null
                || !L2TwoSidedMaterials.TryGetPackageChainProps(texturePackage, materialName, out IReadOnlyDictionary<string, string> propsDict))
            {
                throw new InvalidDataException("[MaterialBuilder] no package chain props for " + texturePackage + "." + materialName
                    + " (" + propsPath + ")");
            }

            if (isTransparent) {
                string role = L2StaticMeshMaterialRole.Require(texturePackage, materialName, propsPath);
                if (role == L2StaticMeshMaterialRole.RoleActor)
                    continue;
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

        string materialPath = MaterialPathForPropsTextAsset(propsPath);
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
        string texturePackage = L2StaticMeshMaterialRole.PackageFromResourcesPath(propsPath.Replace('\\', '/'));
        string materialName = Path.GetFileNameWithoutExtension(propsPath).Replace(".props", string.Empty);
        if (texturePackage == null
            || !L2TwoSidedMaterials.TryGetPackageChainProps(texturePackage, materialName, out IReadOnlyDictionary<string, string> propsDict))
        {
            throw new InvalidDataException("[MaterialBuilder] no package chain props for " + texturePackage + "." + materialName
                + " (" + propsPath + ")");
        }

        L2Ue2MaterialChain.Eval probe = L2Ue2MaterialChain.Evaluate(materialName, propsDict);
        if (probe.Errors.Count > 0)
        {
            Debug.LogError("[MaterialBuilder] " + texturePackage + "." + materialName + ": "
                + string.Join("; ", probe.Errors));
            throw new InvalidDataException("[MaterialBuilder] props evaluate failed for " + texturePackage + "." + materialName);
        }

        bool ue2WorldMaterial = isTransparent
            || probe.AlphaTest
            || L2Ue2MaterialApply.IsBlended(probe)
            || L2Ue2MaterialChain.NeedsChainShader(probe);

        Material material;
        if (ue2WorldMaterial)
        {
            string role = L2StaticMeshMaterialRole.Require(texturePackage, materialName, propsPath);
            if (role == L2StaticMeshMaterialRole.RoleActor)
                throw new InvalidDataException("[MaterialBuilder] actor role cannot build world cutout " + texturePackage + "." + materialName);
            material = BuildWorldCutoutMaterial(texturePackage, materialName, propsDict);
        }
        else if (isUnlit)
            material = BuildUnlitMaterial(isDoubleFace);
        else
        {
            Texture2D specularMap = null;
            if (isSpecular)
                specularMap = LoadTexture(materialPath, specularTextureName);
            material = BuildLitMaterial(specularMap, isDoubleFace);
        }

        material.mainTexture = texture;

        if (!Directory.Exists(Path.GetDirectoryName(materialPath)))
            Directory.CreateDirectory(Path.GetDirectoryName(materialPath));

        L2BakedAssetWriter.WriteInPlace(material, materialPath);
    }

    /// <summary>Masked Shader props in the package whose Diffuse points at <paramref name="textureName"/>.</summary>
    public static string FindMaskedShaderPropsForDiffuseTexture(string texturePackage, string textureName)
    {
        if (string.IsNullOrEmpty(texturePackage) || string.IsNullOrEmpty(textureName))
            return null;
        string shaderDir = "Assets/Resources/Data/Textures/" + texturePackage + "/Shader";
        if (!Directory.Exists(shaderDir))
            return null;
        string[] files = Directory.GetFiles(shaderDir, "*.props.txt");
        string hit = null;
        for (int i = 0; i < files.Length; i++)
        {
            string propsPath = files[i].Replace('\\', '/');
            string body = File.ReadAllText(propsPath);
            if (body.IndexOf("OB_Masked", StringComparison.Ordinal) < 0
                && body.IndexOf("AlphaTest = true", StringComparison.Ordinal) < 0)
                continue;
            if (body.IndexOf("Texture'" + textureName + "'", StringComparison.OrdinalIgnoreCase) < 0
                && body.IndexOf("Texture'" + texturePackage + "." + textureName + "'", StringComparison.OrdinalIgnoreCase) < 0)
                continue;
            if (hit != null)
            {
                throw new InvalidDataException("[MaterialBuilder] multiple masked shaders reference diffuse "
                    + texturePackage + "." + textureName + ": " + hit + " and " + propsPath);
            }
            hit = propsPath;
        }
        return hit;
    }

    public static bool TryResolveShaderPropsForMaterial(string matAssetPath, out string propsPath)
    {
        propsPath = null;
        if (string.IsNullOrEmpty(matAssetPath))
            return false;
        string norm = matAssetPath.Replace('\\', '/');
        if (!norm.EndsWith(".mat", StringComparison.OrdinalIgnoreCase))
            return false;
        string matName = Path.GetFileNameWithoutExtension(norm);
        string pkg = L2StaticMeshMaterialRole.PackageFromResourcesPath(norm);
        if (pkg == null)
            return false;

        string[] bases = { matName };
        if (matName.EndsWith("ader", StringComparison.OrdinalIgnoreCase))
            bases = new[] { matName, matName.Substring(0, matName.Length - 4) };
        else if (matName.EndsWith("_shader", StringComparison.OrdinalIgnoreCase))
            bases = new[] { matName, matName.Substring(0, matName.Length - 7) };

        string shaderDir = norm.IndexOf("/SysTextures/", StringComparison.Ordinal) >= 0
            ? "Assets/Resources/Data/SysTextures/" + pkg + "/Shader"
            : "Assets/Resources/Data/Textures/" + pkg + "/Shader";
        if (!Directory.Exists(shaderDir))
            return false;

        for (int b = 0; b < bases.Length; b++)
        {
            string baseName = bases[b];
            string exact = shaderDir + "/" + baseName + ".props.txt";
            if (File.Exists(exact))
            {
                propsPath = exact.Replace('\\', '/');
                return true;
            }
            foreach (string f in Directory.GetFiles(shaderDir, "*.props.txt"))
            {
                string stem = Path.GetFileNameWithoutExtension(f).Replace(".props", "");
                if (string.Equals(stem, baseName, StringComparison.OrdinalIgnoreCase))
                {
                    propsPath = f.Replace('\\', '/');
                    return true;
                }
            }
            string shaderSuffix = shaderDir + "/" + baseName + "_shader.props.txt";
            if (File.Exists(shaderSuffix))
            {
                propsPath = shaderSuffix.Replace('\\', '/');
                return true;
            }
            string masked = FindMaskedShaderPropsForDiffuseTexture(pkg, baseName);
            if (!string.IsNullOrEmpty(masked))
            {
                propsPath = masked.Replace('\\', '/');
                return true;
            }
        }
        return false;
    }

    static string MaterialPathForPropsTextAsset(string propsPath)
    {
        string normalized = propsPath.Replace('\\', '/');
        string package = L2StaticMeshMaterialRole.PackageFromResourcesPath(normalized);
        if (package == null)
            throw new InvalidDataException("[MaterialBuilder] props outside Textures/SysTextures: " + propsPath);
        string packageRoot;
        if (normalized.IndexOf("/Data/Textures/", StringComparison.Ordinal) >= 0)
            packageRoot = "Assets/Resources/Data/Textures/" + package;
        else if (normalized.IndexOf("/Data/SysTextures/", StringComparison.Ordinal) >= 0)
            packageRoot = "Assets/Resources/Data/SysTextures/" + package;
        else
            throw new InvalidDataException("[MaterialBuilder] props outside Textures/SysTextures: " + propsPath);
        string materialName = Path.GetFileNameWithoutExtension(normalized)
            .Replace(".props", string.Empty)
            .Replace("_sh", string.Empty);
        return packageRoot + "/Materials/" + materialName + ".mat";
    }
}
#endif