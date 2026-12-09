#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// One-shot (idempotent) rebind of every original water material onto
/// <see cref="L2WaterMaterial.ShaderName"/> from its committed UE2 props chain.
///
/// The shipped water materials were left on UnityEngine's default shader for the
/// imported texture (SpeedTree8 on <c>FX_E_T/Materials/WaterShader01.mat</c>, URP Lit
/// on the per-atlas copies), so the sea drew as one flat colour even though the
/// dedicated water shader existed. The binder fixes that during a bake; this
/// entry point applies the same shared path without re-importing a whole tile.
///
/// Unity -batchmode -quit -projectPath l2-unity \
///   -executeMethod L2WaterMaterialCli.Run -logFile -
/// </summary>
public static class L2WaterMaterialCli
{
    static readonly string[] Roots =
    {
        "Assets/Resources/Data/Textures",
        "Assets/Resources/Data/StaticMeshes",
    };

    [MenuItem("Shnok/0.5. [Interlude] Rebind water materials from props")]
    public static void Menu()
    {
        Debug.Log("[Water] " + RebindAll());
    }

    public static void RunCli()
    {
        Debug.Log("[Water] " + RebindAll());
        AssetDatabase.SaveAssets();
        EditorApplication.Exit(0);
    }

    public static string RebindAll()
    {
        var props = LoadProps();
        if (props == null)
            return "props index missing; no material rebound";

        var missing = new List<string>();
        var tex = TextureIndex();

        int bound = 0;
        foreach (var g in AssetDatabase.FindAssets("t:Material", Roots))
        {
            string mp = AssetDatabase.GUIDToAssetPath(g);
            var material = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (material == null || !L2WaterMaterial.IsWaterMaterialName(material.name))
                continue;
            if (!props.ContainsKey(material.name))
            {
                missing.Add(mp);
                continue;
            }
            var eval = L2Ue2MaterialChain.Evaluate(material.name, props);
            for (int i = 0; i < eval.Errors.Count; i++)
                Debug.LogError("[Water] " + eval.Errors[i]);
            if (!L2WaterMaterial.Bind(material, eval, reference => Load(reference, tex, material.name),
                    "rebind " + mp, uvFromMesh: true))
                continue;
            EditorUtility.SetDirty(material);
            bound++;
        }
        AssetDatabase.SaveAssets();
        for (int i = 0; i < missing.Count; i++)
            Debug.LogError("[Water] material " + missing[i] + " is an original water material with no props chain");
        return "water materials rebound: " + bound
               + (missing.Count > 0 ? ", without props: " + missing.Count : "");
    }

    static Dictionary<string, List<string>> TextureIndex()
    {
        var tex = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var g in AssetDatabase.FindAssets("t:Texture2D", Roots))
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            string n = Path.GetFileNameWithoutExtension(p);
            if (!tex.TryGetValue(n, out List<string> list))
                tex[n] = list = new List<string>();
            list.Add(p);
        }
        return tex;
    }

    /// <summary>
    /// UE2 MaterialUSize/MaterialVSize of an original water material: the source
    /// size of the texture at the end of its Diffuse chain (Shader -> Diffuse,
    /// Combiner -> Material1, TexModifier -> Material). For WaterShader01 that is
    /// reflection -> TexOscillator0 -> ocean011, 256x256. The texture is found by
    /// the same resolver <see cref="RebindAll"/> binds the material with, so the
    /// UV divisor and the bound sheet cannot disagree. Every failure names the
    /// material and what is missing.
    /// </summary>
    public static bool TryMaterialTexelSize(string materialName, out int uSize, out int vSize, out string error)
    {
        uSize = vSize = 0;
        error = null;
        var props = LoadProps();
        if (props == null)
        {
            error = "props index missing";
            return false;
        }
        if (!props.ContainsKey(materialName))
        {
            error = "material " + materialName + " has no props chain in " + L2TwoSidedMaterials.PropsIndexRelative;
            return false;
        }
        var eval = L2Ue2MaterialChain.Evaluate(materialName, props);
        // Chain errors are reported the same way RebindAll reports them; the
        // divisor only needs the diffuse texture identity.
        for (int i = 0; i < eval.Errors.Count; i++)
            Debug.LogError("[Water] " + eval.Errors[i]);
        if (string.IsNullOrEmpty(eval.DiffuseTexture))
        {
            error = "material " + materialName + " has no diffuse texture in its chain";
            return false;
        }
        Texture texture = Load(eval.DiffuseTexture, TextureIndex(), materialName);
        if (!L2BrushTexCoords.TrySourceSize(texture, out uSize, out vSize, out string sizeError))
        {
            error = "material " + materialName + " diffuse " + eval.DiffuseTexture + ": " + sizeError;
            return false;
        }
        return true;
    }

    static Dictionary<string, string> LoadProps()
    {
        var props = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string index = Path.Combine(Application.streamingAssetsPath, L2TwoSidedMaterials.PropsIndexRelative);
        if (!File.Exists(index))
        {
            Debug.LogError("[Water] props index missing " + index);
            return null;
        }
        string[] lines = File.ReadAllLines(index);
        for (int i = 1; i < lines.Length; i++)
        {
            string line = lines[i];
            if (string.IsNullOrEmpty(line))
                continue;
            string[] cells = line.Split('\t');
            if (cells.Length < 5)
                continue;
            string path = "Assets/Resources/" + cells[4] + ".txt";
            if (!File.Exists(path))
            {
                Debug.LogError("[Water] props chain " + path + " listed in the index is missing on disk");
                continue;
            }
            props[cells[1]] = File.ReadAllText(path);
        }
        return props;
    }

    static Texture Load(string reference, Dictionary<string, List<string>> tex, string material)
    {
        if (string.IsNullOrEmpty(reference))
            return null;
        string leaf = reference;
        int dot = leaf.LastIndexOf('.');
        if (dot >= 0)
            leaf = leaf.Substring(dot + 1);
        if (!tex.TryGetValue(leaf, out List<string> paths) || paths.Count == 0)
        {
            Debug.LogError("[Water] material " + material + " texture " + reference + " is not in the project");
            return null;
        }
        // Prefer FX_E_T: water sheets are all authored in that package.
        foreach (string p in paths)
            if (p.IndexOf("/FX_E_T/", StringComparison.OrdinalIgnoreCase) >= 0)
                return AssetDatabase.LoadAssetAtPath<Texture>(p);
        return AssetDatabase.LoadAssetAtPath<Texture>(paths[0]);
    }
}
#endif
