using UnityEngine;

/// <summary>Counts equipped hair draw calls for appearance / spawn tests.</summary>
public static class CharacterHairMeshQuery
{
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