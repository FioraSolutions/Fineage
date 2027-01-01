using UnityEngine;

/// <summary>
/// Shared host-lived playback for <see cref="AbnormalVisualPlayback.Loop"/> abnormal prefabs.
/// </summary>
public static class AbnormalLoopEffectPlayback
{
    public static bool TryIsLoopStreamFullyComplete(GameObject fxRoot)
    {
        if (fxRoot == null)
        {
            return true;
        }

        ParticleGroupV2[] groups = fxRoot.GetComponentsInChildren<ParticleGroupV2>(true);
        if (groups.Length == 0)
        {
            return false;
        }

        bool anyEnabled = false;
        for (int i = 0; i < groups.Length; i++)
        {
            ParticleGroupV2 group = groups[i];
            if (group == null || !group.isActiveAndEnabled)
            {
                continue;
            }

            anyEnabled = true;
            if (!group.IsComplete)
            {
                return false;
            }
        }

        return anyEnabled;
    }

    /// <summary>
    /// Retain the AVE GameObject on the entity without host-owned emission (periodic / AutoReset).
    /// </summary>
    public static void PrepareTimedReplayHostRetentionInactive(BaseEffect effect)
    {
        if (effect == null)
        {
            return;
        }

        GameObject go = effect.gameObject;
        go.SetActive(false);
        effect.BindGameObjectLifetimeToHost();
        effect.Setup(null, null, go.transform);
    }

    /// <summary>
    /// Host owns the effect GO (no per-Play destroy timer). Call while the instance is inactive so
    /// particle streams cannot tick a cast window before host-owned emission is bound.
    /// </summary>
    public static void PrepareHostLifetimeInactive(BaseEffect effect)
    {
        if (effect == null)
        {
            return;
        }

        GameObject go = effect.gameObject;
        go.SetActive(false);
        effect.BindLifetimeToHost();
        effect.Setup(null, null, go.transform);
    }

    /// <summary>Bind host lifetime and start loop AVE only after the instance is inactive so Update cannot tick first.</summary>
    public static void BindHostAndPlayInactive(BaseEffect effect)
    {
        if (effect == null)
        {
            return;
        }

        PrepareHostLifetimeInactive(effect);
        effect.gameObject.SetActive(true);
        effect.Play();
    }
}