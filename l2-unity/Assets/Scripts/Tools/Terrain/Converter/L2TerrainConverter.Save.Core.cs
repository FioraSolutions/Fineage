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
        // Retail 257×257 sheets keep every lattice vertex; MeshUtility.Optimize drops unused verts.
        bool optimizeOnSave = optimizeMesh && convertedTerrainMesh.vertexCount <= 0xFFFF;
        return MeshSaverEditor.SaveMeshToPath(convertedTerrainMesh, saveMeshPath, false, optimizeOnSave);
    }

    internal static void EnsureBaseLayerReadyForMaterialWrite(string mapToConvert, L2TerrainInfo terrainInfo)
    {
        L2TerrainLayer[] slots = L2TerrainSourceSlotRule.PlaceBySourceSlot(mapToConvert, terrainInfo.uvLayers);
        int slotCount = slots.Length;
        if (slotCount == 0 || L2TerrainSourceSlotRule.IsEmptyInSource(slots[0]))
        {
            string msg = "[TerrainUv] " + mapToConvert
                + ": base layer slot 0 is missing or empty (Texture=None). The terrain material is not written.";
            Debug.LogError(msg);
            throw new InvalidOperationException(msg);
        }

        // Same slot rules as GenerateMaterial: fail before mesh bake so destObject never enters the scene.
        for (int i = 0; i < slotCount; i++)
        {
            L2TerrainSourceSlotRule.SlotKind kind = L2TerrainSourceSlotRule.Classify(mapToConvert, slots, i);
            if (kind == L2TerrainSourceSlotRule.SlotKind.Empty
                || kind == L2TerrainSourceSlotRule.SlotKind.SkippedTrailingNoAlphaMap)
                continue;
        }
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

        // Slots are addressed by their source Layers(N) index, never by position in the parsed list:
        // the dump can skip slots (22_22 lists 0..9 and 31), and renumbering would move masks.
        EnsureBaseLayerReadyForMaterialWrite(mapToConvert, terrainInfo);
        L2TerrainLayer[] slots = L2TerrainSourceSlotRule.PlaceBySourceSlot(mapToConvert, terrainInfo.uvLayers);
        int slotCount = slots.Length;

        // Generate alphamap
        Texture2D[] alphaMaps = new Texture2D[Math.Max(slotCount - 1, 0)];
        Texture2D[] layers = new Texture2D[Math.Max(slotCount - 1, 0)];
        int maskWidth = 0;
        int maskHeight = 0;

        // Per-slot truth for _Layer_N_Enabled, decided by the same rule the runtime uses.
        bool[] layerOn = new bool[Math.Max(slotCount, L2TerrainOverlayRule.ToggleSlotCount + 1)];

        for (int i = 0; i < slotCount; i++) {
            L2TerrainLayer uvl = slots[i];
            // Empty slot (Texture=None, no Texture, or not listed in the dump): skip cleanly and keep
            // the slot number reserved. Emptiness comes from the source reference, not from a null texture.
            L2TerrainSourceSlotRule.SlotKind kind = L2TerrainSourceSlotRule.Classify(mapToConvert, slots, i);
            if (kind == L2TerrainSourceSlotRule.SlotKind.Empty
                || kind == L2TerrainSourceSlotRule.SlotKind.SkippedTrailingNoAlphaMap) {
                continue;
            }

            if (i > 0) {
                alphaMaps[i - 1] = uvl.alphaMap;
                string overlayDiffuseContext = "Tile " + mapToConvert + " UV layer " + uvl.sourceIndex + " diffuse";
                layers[i - 1] = TextureUtils.ResolveTerrainLayerDiffuseAsset(
                    uvl.diffuseTextureRef, uvl.texture, overlayDiffuseContext);
                layerOn[i] = L2TerrainOverlayRule.IsEnabled(uvl.texture, uvl.alphaMap);
                // Official tiles can mix AlphaMap sizes (e.g. 128, 256, 512); build _Splatmaps at the
                // per-axis maximum so every mask is upscaled (never downsampled) with corner-aligned resize.
                if (uvl.alphaMap.width > maskWidth) maskWidth = uvl.alphaMap.width;
                if (uvl.alphaMap.height > maskHeight) maskHeight = uvl.alphaMap.height;
            } else {
                // uvl.texture may be a readable in-memory copy for the array build;
                // a .mat only serializes a reference to the imported asset.
                string basePath = TextureUtils.GetTexturePath(uvl.diffuseTextureRef);
                Texture2D baseAsset = AssetDatabase.LoadAssetAtPath<Texture2D>(basePath);
                if (baseAsset == null) {
                    throw new InvalidOperationException(
                        "[TerrainUv] " + mapToConvert + " layer slot 0 diffuse " + uvl.diffuseTextureRef
                        + " is not an imported asset at " + basePath + ". The terrain material is not written.");
                }
                terrainMat.SetTexture("_Layer_0", baseAsset);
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
                throw new InvalidOperationException(
                    "[TerrainUv] " + mapToConvert + " layer slot " + i + ": "
                    + string.Join("; ", repeatErrors) + ". The terrain material is not written.");
            }
            terrainMat.SetVector("_Layer_" + i + "_UV", repeat);
            terrainMat.SetVector("_Layer_" + i + "_Xform", new Vector4(uvl.textureRotation, uvl.textureMapAxis, uvl.useAlpha ? 1f : 0f, 0f));
        }

        // Slice i is official overlay layer i+1. Do not cap the count. Trailing
        // overlays that have no AlphaMap (warned and skipped as SkippedTrailingNoAlphaMap) are omitted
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
            int layerMaxW = 0, layerMaxH = 0, maskW = 0, maskH = 0;
            for (int i = 0; i <= lastPaintable; i++) {
                if (layers[i] != null) {
                    if (L2TerrainOverlayArrayBakePolicy.TryGetOverlaySourceExtent(
                            layers[i], mapToConvert, i + 1, out int srcW, out int srcH)) {
                        if (srcW > layerMaxW) layerMaxW = srcW;
                        if (srcH > layerMaxH) layerMaxH = srcH;
                    } else {
                        throw new InvalidOperationException(
                            "[TerrainUv] " + mapToConvert + ": overlay slice " + (i + 1)
                            + " diffuse extent could not be validated; _Layers array is not written.");
                    }
                }
                if (alphaMaps[i] != null) {
                    if (alphaMaps[i].width > maskW) maskW = alphaMaps[i].width;
                    if (alphaMaps[i].height > maskH) maskH = alphaMaps[i].height;
                }
            }
            Texture2D holeLayer = null;
            Texture2D holeMask = null;
            for (int i = 0; i <= lastPaintable; i++) {
                tightAlpha[i] = alphaMaps[i];
                tightLayers[i] = layers[i];
                if (tightLayers[i] == null) {
                    if (holeLayer == null)
                        holeLayer = MakeIndexPlaceholderTexture(layerMaxW, layerMaxH);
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

        // Build both Texture2DArrays in memory BEFORE persisting either to disk so a failure
        // in either array leaves existing committed _Layer.asset / _Alphamap.asset untouched.
        Texture2DArray builtLayerArray = null;
        string saveLayerPath = Path.Combine(saveFolder, mapToConvert + "_Layer.asset");
        if (layers.Length > 0) {
            if (!L2TerrainOverlayArrayBakePolicy.TryComputeMaxOverlayDiffuseExtent(
                    layers, mapToConvert, out int layerMaxW, out int layerMaxH)) {
                throw new InvalidOperationException(
                    "[TerrainUv] " + mapToConvert + ": overlay diffuse extents are invalid; _Layers array is not built.");
            }

            builtLayerArray = L2TerrainLayerArrayBuilder.TryBuildBc7LayersArray(
                saveLayerPath,
                mapToConvert,
                layers,
                layerMaxW,
                layerMaxH);
            if (builtLayerArray == null) {
                throw new InvalidOperationException(
                    "[TerrainUv] " + mapToConvert + ": failed to build BC7 _Layers Texture2DArray.");
            }
        }

        Texture2DArray builtAlphamapArray = BuildAlphamapArray(saveFolder, alphaMaps, maskWidth, maskHeight);
        if (builtAlphamapArray == null && alphaMaps.Length > 0) {
            if (builtLayerArray != null) UnityEngine.Object.DestroyImmediate(builtLayerArray);
            throw new InvalidOperationException(
                "[TerrainUv] " + mapToConvert + ": failed to build _Splatmaps Texture2DArray.");
        }
        string saveAlphamapPath = Path.Combine(saveFolder, mapToConvert + "_Alphamap.asset");

        if (builtLayerArray != null) {
            Texture2DArray persistedLayers = Texture2DArrayGenerator.SaveTexture2DArray(builtLayerArray, saveLayerPath);
            if (persistedLayers == null) {
                throw new InvalidOperationException(
                    "[TerrainUv] " + mapToConvert + ": failed to persist _Layer.asset at " + saveLayerPath);
            }
            terrainMat.SetTexture("_Layers", persistedLayers);
            if (terrainMat.GetTexture("_Layers") == null) {
                Debug.LogError(
                    "[TerrainUv] " + mapToConvert
                    + ": _Layers did not stick on " + L2TerrainLayerStack.BaseShaderName
                    + "; AlphaMap overlays will not paint.");
            }
        }

        if (builtAlphamapArray != null) {
            Texture2DArray persistedSplatmaps = Texture2DArrayGenerator.SaveTexture2DArray(builtAlphamapArray, saveAlphamapPath);
            if (persistedSplatmaps == null) {
                throw new InvalidOperationException(
                    "[TerrainUv] " + mapToConvert + ": failed to persist _Alphamap.asset at " + saveAlphamapPath);
            }
            terrainMat.SetTexture("_Splatmaps", persistedSplatmaps);
            maskWidth = builtAlphamapArray.width;
            maskHeight = builtAlphamapArray.height;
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
        var retailSheet = TerrainRetailVertexGrid.FromHeightmap(grid);
        terrainMat.SetVector("_L2TerrainSplatGrid",
            new Vector4(retailSheet.VertexWidth, retailSheet.VertexHeight, maskWidth, maskHeight));

        return terrainMat;
    }

    // 1x1 clear texel used only to keep Texture2DArray slice indices when an
    // official overlay in the middle of the stack is missing a texture or mask.
    // The corresponding _Layer_N_Enabled stays 0; this is not an official mask.
    internal static Texture2DArray BuildAlphamapArray(
        string saveFolder,
        L2TerrainInfo terrainInfo,
        Texture2DArrayGenerator generator = null)
    {
        Texture2DArrayGenerator gen = generator ?? texture2DArrayGenerator;
        if (gen == null)
        {
            const string msg = "[TerrainConverter] BuildAlphamapArray requires a Texture2DArrayGenerator; pass one or run inside ConvertTerrainToMesh.";
            Debug.LogError(msg);
            throw new InvalidOperationException(msg);
        }
        L2TerrainLayer[] slots = L2TerrainSourceSlotRule.PlaceBySourceSlot(mapToConvert, terrainInfo.uvLayers);
        int slotCount = slots.Length;
        Texture2D[] alphaMaps = new Texture2D[Math.Max(slotCount - 1, 0)];
        int maskWidth = 0;
        int maskHeight = 0;
        for (int i = 0; i < slotCount; i++)
        {
            L2TerrainSourceSlotRule.SlotKind kind = L2TerrainSourceSlotRule.Classify(mapToConvert, slots, i);
            if (kind == L2TerrainSourceSlotRule.SlotKind.Empty
                || kind == L2TerrainSourceSlotRule.SlotKind.SkippedTrailingNoAlphaMap)
                continue;
            if (i > 0)
            {
                alphaMaps[i - 1] = slots[i].alphaMap;
                if (slots[i].alphaMap != null)
                {
                    if (slots[i].alphaMap.width > maskWidth) maskWidth = slots[i].alphaMap.width;
                    if (slots[i].alphaMap.height > maskHeight) maskHeight = slots[i].alphaMap.height;
                }
            }
        }

        int lastPaintable = -1;
        for (int i = 0; i < alphaMaps.Length; i++)
        {
            if (alphaMaps[i] != null)
                lastPaintable = i;
        }

        if (lastPaintable < 0)
            return null;

        var committed = AssetDatabase.LoadAssetAtPath<Texture2DArray>(
            Path.Combine(saveFolder, mapToConvert + "_Alphamap.asset").Replace("\\", "/"));
        if (committed != null)
        {
            if (committed.width > maskWidth) maskWidth = committed.width;
            if (committed.height > maskHeight) maskHeight = committed.height;
        }

        var tightAlpha = new Texture2D[lastPaintable + 1];
        int maskW = 0, maskH = 0;
        for (int i = 0; i <= lastPaintable; i++)
        {
            if (alphaMaps[i] != null)
            {
                if (alphaMaps[i].width > maskW) maskW = alphaMaps[i].width;
                if (alphaMaps[i].height > maskH) maskH = alphaMaps[i].height;
            }
        }

        Texture2D holeMask = null;
        for (int i = 0; i <= lastPaintable; i++)
        {
            tightAlpha[i] = alphaMaps[i];
            if (tightAlpha[i] == null)
            {
                if (holeMask == null)
                    holeMask = MakeIndexPlaceholderTexture(maskW, maskH);
                tightAlpha[i] = holeMask;
            }
        }

        return BuildAlphamapArray(saveFolder, tightAlpha, maskWidth, maskHeight, gen);
    }

    static Texture2DArray BuildAlphamapArray(
        string saveFolder,
        Texture2D[] alphaMaps,
        int maskWidth,
        int maskHeight,
        Texture2DArrayGenerator generator = null)
    {
        if (alphaMaps == null || alphaMaps.Length == 0)
            return null;
        Texture2DArrayGenerator gen = generator ?? texture2DArrayGenerator;
        if (gen == null)
        {
            const string msg = "[TerrainConverter] BuildAlphamapArray requires a Texture2DArrayGenerator.";
            Debug.LogError(msg);
            throw new InvalidOperationException(msg);
        }
        string label = Path.Combine(saveFolder, mapToConvert + "_Alphamap.asset");
        bool prevMips = gen.generateMipmaps;
        TextureFormat prevFmt = gen.format;
        gen.generateMipmaps = false;
        gen.format = TextureFormat.R8;
        gen.sourceTextures = alphaMaps;
        try
        {
            return gen.BuildTexture2DArray(
                label,
                targetWidth: maskWidth,
                targetHeight: maskHeight,
                modeOverride: L2TerrainMaskResizer.ResizeMode.MaskCornerAlignedClamped);
        }
        finally
        {
            gen.generateMipmaps = prevMips;
            gen.format = prevFmt;
        }
    }

    static Texture2D MakeIndexPlaceholderTexture(int width, int height) {
        int w = Mathf.Max(1, width);
        int h = Mathf.Max(1, height);
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.name = L2TerrainOverlayArrayBakePolicy.HolePlaceholderName;
        t.SetPixels(new Color[w * h]);
        t.Apply(false, false);
        return t;
    }
}
#endif
