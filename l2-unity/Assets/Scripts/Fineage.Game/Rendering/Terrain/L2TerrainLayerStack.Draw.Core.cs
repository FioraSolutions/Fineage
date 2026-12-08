using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

public sealed partial class L2TerrainLayerStack
{
    public static void DrawAll(CommandBuffer cmd)
    {
        if (cmd == null)
            return;
        for (int i = 0; i < Active.Count; i++)
        {
            L2TerrainLayerStack stack = Active[i];
            if (stack != null)
                stack.Draw(cmd);
        }
    }

    public void Draw(CommandBuffer cmd)
    {
        if (cmd == null || _renderer == null || _filter == null || !_renderer.enabled || !isActiveAndEnabled)
            return;
        Mesh mesh = _filter.sharedMesh;
        if (mesh == null)
            return;
        if (_layerShader == null)
            _layerShader = Shader.Find(LayerShaderName);
        Material src = _renderer.sharedMaterial;
        if (!IsTerrainSource(src) || _layerShader == null)
        {
            LogOnce("skip draw shaderFound=" + (_layerShader != null) + " mat=" + (src != null ? src.name : "null") +
                    " shader=" + (src != null && src.shader != null ? src.shader.name : "null"));
            return;
        }

        SyncOverlays(src);
        Matrix4x4 matrix = _renderer.localToWorldMatrix;
        int subCount = Mathf.Max(1, mesh.subMeshCount);
        int drawn = 0;
        for (int layer = FirstOverlay; layer <= _lastOverlay; layer++)
        {
            if (!_active[layer] || _overlayMats[layer] == null)
                continue;
            for (int sub = 0; sub < subCount; sub++)
                cmd.DrawMesh(mesh, matrix, _overlayMats[layer], sub, 0);
            drawn++;
        }

        LogOnce("overlays=" + drawn + " mesh=" + mesh.name + " mat=" + src.name +
                " shader=" + _layerShader.name);
    }

