#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Structural checks of the converted terrain mesh prefab (<c>&lt;tile&gt;/&lt;tile&gt;.prefab</c>) against the
/// tile's source TerrainInfo / .t3d. Read-only: nothing is saved.
/// </summary>
public static class L2ConvertedTerrainValidator
{
    /// <summary>Largest allowed |average(slice) - average(source AlphaMap)|, in 0..1.</summary>
    public const float MaskAverageTolerance = 0.01f;

    public static string ConvertedPrefabPath(string tileId) =>
        "Assets/Resources/Data/Maps/" + tileId + "/" + tileId + ".prefab";

    public sealed class Result
    {
        public bool prefabFound;
        public int meshVertices;
        public int meshTriangles;
        public int enabledOverlayCount;
        public int sourceOverlayCount;
        public int splatWidth;
        public int splatHeight;
        public float maxMaskAverageDiff;
        public readonly List<string> errors = new List<string>();
    }

    public static Result Validate(string tileId)
    {
        var res = new Result();
        string tag = "[TileBakeValidate] " + tileId + " converted terrain: ";
        string prefabPath = ConvertedPrefabPath(tileId);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null)
        {
            res.errors.Add(tag + "prefab missing at " + prefabPath);
            return res;
        }
        res.prefabFound = true;

        MeshFilter mf = prefab.GetComponent<MeshFilter>();
        MeshCollider mc = prefab.GetComponent<MeshCollider>();
        MeshRenderer mr = prefab.GetComponent<MeshRenderer>();
        Mesh filterMesh = mf != null ? mf.sharedMesh : null;
        Mesh colliderMesh = mc != null ? mc.sharedMesh : null;
        if (filterMesh == null)
            res.errors.Add(tag + "MeshFilter.sharedMesh is null (or no MeshFilter) on " + prefabPath);
        if (colliderMesh == null)
            res.errors.Add(tag + "MeshCollider.sharedMesh is null (or no MeshCollider) on " + prefabPath);
        if (filterMesh != null && colliderMesh != null && filterMesh != colliderMesh)
            res.errors.Add(tag + "MeshFilter mesh '" + AssetDatabase.GetAssetPath(filterMesh)
                + "' and MeshCollider mesh '" + AssetDatabase.GetAssetPath(colliderMesh) + "' are different meshes");
        if (filterMesh != null)
        {
            res.meshVertices = filterMesh.vertexCount;
            long idx = 0;
            for (int s = 0; s < filterMesh.subMeshCount; s++)
                idx += (long)filterMesh.GetIndexCount(s);
            res.meshTriangles = (int)(idx / 3);
            Bounds b = filterMesh.bounds;
            if (res.meshVertices == 0 || res.meshTriangles == 0)
                res.errors.Add(tag + "mesh has vertices=" + res.meshVertices + " triangles=" + res.meshTriangles);
            if (!(b.size.x > 0f) || !(b.size.z > 0f) || float.IsNaN(b.size.x) || float.IsNaN(b.size.y) || float.IsNaN(b.size.z))
                res.errors.Add(tag + "mesh bounds are empty or NaN: center=" + b.center + " size=" + b.size);
        }

        Material mat = mr != null ? mr.sharedMaterial : null;
        if (mat == null)
        {
            res.errors.Add(tag + "MeshRenderer.sharedMaterial is null (or no MeshRenderer) on " + prefabPath);
            return res;
        }
        if (mat.shader == null || mat.shader.name != L2TerrainLayerStack.BaseShaderName)
            res.errors.Add(tag + "material '" + mat.name + "' uses shader '"
                + (mat.shader == null ? "null" : mat.shader.name) + "' (expected "
                + L2TerrainLayerStack.BaseShaderName + ", " + "L2TerrainSplatModulate2X.shader)");
        if (!mat.HasProperty("_Layer_0") || mat.GetTexture("_Layer_0") == null)
            res.errors.Add(tag + "material '" + mat.name + "' has no _Layer_0 base texture");

