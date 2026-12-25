#if (UNITY_EDITOR)
using System.IO;
using UnityEditor;
using UnityEngine;

public class Texture2DArrayGenerator : MonoBehaviour {
    public Texture2D[] sourceTextures; // Assign your source textures in the Inspector

    public bool generateMipmaps = true;
    public TextureFormat format = TextureFormat.RGBA32;
    public L2TerrainMaskResizer.ResizeMode resizeMode = L2TerrainMaskResizer.ResizeMode.DiffuseCenterAlignedWrapped;

    void Start() {
        if (sourceTextures == null || sourceTextures.Length == 0) {
            return;
        }

        GenerateTexture2DArray(Path.Combine("Assets", "array.asset"));
    }

    // Pure-CPU in-memory build using the selected linear resize mode (no GPU Graphics.Blit or sRGB roundtrip).
    // When targetWidth/targetHeight are <= 0, falls back to sourceTextures[0] dimensions.
    public Texture2DArray BuildTexture2DArray(
        string label,
        int targetWidth = 0,
        int targetHeight = 0,
        L2TerrainMaskResizer.ResizeMode? modeOverride = null) {
        if (sourceTextures == null || sourceTextures.Length == 0) {
            Debug.LogError("[Interlude terrain] Texture2DArrayGenerator: no source textures for " + label);
            return null;
        }
        for (int i = 0; i < sourceTextures.Length; i++) {
            if (sourceTextures[i] == null) {
                Debug.LogError("[Interlude terrain] Texture2DArrayGenerator: sourceTextures[" + i + "] is null for " + label);
                return null;
            }
        }
        int width = targetWidth > 0 ? targetWidth : sourceTextures[0].width;
        int height = targetHeight > 0 ? targetHeight : sourceTextures[0].height;
        TextureFormat fmt = format;
        if (fmt == 0) fmt = TextureFormat.RGBA32;
        L2TerrainMaskResizer.ResizeMode mode = modeOverride ?? resizeMode;
        Texture2DArray textureArray = new Texture2DArray(width, height, sourceTextures.Length, fmt, generateMipmaps);

        for (int i = 0; i < sourceTextures.Length; i++) {
            Color32[] resized = L2TerrainMaskResizer.ResizeTexture(sourceTextures[i], width, height, mode);
            if (fmt == TextureFormat.R8 || fmt == TextureFormat.Alpha8 || fmt == TextureFormat.BC4) {
                var g = new Color32[resized.Length];
                for (int px = 0; px < resized.Length; px++) {
                    byte r = resized[px].r;
                    g[px] = new Color32(r, r, r, r);
                }
                textureArray.SetPixels32(g, i, 0);
            } else {
                textureArray.SetPixels32(resized, i, 0);
            }
        }

        textureArray.Apply(generateMipmaps, false);

        textureArray.filterMode = FilterMode.Bilinear;
        textureArray.wrapMode = TextureWrapMode.Repeat;
        textureArray.mipMapBias = 0;
        return textureArray;
    }

    public static Texture2DArray SaveTexture2DArray(Texture2DArray textureArray, string path) {
        if (textureArray == null) return null;
        if (AssetDatabase.LoadAssetAtPath<Texture2DArray>(path) != null) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(textureArray, path);
        AssetDatabase.SaveAssets();
        return textureArray;
    }

    public Texture2DArray GenerateTexture2DArray(string path, int targetWidth = 0, int targetHeight = 0) {
        Texture2DArray textureArray = BuildTexture2DArray(path, targetWidth, targetHeight);
        if (textureArray == null) return null;
        return SaveTexture2DArray(textureArray, path);
    }
}
#endif