    void SyncOverlays(Material src)
    {
        float cull = src.HasProperty("_Cull") ? src.GetFloat("_Cull") : 2f;
        if (src.HasProperty("_Layer_0_UV"))
        {
            Vector4 baseRepeat = src.GetVector("_Layer_0_UV");
            if (baseRepeat.x <= 1e-4f || baseRepeat.y <= 1e-4f)
                LogRepeatError(src.name + " _Layer_0_UV repeat missing");
        }
        else
        {
            LogRepeatError(src.name + " _Layer_0_UV missing");
        }

        if (src.HasProperty(SplatGridId))
        {
            Vector4 splatGrid = src.GetVector(SplatGridId);
            if (splatGrid.x < 2f || splatGrid.y < 2f || splatGrid.z < 1f || splatGrid.w < 1f)
                LogRepeatError(src.name + " _L2TerrainSplatGrid invalid (" + splatGrid
                    + "); re-bake the tile so the splat mask mapping has a real grid");
        }
        else
        {
            LogRepeatError(src.name + " _L2TerrainSplatGrid missing; overlay masks cannot be mapped");
        }

        Texture2DArray layerArray = src.HasProperty("_Layers") ? src.GetTexture("_Layers") as Texture2DArray : null;
        Texture2DArray splatArray = src.HasProperty("_Splatmaps") ? src.GetTexture("_Splatmaps") as Texture2DArray : null;
        // Base shader used to omit _Layers from Properties, so Unity dropped the
        // array on save while _Splatmaps stuck. Recover the sibling *_Layer asset.
        if (layerArray == null && splatArray != null)
            layerArray = RecoverLayerArray(src, splatArray);
        int depth = 0;
        if (layerArray != null)
            depth = Mathf.Max(depth, layerArray.depth);
        if (splatArray != null)
            depth = Mathf.Max(depth, splatArray.depth);

        if (depth == 0)
        {
            int n = FirstOverlay;
            while (ReadTex(src, "_Layer_" + n) != null
                || ReadTex(src, "_LayerMask_" + n) != null
                || (src.HasProperty("_Layer_" + n + "_Enabled") && src.GetFloat("_Layer_" + n + "_Enabled") > 0.5f))
                n++;
            depth = n - FirstOverlay;
        }

        _lastOverlay = FirstOverlay + depth - 1;
        if (_lastOverlay < FirstOverlay - 1)
            _lastOverlay = FirstOverlay - 1;
        EnsureOverlayCapacity(Mathf.Max(_lastOverlay, FirstOverlay));

        for (int layer = FirstOverlay; layer <= _lastOverlay; layer++)
        {
            int slice = L2TerrainOverlayRule.SliceOf(layer);
            bool declaresToggle = src.HasProperty("_Layer_" + layer + "_Enabled");
            bool on = !declaresToggle || src.GetFloat("_Layer_" + layer + "_Enabled") > 0.5f;
            Texture tex2d = ReadTex(src, "_Layer_" + layer);
            Texture mask2d = ReadTex(src, "_LayerMask_" + layer);
            bool useArrays = L2TerrainOverlayRule.IsEnabled(layerArray, splatArray, slice);
            bool hasPair = L2TerrainOverlayRule.IsEnabled(tex2d, mask2d);
            // The bake writes the flag with this same rule, so a layer that is flagged on
            // but has nothing to draw is a stale material, not a layer to drop quietly.
            if (on && !useArrays && !hasPair)
            {
                if (declaresToggle)
                    LogRepeatError(src.name + " _Layer_" + layer
                        + "_Enabled is 1 but layer " + layer
                        + " has no texture/mask pair and no array slice;"
                        + " re-bake the tile so the flag and the stack agree");
                _active[layer] = false;
                continue;
            }
            if (!on)
            {
                _active[layer] = false;
                continue;
            }

            Material mat = _overlayMats[layer];
            if (mat == null || mat.shader != _layerShader)
            {
                if (mat != null)
                    DestroyOverlay(mat);
                mat = new Material(_layerShader);
                mat.hideFlags = HideFlags.HideAndDontSave;
                _overlayMats[layer] = mat;
            }

            string sliceName = useArrays
                ? (layerArray.name + "[" + slice + "]")
                : (tex2d != null ? tex2d.name : "overlay");
            mat.name = src.name + "_Overlay" + layer + "_" + sliceName;
            if (useArrays)
            {
                mat.SetTexture(LayersId, layerArray);
                mat.SetTexture(SplatmapsId, splatArray);
                mat.SetFloat(UseSplatArraysId, 1f);
            }
            else
            {
                mat.SetTexture(LayerTexId, tex2d);
                mat.SetTexture(LayerMaskId, mask2d);
                mat.SetFloat(UseSplatArraysId, 0f);
            }
            mat.SetFloat(LayerIndexId, layer);
            mat.SetFloat(SplatSliceId, slice);
            string uvName = "_Layer_" + layer + "_UV";
            if (!src.HasProperty(uvName))
            {
                LogRepeatError(src.name + " " + uvName + " missing");
                _active[layer] = false;
                continue;
            }
            Vector4 repeat = src.GetVector(uvName);
            if (repeat.x <= 1e-4f || repeat.y <= 1e-4f)
            {
                LogRepeatError(src.name + " " + uvName + " repeat missing");
                _active[layer] = false;
                continue;
            }
            mat.SetVector(LayerUvId, repeat);
            string xformName = "_Layer_" + layer + "_Xform";
            mat.SetVector(LayerXformId, src.HasProperty(xformName) ? src.GetVector(xformName) : Vector4.zero);
            // The splat grid law lives on the base material (baked from TerrainGridSpec).
            // Overlay draws must read the same numbers rather than a shader constant.
            if (src.HasProperty(SplatGridId))
                mat.SetVector(SplatGridId, src.GetVector(SplatGridId));
            mat.SetFloat(CullId, cull);
            mat.enableInstancing = false;
            _active[layer] = true;
        }

        for (int layer = _lastOverlay + 1; layer < _active.Length; layer++)
            _active[layer] = false;
    }
}
