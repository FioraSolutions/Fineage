#if (UNITY_EDITOR)
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public partial class TerrainConverter
{
    private static Mesh SaveMesh(string saveFolder, GameObject destObject, bool safenet) {
        Mesh convertedTerrainMesh = destObject.GetComponent<MeshFilter>().sharedMesh;
        string filename = mapToConvert + "_Mesh.asset";
        if(safenet) {
            filename = "Safenet_Mesh.asset";
        }
        string saveMeshPath = Path.Combine(saveFolder, filename).Replace("\\", "/");
        // Overwritten in place so the mesh keeps its guid across rebakes; the prefab, MeshFilter and
        // MeshCollider reference it by guid.
        return MeshSaverEditor.SaveMeshToPath(convertedTerrainMesh, saveMeshPath, false, true);
    }

    private static Material GenerateMaterial(string saveFolder, L2TerrainInfo terrainInfo) {
        // Opaque base + L2TerrainLayerStack overlays (Modulate2X). The Lit
        // Shader Graphs/TerrainAlphamapDouble path does not attach the stack, so
        // splat overlays never draw and URP lighting washes the base to white.
        Shader baseShader = Shader.Find(L2TerrainLayerStack.BaseShaderName);
        if (baseShader == null) {
            string path = Path.Combine(saveFolder, mapToConvert + "_Mat.mat").Replace("\\", "/");
            throw new InvalidOperationException(
                "[Interlude terrain] " + mapToConvert + ": shader "
                + L2TerrainLayerStack.BaseShaderName + " missing; cannot write terrain material at " + path);
        }
        Material terrainMat = new Material(baseShader);

        // Generate alphamap
        Texture2D[] alphaMaps = new Texture2D[terrainInfo.uvLayers.Count - 1];
        Texture2D[] layers = new Texture2D[terrainInfo.uvLayers.Count - 1];
        int maskWidth = 0;
        int maskHeight = 0;

        // Per-slot truth for _Layer_N_Enabled, decided by the same rule the runtime uses.
        bool[] layerOn = new bool[Mathf.Max(terrainInfo.uvLayers.Count, L2TerrainOverlayRule.ToggleSlotCount + 1)];

        for (int i = 0; i < terrainInfo.uvLayers.Count; i++) {
            L2TerrainLayer uvl = terrainInfo.uvLayers[i];
            if (i > 0) {
                alphaMaps[i - 1] = uvl.alphaMap;
                layers[i - 1] = uvl.texture;
                // Overlay without an official AlphaMap is logged at parse and cannot paint.
                bool paint = L2TerrainOverlayRule.IsEnabled(uvl.texture, uvl.alphaMap);
                layerOn[i] = paint;
                if (paint) {
                    // Every official AlphaMap of a tile is the same size (ToMaskmap is one
                    // tile per axis); the array build resizes them all to the first one.
                    if (maskWidth == 0) {
                        maskWidth = uvl.alphaMap.width;
                        maskHeight = uvl.alphaMap.height;
                    } else if (uvl.alphaMap.width != maskWidth || uvl.alphaMap.height != maskHeight) {
                        Debug.LogError(
                            "[TerrainUv] " + mapToConvert + " layer " + i + " AlphaMap is "
                            + uvl.alphaMap.width + "x" + uvl.alphaMap.height + " but layer "
                            + i + "'s stack mate is " + maskWidth + "x" + maskHeight
                            + "; one tile has one mask size.");
                    }
                }
            } else if (uvl.texture == null) {
                // TerrainBaseModulate2X samples _Layer_0 as the opaque base.
                // An empty slot uses the shader default white, which is not the official diffuse.
                Debug.LogError(
                    "[TerrainUv] " + mapToConvert + " layer 0 diffuse missing ("
                    + uvl.diffuseTextureRef
                    + "). _Layer_0 is left empty; the shader default is not the official base.");
            } else {
                // uvl.texture may be a readable in-memory copy for the array build;
                // a .mat only serializes a reference to the imported asset.
                string basePath = TextureUtils.GetTexturePath(uvl.diffuseTextureRef);
                Texture2D baseAsset = AssetDatabase.LoadAssetAtPath<Texture2D>(basePath);
                if (baseAsset == null) {
                    Debug.LogError(
                        "[TerrainUv] " + mapToConvert + " layer 0 diffuse " + uvl.diffuseTextureRef
                        + " is not an imported asset at " + basePath + ". _Layer_0 is left empty.");
                } else {
                    terrainMat.SetTexture("_Layer_0", baseAsset);
                }
            }

            if (i >= L2TerrainLayerUv.ShaderLayerCap) {
                Debug.LogError("[TerrainUv] layer " + i + " " + uvl.diffuseTextureRef + " exceeds shader property _Layer_" + i);
                continue;
            }
            var repeatErrors = new List<string>();
            if (!L2TerrainLayerUv.TryRepeat(
                    terrainInfo.terrainScale.x, terrainInfo.terrainScale.y, uvl.uScale, uvl.vScale, uvl.uPan, uvl.vPan,
                    uvl.diffuseTextureRef, repeatErrors, out Vector4 repeat)) {
                for (int e = 0; e < repeatErrors.Count; e++)
                    Debug.LogError(repeatErrors[e] + " on " + mapToConvert);
                continue;
            }
            terrainMat.SetVector("_Layer_" + i + "_UV", repeat);
            terrainMat.SetVector("_Layer_" + i + "_Xform", new Vector4(uvl.textureRotation, uvl.textureMapAxis, uvl.useAlpha ? 1f : 0f, 0f));
        }

        // Slice i is official overlay layer i+1. Do not cap the count. Trailing
        // overlays that have no AlphaMap (already LogError at parse) are omitted
        // from the arrays and stay disabled. A hole before a later valid overlay
        // is filled with a 1x1 clear placeholder so later slices keep their
        // official index; those hole layers stay disabled and are not a substitute mask.
        int lastPaintable = -1;
        for (int i = 0; i < alphaMaps.Length; i++) {
            if (alphaMaps[i] != null && layers[i] != null)
                lastPaintable = i;
        }
        if (lastPaintable >= 0) {
            Texture2D[] tightAlpha = new Texture2D[lastPaintable + 1];
            Texture2D[] tightLayers = new Texture2D[lastPaintable + 1];
            int layerW = 0, layerH = 0, maskW = 0, maskH = 0;
            for (int i = 0; i <= lastPaintable; i++) {
                if (layers[i] != null) {
                    layerW = layers[i].width;
                    layerH = layers[i].height;
                }
                if (alphaMaps[i] != null) {
                    maskW = alphaMaps[i].width;
                    maskH = alphaMaps[i].height;
                }
            }
            Texture2D holeLayer = null;
            Texture2D holeMask = null;
            for (int i = 0; i <= lastPaintable; i++) {
                tightAlpha[i] = alphaMaps[i];
                tightLayers[i] = layers[i];
                if (tightLayers[i] == null) {
                    if (holeLayer == null)
                        holeLayer = MakeIndexPlaceholderTexture(layerW, layerH);
                    tightLayers[i] = holeLayer;
                }
                if (tightAlpha[i] == null) {
                    if (holeMask == null)
                        holeMask = MakeIndexPlaceholderTexture(maskW, maskH);
                    tightAlpha[i] = holeMask;
                }
            }
            alphaMaps = tightAlpha;
            layers = tightLayers;
        } else {
            alphaMaps = new Texture2D[0];
            layers = new Texture2D[0];
        }

        // Build Texture2D array for textures. Must live on the base mat:
        // TerrainBaseModulate2X declares _Layers so the reference serializes;
        // L2TerrainLayerStack reads it when building overlay draw materials.
        if (layers.Length > 0) {
            texture2DArrayGenerator.sourceTextures = layers;
            string saveLayerPath = Path.Combine(saveFolder, mapToConvert + "_Layer.asset");
            Texture2DArray layerArray = texture2DArrayGenerator.GenerateTexture2DArray(saveLayerPath);
            terrainMat.SetTexture("_Layers", layerArray);
            if (terrainMat.GetTexture("_Layers") == null) {
                Debug.LogError(
                    "[TerrainUv] " + mapToConvert
                    + ": _Layers did not stick on " + L2TerrainLayerStack.BaseShaderName
                    + "; AlphaMap overlays will not paint.");
            }
        }

        // Build Texture2D array for alphamaps.
        // Official 1K splat masks are grayscale (R=G=B). Stored as R8 without mips so
        // many official layers stay well under GitHub's 100MB file cap. Diffuse _Layers
        // arrays stay RGBA32 and mipmapped.
        if (alphaMaps.Length > 0) {
            bool prevMips = texture2DArrayGenerator.generateMipmaps;
            TextureFormat prevFmt = texture2DArrayGenerator.format;
            texture2DArrayGenerator.generateMipmaps = false;
            texture2DArrayGenerator.format = TextureFormat.R8;
            texture2DArrayGenerator.sourceTextures = alphaMaps;
            string saveAlphamapPath = Path.Combine(saveFolder, mapToConvert + "_Alphamap.asset");
            Texture2DArray alphamaps = texture2DArrayGenerator.GenerateTexture2DArray(saveAlphamapPath);
            texture2DArrayGenerator.generateMipmaps = prevMips;
            texture2DArrayGenerator.format = prevFmt;
            terrainMat.SetTexture("_Splatmaps", alphamaps);
            if (alphamaps != null) {
                maskWidth = alphamaps.width;
                maskHeight = alphamaps.height;
            }
        }

        // Write _Layer_N_Enabled from the rule above, once the arrays exist. Every toggle
        // slot the base shader declares gets a value: a slot with no official layer, or a
        // layer whose slice the baked arrays cannot serve, is written as 0 rather than
        // keeping the shader default 1 and being dropped silently at draw time.
        Texture2DArray bakedLayers = terrainMat.GetTexture("_Layers") as Texture2DArray;
        Texture2DArray bakedSplatmaps = terrainMat.GetTexture("_Splatmaps") as Texture2DArray;
        for (int slot = 1; slot <= L2TerrainOverlayRule.ToggleSlotCount; slot++) {
            bool on = slot < layerOn.Length && layerOn[slot]
                && L2TerrainOverlayRule.IsEnabled(bakedLayers, bakedSplatmaps, L2TerrainOverlayRule.SliceOf(slot));
            terrainMat.SetFloat("_Layer_" + slot + "_Enabled", on ? 1.0f : 0.0f);
        }
        for (int slot = 1; slot < layerOn.Length; slot++) {
            if (!layerOn[slot])
                continue;
            // Slots past the shader toggles are not an error: the base shader declares no
            // _Layer_N_Enabled there, and the stack's rule is "no toggle means on", which is
            // the same answer the bake had. Only a missing array slice is a real gap.
            if (slot <= L2TerrainOverlayRule.ToggleSlotCount
                && (bakedLayers == null || bakedSplatmaps == null
                    || !L2TerrainOverlayRule.IsEnabled(bakedLayers, bakedSplatmaps, L2TerrainOverlayRule.SliceOf(slot))))
                Debug.LogError(
                    "[TerrainUv] " + mapToConvert + " layer " + slot
                    + " has a diffuse and an AlphaMap but the baked arrays are missing its slice;"
                    + " the layer is written off instead of drawing from a partial stack.");
        }

        // One splat law for mesh UV and mask UV, published by the bake from the sheet grid.
        // xy is the heightmap size (vertices), zw is the alpha-map size (texels). A sheet
        // with no mask array still reports a defined pair (zw = xy, identity) so the
        // overlay stack can validate the property instead of falling back at draw time;
        // with no _Splatmaps depth there is no overlay to sample it.
        if (maskWidth <= 0 || maskHeight <= 0) {
            maskWidth = grid.Width;
            maskHeight = grid.Height;
        }
        terrainMat.SetVector("_L2TerrainSplatGrid", new Vector4(grid.Width, grid.Height, maskWidth, maskHeight));

        return terrainMat;
    }

    // 1x1 clear texel used only to keep Texture2DArray slice indices when an
    // official overlay in the middle of the stack is missing a texture or mask.
    // The corresponding _Layer_N_Enabled stays 0; this is not an official mask.
    static Texture2D MakeIndexPlaceholderTexture(int width, int height) {
        int w = Mathf.Max(1, width);
        int h = Mathf.Max(1, height);
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.name = "InterludeMissingOverlayPlaceholder";
        t.SetPixels(new Color[w * h]);
        t.Apply(false, true);
        return t;
    }
}
#endif
