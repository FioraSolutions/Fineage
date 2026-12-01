using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

public sealed partial class L2TerrainLayerStack
{
    static readonly HashSet<string> RepeatErrors = new HashSet<string>();
    static readonly HashSet<string> LayerRecoverErrors = new HashSet<string>();

    static void LogRepeatError(string msg)
    {
        if (!RepeatErrors.Add(msg))
            return;
        Debug.LogError("[TerrainUv] " + msg);
    }

    static void LogOnce(string msg)
    {
        if (_loggedOnce)
            return;
        _loggedOnce = true;
        // Debug.Log("[L2TerrainLayerStack] " + msg);
    }

    /// <summary>
    /// When the base mat kept <c>_Splatmaps</c> but lost <c>_Layers</c> (shader
    /// Properties gap), load the baked sibling array from Resources and rebind.
    /// </summary>
    static Texture2DArray RecoverLayerArray(Material src, Texture2DArray splatArray)
    {
        if (src == null || splatArray == null)
            return null;

        string splatName = splatArray.name;
        string layerName = null;
        if (splatName.EndsWith("_Alphamap"))
            layerName = splatName.Substring(0, splatName.Length - "_Alphamap".Length) + "_Layer";
        else if (src.name.EndsWith("_Mat"))
            layerName = src.name.Substring(0, src.name.Length - "_Mat".Length) + "_Layer";

        if (string.IsNullOrEmpty(layerName))
        {
            if (LayerRecoverErrors.Add(src.name))
                Debug.LogError("[TerrainUv] " + src.name
                    + " has _Splatmaps but no _Layers, and the sibling Layer name cannot be derived from "
                    + splatName);
            return null;
        }

        string map = null;
        if (splatName.EndsWith("_Alphamap"))
            map = splatName.Substring(0, splatName.Length - "_Alphamap".Length);
        else if (src.name.EndsWith("_Mat"))
            map = src.name.Substring(0, src.name.Length - "_Mat".Length);

        Texture2DArray recovered = null;
        if (!string.IsNullOrEmpty(map))
            recovered = Resources.Load<Texture2DArray>("Data/Maps/" + map + "/" + layerName);

        if (recovered == null)
        {
            if (LayerRecoverErrors.Add(src.name))
                Debug.LogError("[TerrainUv] " + src.name
                    + " missing _Layers; Resources load of " + layerName + " failed. Path overlays stay off.");
            return null;
        }

        if (src.HasProperty("_Layers"))
            src.SetTexture("_Layers", recovered);
        if (LayerRecoverErrors.Add(src.name + ":recovered"))
            Debug.LogWarning("[TerrainUv] " + src.name
                + " rebound _Layers from Resources (" + recovered.name + ", depth="
                + recovered.depth + "). Re-save the mat so the reference persists.");
        return recovered;
    }

    void ReleaseOverlays()
    {
        for (int i = 0; i < _overlayMats.Length; i++)
        {
            DestroyOverlay(_overlayMats[i]);
            _overlayMats[i] = null;
            if (i < _active.Length)
                _active[i] = false;
        }
    }

    static void DestroyOverlay(Material mat)
    {
        if (mat == null)
            return;
        if (Application.isPlaying)
            Destroy(mat);
        else
            DestroyImmediate(mat);
    }
}