        // Source truth: overlay slots the source paints (Texture set, AlphaMap present), by source slot.
        L2TerrainInfo info = L2T3DInfoParser.LoadMetadata(tileId);
        if (info == null || info.uvLayers == null)
        {
            res.errors.Add(tag + "source TerrainInfo / .t3d could not be loaded");
            return res;
        }
        L2TerrainLayer[] slots;
        try
        {
            slots = L2TerrainSourceSlotRule.PlaceBySourceSlot(tileId, info.uvLayers);
        }
        catch (Exception ex)
        {
            res.errors.Add(tag + ex.Message);
            return res;
        }

        var sourceOverlays = new List<int>();
        for (int s = 1; s < slots.Length; s++)
        {
            L2TerrainLayer l = slots[s];
            if (L2TerrainSourceSlotRule.IsEmptyInSource(l))
                continue;
            if (l.alphaMap == null)
            {
                bool hasRealAfter = false;
                for (int j = s + 1; j < slots.Length; j++)
                {
                    if (!L2TerrainSourceSlotRule.IsEmptyInSource(slots[j]))
                    {
                        hasRealAfter = true;
                        break;
                    }
                }
                if (L2TerrainSourceSlotRule.IsAlphaMapUnspecifiedInSource(l) && !hasRealAfter)
                    continue;
                res.errors.Add(tag + "source slot " + s + " names " + l.diffuseTextureRef + " but has no AlphaMap");
                continue;
            }
            sourceOverlays.Add(s);
        }
        res.sourceOverlayCount = sourceOverlays.Count;

        // Material truth: enabled overlay slots. Slots 1..ToggleSlotCount carry _Layer_N_Enabled;
        // slots past the toggles follow the runtime rule "no toggle means on" when their slice exists.
        var layersArr = mat.HasProperty("_Layers") ? mat.GetTexture("_Layers") as Texture2DArray : null;
        var splatArr = mat.HasProperty("_Splatmaps") ? mat.GetTexture("_Splatmaps") as Texture2DArray : null;
        int depth = 0;
        if (layersArr != null) depth = Math.Max(depth, layersArr.depth);
        if (splatArr != null) depth = Math.Max(depth, splatArr.depth);
        int lastSlot = Math.Max(slots.Length - 1, depth);
        var enabled = new List<int>();
        for (int s = 1; s <= lastSlot; s++)
        {
            string prop = "_Layer_" + s + "_Enabled";
            bool on;
            if (s <= L2TerrainOverlayRule.ToggleSlotCount && mat.HasProperty(prop))
                on = mat.GetFloat(prop) > 0.5f;
            else
                on = L2TerrainOverlayRule.IsEnabled(layersArr, splatArr, L2TerrainOverlayRule.SliceOf(s));
            if (on)
                enabled.Add(s);
        }
        res.enabledOverlayCount = enabled.Count;
        if (enabled.Count != sourceOverlays.Count || !SameSet(enabled, sourceOverlays))
            res.errors.Add(tag + "enabled overlay slots [" + string.Join(",", enabled)
                + "] do not match source overlay slots [" + string.Join(",", sourceOverlays) + "]");

        if (sourceOverlays.Count == 0)
            return res;

        if (layersArr == null)
            res.errors.Add(tag + "_Layers Texture2DArray is null but the source has " + sourceOverlays.Count + " overlays");
        if (splatArr == null)
            res.errors.Add(tag + "_Splatmaps Texture2DArray is null but the source has " + sourceOverlays.Count + " overlays");
        if (layersArr == null || splatArr == null)
            return res;

        CheckSavedAsset(layersArr, "_Layers", tag, res);
        CheckSavedAsset(splatArr, "_Splatmaps", tag, res);
        if (layersArr.depth != splatArr.depth)
            res.errors.Add(tag + "_Layers depth " + layersArr.depth + " != _Splatmaps depth " + splatArr.depth);

