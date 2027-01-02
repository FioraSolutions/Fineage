using UnityEngine;

/// <summary>Releases <see cref="FxBudgetRegistry"/> slot when a gated skill FX is destroyed.</summary>
public sealed class FxBudgetEffectRelease : MonoBehaviour
{
    CrowdDetailTier _tier;

    /// <summary>
    /// Charges a T2/T3 budget slot when capacity allows and attaches release on destroy. Near/high-priority casts
    /// skip accounting and always return true.
    /// </summary>
    public static bool TryTrackSpawn(GameObject fxRoot, int casterEntityId, bool highPriority)
    {
        if (fxRoot == null)
            return false;

        if (casterEntityId <= 0 || highPriority)
            return true;

        CrowdDetailTier tier = CrowdTierPacketServices.GetTier(casterEntityId);
        if (tier <= CrowdDetailTier.T1Near)
            return true;

        CrowdLodProfile profile = CrowdLodProfileCatalog.LoadActive();
        if (!FxBudgetRegistry.TryAcquire(tier, profile))
            return false;

        FxBudgetEffectRelease release = fxRoot.GetComponent<FxBudgetEffectRelease>();
        if (release == null)
            release = fxRoot.AddComponent<FxBudgetEffectRelease>();
        release._tier = tier;
        return true;
    }

    void OnDestroy() => FxBudgetRegistry.Release(_tier);
}