#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds Unity Cubemap assets from committed UE2 Cubemap/*.props.txt (six Faces[] texture refs).
/// </summary>
public static class L2Ue2CubemapBuilder
{
    static readonly Regex FaceRef = new Regex(
        @"^Faces(?:\[[0-5]\])?\s*=\s*Texture'([^']+)'",
        RegexOptions.Compiled);

    public static bool TryBuildFromPropsAsset(string propsAssetPath, out string error)
    {
        error = null;
        if (string.IsNullOrEmpty(propsAssetPath) || !propsAssetPath.EndsWith(".props.txt", StringComparison.Ordinal))
        {
            error = "not a props asset path";
            return false;
        }
        string disk = Path.GetFullPath(Path.Combine(Application.dataPath, "..", propsAssetPath));
        if (!File.Exists(disk))
        {
            error = "props file missing on disk";
            return false;
        }
        string text = File.ReadAllText(disk);
        var faceRefs = new string[6];
        foreach (string line in text.Split('\n'))
        {
            Match m = FaceRef.Match(line.Trim());
            if (!m.Success)
                continue;
            int bracket = line.IndexOf('[');
            int index = 0;
            if (bracket >= 0)
            {
                int close = line.IndexOf(']', bracket);
                if (close > bracket && int.TryParse(line.Substring(bracket + 1, close - bracket - 1), out int parsed))
                    index = parsed;
            }
            if (index < 0 || index > 5)
                continue;
            faceRefs[index] = m.Groups[1].Value;
        }
        if (string.IsNullOrEmpty(faceRefs[0]))
        {
            error = "Faces[0] texture ref missing";
            return false;
        }
        for (int i = 1; i < 6; i++)
        {
            if (string.IsNullOrEmpty(faceRefs[i]))
                faceRefs[i] = faceRefs[0];
        }

        string resourcesRel = propsAssetPath.Replace('\\', '/');
        if (!resourcesRel.StartsWith("Assets/Resources/Data/Textures/", StringComparison.Ordinal))
        {
            error = "cubemap props must live under Assets/Resources/Data/Textures";
            return false;
        }
        string relUnderTextures = resourcesRel.Substring("Assets/Resources/Data/Textures/".Length);
        string package = relUnderTextures.Split('/')[0];
        string propsStem = Path.GetFileName(propsAssetPath);
        if (!propsStem.EndsWith(".props.txt", StringComparison.Ordinal))
        {
            error = "unexpected props filename";
            return false;
        }
        string cubemapName = propsStem.Substring(0, propsStem.Length - ".props.txt".Length);
        string assetPath = (Path.GetDirectoryName(resourcesRel) ?? resourcesRel).Replace('\\', '/')
            + "/" + cubemapName + ".cubemap";

        var faces = new Texture2D[6];
        for (int i = 0; i < 6; i++)
        {
            Texture faceTex = L2MaterialBuilder.LoadTextureForEval(faceRefs[i], package);
            Texture2D face = faceTex as Texture2D;
            if (face == null)
            {
                error = "face texture missing for " + faceRefs[i];
                return false;
            }
            faces[i] = face;
        }

        Cubemap cube = BuildCubemapFromFacesGpu(faces, cubemapName, out string buildErr);
        if (cube == null)
        {
            error = buildErr ?? "cubemap build failed";
            return false;
        }
        Cubemap existing = AssetDatabase.LoadAssetAtPath<Cubemap>(assetPath);
        if (existing != null)
            AssetDatabase.DeleteAsset(assetPath);
        AssetDatabase.CreateAsset(cube, assetPath);
        return true;
    }

    static Cubemap BuildCubemapFromFacesGpu(Texture2D[] faces, string name, out string error)
    {
        error = null;
        if (faces == null || faces.Length != 6 || faces[0] == null)
        {
            error = "need six cubemap faces";
            return null;
        }
        int size = faces[0].width;
        if (size <= 0 || faces[0].height != size)
        {
            error = "invalid face dimensions " + faces[0].width + "x" + faces[0].height;
            return null;
        }
        var cube = new Cubemap(size, TextureFormat.RGBA32, false)
        {
            name = name,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
        };
        Color[] flipped = new Color[size * size];
        CubemapFace[] order =
        {
            CubemapFace.PositiveX, CubemapFace.NegativeX, CubemapFace.PositiveY,
            CubemapFace.NegativeY, CubemapFace.PositiveZ, CubemapFace.NegativeZ,
        };
        for (int f = 0; f < 6; f++)
        {
            Texture2D src = faces[f];
            if (src == null || src.width != size || src.height != size)
            {
                UnityEngine.Object.DestroyImmediate(cube);
                error = "missing or mismatched face at index " + f;
                return null;
            }
            Color[] pixels = ReadFacePixelsViaBlit(src, out string faceErr);
            if (pixels == null)
            {
                UnityEngine.Object.DestroyImmediate(cube);
                error = faceErr;
                return null;
            }
            for (int y = 0; y < size; y++)
            {
                int srcRow = (size - 1 - y) * size;
                int dstRow = y * size;
                System.Array.Copy(pixels, srcRow, flipped, dstRow, size);
            }
            cube.SetPixels(flipped, order[f]);
        }
        cube.Apply(false, false);
        return cube;
    }

    static Color[] ReadFacePixelsViaBlit(Texture2D src, out string error)
    {
        error = null;
        RenderTexture rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32);
        Graphics.Blit(src, rt);
        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = rt;
        var scratch = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
        scratch.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0);
        scratch.Apply();
        Color[] pixels = scratch.GetPixels();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        UnityEngine.Object.DestroyImmediate(scratch);
        return pixels;
    }
}
#endif