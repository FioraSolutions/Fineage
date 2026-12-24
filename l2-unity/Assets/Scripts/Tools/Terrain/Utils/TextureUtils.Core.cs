#if (UNITY_EDITOR) 
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

public partial class TextureUtils
{
    public static Texture2D FlipTextureVertically(Texture2D originalTexture) {
        originalTexture = DuplicateReadable(originalTexture);
        int width = originalTexture.width;
        int height = originalTexture.height;

        Texture2D flippedTexture = new Texture2D(width, height);
        Color[] originalPixels = originalTexture.GetPixels();
        Color[] flippedPixels = new Color[originalPixels.Length];

        for (int y = 0; y < height; y++) {
            for (int x = 0; x < width; x++) {
                int sourceIndex = x + (height - y - 1) * width;
                int targetIndex = x + y * width;
                flippedPixels[targetIndex] = originalPixels[sourceIndex];
            }
        }

        flippedTexture.SetPixels(flippedPixels);
        flippedTexture.Apply();

        return flippedTexture;
    }

    public static Texture2D RotateTexture(Texture2D original) {
        original = DuplicateReadable(original);
        int width = original.width;
        int height = original.height;

        Color[] pixels = original.GetPixels();
        Color[] rotatedPixels = new Color[width * height];

        for (int y = 0; y < height; y++) {
            for (int x = 0; x < width; x++) {
                // Calculate the new coordinates for the rotated pixel
                int newX = height - y - 1;
                int newY = x;

                // Calculate the indices in the 1D pixel arrays
                int originalIndex = y * width + x;
                int rotatedIndex = newY * height + newX;

                // Copy the pixel data
                rotatedPixels[rotatedIndex] = pixels[originalIndex];
            }
        }

        // Create a new Texture2D to store the rotated pixels
        Texture2D rotatedTexture = new Texture2D(height, width);
        rotatedTexture.SetPixels(rotatedPixels);
        rotatedTexture.Apply();

        return rotatedTexture;
    }

    public static Texture2D LoadTexture2DFromInfo(string info, int size) {
        string path = GetTexturePath(info);
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (texture != null && texture.isReadable)
            return texture;

        string fullPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", path));
        if (!File.Exists(fullPath))
            return texture;

        var loaded = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!loaded.LoadImage(File.ReadAllBytes(fullPath)))
            return texture;
        return loaded;
    }

    /// <summary>
    /// Loads a texture for a bake and refuses to substitute anything. Returns the importable asset
    /// when it is readable, or a texture decoded from the file bytes; in both cases the pixels are
    /// real. A missing file, a missing asset, or bytes that do not decode throw with the caller's
    /// context (tile, layer slot, expected path) instead of handing back a blank texture that would
    /// paint the ground grey with no error in the log.
    /// </summary>
    public static Texture2D LoadTexture2DStrict(string info, int size, string context) {
        string path = GetTexturePath(info);
        string fullPath = path == null ? null : Path.GetFullPath(Path.Combine(Application.dataPath, "..", path));

        Texture2D texture = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (texture != null && texture.isReadable) {
            texture.filterMode = FilterMode.Bilinear;
            return texture;
        }

        if (fullPath == null || !File.Exists(fullPath)) {
            throw new InvalidOperationException(
                context + ": texture is not on disk (ref=" + (info ?? "(null)") + ", assetPath=" + (path ?? "(null)")
                + "). Re-run the texture extract; the bake does not substitute a blank texture.");
        }

        byte[] bytes = File.ReadAllBytes(fullPath);
        var loaded = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!loaded.LoadImage(bytes)) {
            throw new InvalidOperationException(
                context + ": texture bytes do not decode (ref=" + info + ", assetPath=" + path
                + "). The bake stops instead of painting a blank texture.");
        }

        // Kept apart from the asset on purpose: nothing names a layer after this, and nothing reads
        // Texture2D.name as data. The name exists only so debug tools can say which texture it is.
        loaded.name = Path.GetFileNameWithoutExtension(fullPath);
        loaded.filterMode = FilterMode.Bilinear;
        return loaded;
    }

    /// <summary>True only for an explicit <c>Texture=None</c> in TerrainInfo (not a missing ref).</summary>
    public static bool IsTerrainLayerDiffuseUnspecified(string diffuseTextureRef) =>
        diffuseTextureRef != null
        && diffuseTextureRef.IndexOf("Texture=None", StringComparison.OrdinalIgnoreCase) >= 0;

    /// <summary>
    /// TerrainLayer assets must reference importable project textures. <see cref="LoadTexture2DStrict"/>
    /// may return an in-memory decode when the import is not CPU-readable; assigning that to
    /// <see cref="TerrainLayer.diffuseTexture"/> serializes as null on save. Returns null for explicit
    /// <c>Texture=None</c> without throwing.
    /// </summary>
    public static Texture2D ResolveTerrainLayerDiffuseAsset(string diffuseTextureRef, Texture2D loaded, string context)
    {
        if (IsTerrainLayerDiffuseUnspecified(diffuseTextureRef))
            return null;

        if (string.IsNullOrEmpty(diffuseTextureRef))
        {
            if (loaded != null)
            {
                string loadedPath = AssetDatabase.GetAssetPath(loaded);
                if (!string.IsNullOrEmpty(loadedPath))
                    return loaded;
            }

            throw new InvalidOperationException(
                context + ": terrain diffuse is not a persistent project texture (ref=(null), assetPath=(null)). "
                + "Re-run the texture extract; the bake does not write null TerrainLayer diffuse bindings.");
        }

        string path = GetTexturePath(diffuseTextureRef);
        if (!string.IsNullOrEmpty(path))
        {
            Texture2D asset = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (asset != null)
                return asset;
        }

        if (loaded != null)
        {
            string loadedPath = AssetDatabase.GetAssetPath(loaded);
            if (!string.IsNullOrEmpty(loadedPath))
                return loaded;
        }

        string assetPath = GetTexturePath(diffuseTextureRef);
        throw new InvalidOperationException(
            context + ": terrain diffuse is not a persistent project texture (ref=" + diffuseTextureRef
            + ", assetPath=" + (assetPath ?? "(null)")
            + "). Re-run the texture extract; the bake does not write null TerrainLayer diffuse bindings.");
    }

    public static Texture2D DuplicateReadable(Texture2D source) {
        if (source == null)
            return null;
        if (source.isReadable)
            return source;

        string path = AssetDatabase.GetAssetPath(source);
        if (!string.IsNullOrEmpty(path)) {
            string fullPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", path));
            if (File.Exists(fullPath)) {
                var loaded = new Texture2D(2, 2, TextureFormat.RGBA32, source.mipmapCount > 1, source.isDataSRGB);
                if (loaded.LoadImage(File.ReadAllBytes(fullPath)))
                    return loaded;
            }
        }

        var rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
        Graphics.Blit(source, rt);
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, source.mipmapCount > 1, source.isDataSRGB);
        copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
        copy.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        return copy;
    }
}
#endif
