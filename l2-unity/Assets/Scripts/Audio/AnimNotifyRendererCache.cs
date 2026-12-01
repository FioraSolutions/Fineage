using UnityEngine;

/// <summary>
/// [agent 1] Staleness rule for the renderer set an <see cref="AnimNotifyPlayback"/> caches. The set is stale when it
/// was never read, when the rig under the playback gained or lost transforms since it was read, or when any cached
/// renderer was destroyed.
/// </summary>
public static class AnimNotifyRendererCache
{
    public static bool IsStale(Renderer[] cached, int cachedHierarchyCount, int currentHierarchyCount)
    {
        if (cached == null)
            return true;
        if (cachedHierarchyCount != currentHierarchyCount)
            return true;
        for (int i = 0; i < cached.Length; i++)
        {
            if (cached[i] == null)
                return true;
        }

        return false;
    }
}