        if (!L2TerrainOverlayArrayBakePolicy.TryComputeRequiredLayerArraySizeForTile(tileId, slots, out int reqLayerW, out int reqLayerH))
            res.errors.Add(tag + "_Layers required size could not be derived from overlay diffuse sources");
        else if (reqLayerW > 0 && reqLayerH > 0
            && (layersArr.width < reqLayerW || layersArr.height < reqLayerH))
            res.errors.Add(tag + "_Layers is " + layersArr.width + "x" + layersArr.height
                + " but overlay diffuse sources require at least " + reqLayerW + "x" + reqLayerH);

        Vector4 grid = mat.HasProperty("_L2TerrainSplatGrid") ? mat.GetVector("_L2TerrainSplatGrid") : Vector4.zero;
        res.splatWidth = splatArr.width;
        res.splatHeight = splatArr.height;
        if (Mathf.RoundToInt(grid.z) != splatArr.width || Mathf.RoundToInt(grid.w) != splatArr.height)
            res.errors.Add(tag + "_Splatmaps is " + splatArr.width + "x" + splatArr.height
                + " but _L2TerrainSplatGrid.zw is " + grid.z + "x" + grid.w);

        if (!splatArr.isReadable)
        {
            res.errors.Add(tag + "_Splatmaps '" + AssetDatabase.GetAssetPath(splatArr) + "' is not readable; mask slices cannot be checked");
            return res;
        }

        foreach (int s in sourceOverlays)
        {
            int slice = L2TerrainOverlayRule.SliceOf(s);
            if (slice >= splatArr.depth)
            {
                res.errors.Add(tag + "source overlay slot " + s + " has no _Splatmaps slice " + slice
                    + " (depth " + splatArr.depth + ")");
                continue;
            }
            double sum = 0;
            Color[] px = splatArr.GetPixels(slice, 0);
            for (int i = 0; i < px.Length; i++)
                sum += px[i].r;
            float sliceAvg = (float)(sum / px.Length);
            float srcAvg = AverageRed(slots[s].alphaMap);
            float diff = Mathf.Abs(sliceAvg - srcAvg);
            if (diff > res.maxMaskAverageDiff)
                res.maxMaskAverageDiff = diff;
            if (diff > MaskAverageTolerance)
                res.errors.Add(tag + "_Splatmaps slice " + slice + " (slot " + s + ") average " + sliceAvg.ToString("F4")
                    + " differs from source AlphaMap " + slots[s].alphaMap.name + " average " + srcAvg.ToString("F4")
                    + " by " + diff.ToString("F4") + " (tolerance " + MaskAverageTolerance + "); mask is empty, gray or corrupt");
        }
        return res;
    }

    static bool SameSet(List<int> a, List<int> b)
    {
        if (a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; i++)
            if (a[i] != b[i]) return false;
        return true;
    }

    static void CheckSavedAsset(Texture2DArray arr, string prop, string tag, Result res)
    {
        string path = AssetDatabase.GetAssetPath(arr);
        if (!AssetDatabase.Contains(arr) || string.IsNullOrEmpty(path))
            res.errors.Add(tag + prop + " is not a saved asset (in-memory array is lost on reload)");
    }

    public static float AverageRed(Texture2D t)
    {
        Color[] px;
        if (t.isReadable)
        {
            px = t.GetPixels();
        }
        else
        {
            RenderTexture rt = RenderTexture.GetTemporary(t.width, t.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            Graphics.Blit(t, rt);
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tmp = new Texture2D(t.width, t.height, TextureFormat.RGBA32, false);
            tmp.ReadPixels(new Rect(0, 0, t.width, t.height), 0, 0);
            tmp.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            px = tmp.GetPixels();
            UnityEngine.Object.DestroyImmediate(tmp);
        }
        double sum = 0;
        for (int i = 0; i < px.Length; i++)
            sum += px[i].r;
        return (float)(sum / px.Length);
    }
}
#endif
