using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Mobius can fan both <c>SocialAction</c> 15 and <c>MagicSkillUse</c> 5103/2527 for one celebration; play audio/FX once (#2971).
/// </summary>
public static class LevelUpCelebrationCoalescing
{
    const float CoalesceSeconds = 1.25f;
    static readonly Dictionary<int, float> LastUnscaledTimeByObjectId = new Dictionary<int, float>(32);

    public static bool TryConsume(int objectId)
    {
        if (objectId <= 0)
            return true;
        float now = Time.unscaledTime;
        if (LastUnscaledTimeByObjectId.TryGetValue(objectId, out float prev) && now - prev < CoalesceSeconds)
            return false;
        LastUnscaledTimeByObjectId[objectId] = now;
        return true;
    }

    internal static void ResetForEditModeTests() => LastUnscaledTimeByObjectId.Clear();
}