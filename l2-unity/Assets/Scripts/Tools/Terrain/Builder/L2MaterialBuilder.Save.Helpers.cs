#if (UNITY_EDITOR) 
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public partial class L2MaterialBuilder
{
    static Material BuildLitMaterial(Texture2D specularMap, bool isDoubleFace) {
        Material material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        float state = isDoubleFace ? 0f : 2f;
        material.SetFloat("_Cull", state);
        material.SetColor("_BaseColor", Color.white);
        material.SetFloat("_Smoothness", 0);
        material.SetFloat("_EnvironmentReflections", 0f);
        material.SetFloat("_SpecularHighlights", 0f);

        if (specularMap != null) {
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.EnableKeyword("_SPECULAR_SETUP");
            material.SetFloat("_WorkflowMode", 0);
            material.SetFloat("_Smoothness", 1);
            material.SetTexture("_SpecGlossMap", specularMap);
            material.SetTexture("_METALLICSPECGLOSSMAP", specularMap);
            material.SetTexture("_Specular", specularMap);
        }

        return material;
    }

    static Material BuildUnlitMaterial(bool isDoubleFace) {
        Material material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", 2f);
        material.SetFloat("_BlendOp", 0f);
        material.SetFloat("_ColorMode", 0f);
        material.SetFloat("_DstBlend", 1f);
        material.SetFloat("_DstBlendAlpha", 1f);
        float state = isDoubleFace ? 0f : 2f;
        material.SetFloat("_Cull", state);
        //material.SetFloat("_AlphaClip", 1f);
        return material;
    }

    static void CreateBaseMaterials(bool overwrite) {
        CreateBaseMaterials(overwrite, null);
    }

    /// <param name="packageFilter">When non-null, only textures under these package folder names (case-insensitive).</param>
    public static void CreateBaseMaterials(bool overwrite, HashSet<string> packageFilter) {
        string[] textureGUIDs = AssetDatabase.FindAssets("t:Texture2D", new string[] { "Assets/Resources/Data/Textures", "Assets/Resources/Data/SysTextures" });
        for(int i = 0; i < textureGUIDs.Length; i++) {
            string texturePath = AssetDatabase.GUIDToAssetPath(textureGUIDs[i]);
            string materialDirectory = Path.Combine(Path.GetDirectoryName(texturePath), "Materials");
            string materialPath = Path.Combine(materialDirectory, Path.GetFileNameWithoutExtension(texturePath) + ".mat");

            string ignorePath = Path.Combine(Path.GetDirectoryName(texturePath), ".ignore");
            if(File.Exists(ignorePath)) {
                // Debug.Log("Ignoring folder");
                continue;
            }

            if(materialPath.EndsWith("_ori.mat") || materialPath.EndsWith("_sp.mat")) {
                // Debug.Log("Skipping materials with props");
                continue;
            }

            if (!overwrite && File.Exists(materialPath)) {
                continue;
            }

            if(!Directory.Exists(materialDirectory)) {
                Directory.CreateDirectory(materialDirectory);
            }

            Material material;
            string texturePackage = Path.GetFileName(Path.GetDirectoryName(texturePath));
            if (packageFilter != null && packageFilter.Count > 0 && !packageFilter.Contains(texturePackage)) {
                continue;
            }
            string baseName = Path.GetFileNameWithoutExtension(texturePath);
            if (materialPath.EndsWith("_h.mat") || 
                materialPath.EndsWith("_ah.mat") || 
                materialPath.EndsWith("_bh.mat") || 
                materialPath.EndsWith("_ah_u00.mat") || 
                materialPath.EndsWith("_bh_u00.mat")) {
                string shaderProps = Path.Combine(Path.GetDirectoryName(texturePath), "Shader", baseName + ".props.txt");
                if (!File.Exists(shaderProps))
                {
                    Debug.LogError("[MaterialBuilder] missing shader props for hair material " + baseName
                        + " at " + shaderProps);
                    continue;
                }
                string hairRole = L2StaticMeshMaterialRole.Require(texturePackage, baseName, shaderProps);
                if (hairRole == L2StaticMeshMaterialRole.RoleActor)
                {
                    throw new InvalidDataException("[MaterialBuilder] hair material " + baseName
                        + " is actor role; use actor material setup, not CreateBaseMaterials (" + shaderProps + ")");
                }
                if (!L2TwoSidedMaterials.TryGetPackageChainProps(texturePackage, baseName, out IReadOnlyDictionary<string, string> hairProps))
                    throw new InvalidDataException("[MaterialBuilder] hair material " + baseName + " missing package chain props at " + shaderProps);
                material = BuildWorldCutoutMaterial(texturePackage, baseName, hairProps);
            } else {
                material = BuildLitMaterial(null, false);
            }

            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            material.mainTexture = texture;
            L2BakedAssetWriter.WriteInPlace(material, materialPath);
        }
    }
}
#endif