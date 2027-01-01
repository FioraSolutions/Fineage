#if UNITY_EDITOR
using System;
using System.IO;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds terrain <c>_Layers</c> <see cref="Texture2DArray"/> as BC7 (#2818): per-slice RGBA32 resize,
/// mip generation, BC7 compression, and <see cref="Texture2DArray.SetPixelData"/> for every mip level.
/// </summary>
public static class L2TerrainLayerArrayBuilder
{
    const TextureCompressionQuality Bc7Quality = TextureCompressionQuality.Best;

    public static Texture2DArray TryBuildBc7LayersArray(
        string label,
        string mapName,
        Texture2D[] sourceTextures,
        int targetWidth,
        int targetHeight)
    {
        if (sourceTextures == null || sourceTextures.Length == 0)
        {
            Debug.LogError("[Interlude terrain] L2TerrainLayerArrayBuilder: no source textures for " + label);
            return null;
        }

        if (!SystemInfo.SupportsTextureFormat(TextureFormat.BC7))
        {
            Debug.LogError("[Interlude terrain] " + mapName + ": BC7 is not supported on this platform; cannot build _Layers for " + label);
            return null;
        }

        if (targetWidth <= 0 || targetHeight <= 0)
        {
            Debug.LogError("[Interlude terrain] " + mapName + ": invalid _Layers target size " + targetWidth + "x" + targetHeight + " for " + label);
            return null;
        }

        if ((targetWidth & 3) != 0 || (targetHeight & 3) != 0)
        {
            Debug.LogError("[Interlude terrain] " + mapName + ": _Layers target " + targetWidth + "x" + targetHeight
                + " is not divisible by 4; BC7 encode is not attempted for " + label);
            return null;
        }

        for (int i = 0; i < sourceTextures.Length; i++)
        {
            if (sourceTextures[i] == null)
            {
                Debug.LogError("[Interlude terrain] " + mapName + ": overlay slice " + i + " is null for " + label);
                return null;
            }
        }

        int depth = sourceTextures.Length;
        FilterMode filterMode = FilterMode.Bilinear;
        TextureWrapMode wrapMode = TextureWrapMode.Repeat;
        int aniso = 1;

        string existingPath = label.Replace('\\', '/');
        if (File.Exists(Path.GetFullPath(Path.Combine(Application.dataPath, "..", existingPath))))
        {
            var existing = AssetDatabase.LoadAssetAtPath<Texture2DArray>(existingPath);
            if (existing != null)
            {
                filterMode = existing.filterMode;
                wrapMode = existing.wrapMode;
                aniso = existing.anisoLevel;
            }
        }

        Texture2DArray array = null;
        try
        {
            int mip0Slices = 0;
            Texture2D firstCompressed = null;
            try
            {
                firstCompressed = BuildCompressedSlice(mapName, sourceTextures[0], targetWidth, targetHeight, 0);
                if (firstCompressed == null)
                    return null;
                mip0Slices = firstCompressed.mipmapCount;
            }
            finally
            {
                if (firstCompressed != null)
                    UnityEngine.Object.DestroyImmediate(firstCompressed);
            }

            array = new Texture2DArray(
                targetWidth,
                targetHeight,
                depth,
                TextureFormat.BC7,
                mip0Slices,
                false);

            for (int slice = 0; slice < depth; slice++)
            {
                Texture2D compressedSlice = null;
                try
                {
                    compressedSlice = BuildCompressedSlice(mapName, sourceTextures[slice], targetWidth, targetHeight, slice);
                    if (compressedSlice == null)
                    {
                        if (array != null)
                        {
                            UnityEngine.Object.DestroyImmediate(array);
                            array = null;
                        }
                        return null;
                    }

                    if (compressedSlice.mipmapCount != mip0Slices)
                    {
                        Debug.LogError("[Interlude terrain] " + mapName + ": slice " + slice + " mip count "
                            + compressedSlice.mipmapCount + " != " + mip0Slices + " for " + label);
                        UnityEngine.Object.DestroyImmediate(array);
                        array = null;
                        return null;
                    }

                    if (!CopyAllMips(compressedSlice, array, slice, mapName, label))
                    {
                        UnityEngine.Object.DestroyImmediate(array);
                        array = null;
                        return null;
                    }
                }
                finally
                {
                    if (compressedSlice != null)
                        UnityEngine.Object.DestroyImmediate(compressedSlice);
                }
            }

            array.Apply(false, true);
            array.filterMode = filterMode;
            array.wrapMode = wrapMode;
            array.anisoLevel = aniso;
            array.mipMapBias = 0;
            return array;
        }
        catch (Exception ex)
        {
            Debug.LogError("[Interlude terrain] " + mapName + ": _Layers BC7 build failed for " + label + ": " + ex.Message);
            if (array != null)
                UnityEngine.Object.DestroyImmediate(array);
            return null;
        }
    }

    static Texture2D BuildCompressedSlice(
        string mapName,
        Texture2D source,
        int targetWidth,
        int targetHeight,
        int sliceIndex)
    {
        Texture2D decoded = null;
        Texture2D resizeSource = source;
        if (!source.isReadable)
        {
            decoded = TextureUtils.DuplicateReadable(source);
            if (decoded == null || !decoded.isReadable)
            {
                Debug.LogError("[Interlude terrain] " + mapName + ": overlay slice " + sliceIndex + " (" + source.name
                    + ") has no CPU-readable pixels for BC7 resize (import is not readable and source bytes could not be decoded).");
                return null;
            }
            resizeSource = decoded;
        }

        Color32[] resized;
        try
        {
            resized = L2TerrainMaskResizer.ResizeTexture(
                resizeSource,
                targetWidth,
                targetHeight,
                L2TerrainMaskResizer.ResizeMode.DiffuseCenterAlignedWrapped);
        }
        finally
        {
            if (decoded != null)
                UnityEngine.Object.DestroyImmediate(decoded);
        }

        var rgba = new Texture2D(targetWidth, targetHeight, TextureFormat.RGBA32, true, false);
        rgba.name = source.name + "_BC7Slice";
        rgba.filterMode = FilterMode.Bilinear;
        rgba.wrapMode = TextureWrapMode.Repeat;
        rgba.SetPixels32(resized, 0);
        rgba.Apply(true, false);

        try
        {
            EditorUtility.CompressTexture(rgba, TextureFormat.BC7, Bc7Quality);
        }
        catch (Exception ex)
        {
            Debug.LogError("[Interlude terrain] " + mapName + ": BC7 compression failed for overlay slice " + sliceIndex
                + " (" + source.name + "): " + ex.Message);
            UnityEngine.Object.DestroyImmediate(rgba);
            return null;
        }

        if (rgba.format != TextureFormat.BC7)
        {
            Debug.LogError("[Interlude terrain] " + mapName + ": overlay slice " + sliceIndex + " (" + source.name
                + ") is format " + rgba.format + " after CompressTexture; expected BC7.");
            UnityEngine.Object.DestroyImmediate(rgba);
            return null;
        }

        return rgba;
    }

    static bool CopyAllMips(Texture2D compressedSlice, Texture2DArray array, int arraySlice, string mapName, string label)
    {
        for (int mip = 0; mip < compressedSlice.mipmapCount; mip++)
        {
            NativeArray<byte> src = compressedSlice.GetPixelData<byte>(mip);
            if (!src.IsCreated || src.Length == 0)
            {
                Debug.LogError("[Interlude terrain] " + mapName + ": empty BC7 mip " + mip + " on slice " + arraySlice + " for " + label);
                return false;
            }

            try
            {
                array.SetPixelData(src, mip, arraySlice);
            }
            catch (Exception ex)
            {
                Debug.LogError("[Interlude terrain] " + mapName + ": SetPixelData failed slice " + arraySlice + " mip " + mip
                    + " for " + label + ": " + ex.Message);
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Builds and writes <paramref name="savePath"/> only when BC7 encoding succeeds;
    /// otherwise leaves any existing asset bytes untouched.
    /// </summary>
    public static Texture2DArray TryBuildAndPersistBc7Layers(
        string savePath,
        string mapName,
        Texture2D[] sourceTextures,
        int targetWidth,
        int targetHeight)
    {
        Texture2DArray built = TryBuildBc7LayersArray(savePath, mapName, sourceTextures, targetWidth, targetHeight);
        if (built == null)
            return null;
        try
        {
            return Texture2DArrayGenerator.SaveTexture2DArray(built, savePath);
        }
        finally
        {
            if (built != null)
                UnityEngine.Object.DestroyImmediate(built);
        }
    }
}
#endif