using System;
using UnityEngine;

/// <summary>Counts equipped hair draw calls for appearance / spawn tests.</summary>
public static class CharacterHairMeshQuery
{
    const string UnityCloneSuffix = "(Clone)";

    /// <summary>Strip Unity's <c>(Clone)</c> suffix from instantiated prefab roots.</summary>
    public static string StripUnityCloneSuffix(string objectName)
    {
        if (string.IsNullOrEmpty(objectName))
            return objectName;
        if (objectName.EndsWith(UnityCloneSuffix, StringComparison.Ordinal))
            return objectName.Substring(0, objectName.Length - UnityCloneSuffix.Length);
        return objectName;
    }

    /// <summary>Hair slot prefab roots: <c>{Race}_h_{style}_{color}_{ah|bh}</c> (see ModelTable.CacheHair).</summary>
    public static bool IsHairPaperdollRootName(string objectName)
    {
        string n = StripUnityCloneSuffix(objectName);
        if (string.IsNullOrEmpty(n))
            return false;
        if (n.IndexOf("_h_", StringComparison.Ordinal) < 0)
            return false;
        return n.EndsWith("_ah", StringComparison.OrdinalIgnoreCase)
            || n.EndsWith("_bh", StringComparison.OrdinalIgnoreCase);
    }
    public static int CountEnabledHairRenderers(GameObject actorRoot)
    {
        if (actorRoot == null)
            return 0;

        SkinnedMeshRenderer[] renderers = actorRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        int count = 0;
        for (int i = 0; i < renderers.Length; i++)
        {
            SkinnedMeshRenderer smr = renderers[i];
            if (smr == null || !smr.enabled)
                continue;
            if (IsHairSkinnedMeshName(smr.name))
                count++;
        }

        return count;
    }

    /// <summary>Interlude hair SMRs end with <c>_m00_ah</c> / <c>_m00_bh</c> (distinct from armor <c>_m00_u</c> etc.).</summary>
    public static bool IsHairSkinnedMeshName(string rendererName)
    {
        if (string.IsNullOrEmpty(rendererName))
            return false;
        return rendererName.IndexOf("_m00_ah", System.StringComparison.OrdinalIgnoreCase) >= 0
            || rendererName.IndexOf("_m00_bh", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }
}