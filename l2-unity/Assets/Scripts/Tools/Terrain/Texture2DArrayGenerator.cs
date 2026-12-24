#if (UNITY_EDITOR)
using System.IO;
using UnityEditor;
using UnityEngine;

public class Texture2DArrayGenerator : MonoBehaviour {
    public Texture2D[] sourceTextures; // Assign your source textures in the Inspector

    public bool generateMipmaps = true;
    public TextureFormat format = TextureFormat.RGBA32;

    void Start() {
        if (sourceTextures == null || sourceTextures.Length == 0) {
            return;
        }

        GenerateTexture2DArray(Path.Combine("Assets", "array.asset"));
    }

    // Pure-CPU in-memory build using corner-aligned bilinear linear resize (no GPU Graphics.Blit or sRGB roundtrip).
    public Texture2DArray BuildTexture2DArray(string label) {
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
        int width = sourceTextures[0].width;
        int height = sourceTextures[0].height;
        TextureFormat fmt = format;
        if (fmt == 0) fmt = TextureFormat.RGBA32;
        Texture2DArray textureArray = new Texture2DArray(width, height, sourceTextures.Length, fmt, generateMipmaps);

        for (int i = 0; i < sourceTextures.Length; i++) {
            Color32[] resized = L2TerrainMaskResizer.ResizeTextureCornerAligned(sourceTextures[i], width, height);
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

    public Texture2DArray GenerateTexture2DArray(string path) {
        Texture2DArray textureArray = BuildTexture2DArray(path);
        if (textureArray == null) return null;
        return SaveTexture2DArray(textureArray, path);
    }
}
#endif
