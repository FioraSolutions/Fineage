using UnityEngine;

/// <summary>
/// Unified allow/deny for skill cast FX under crowd visibility and budget policy (#2975).
/// High-priority interactions are never throttled. Load skips are counted and warned (throttled), not errors.
/// </summary>
public static class SkillFxSpawnGate
{
    const float WarningIntervalSeconds = 2f;

    static int _drawVisibilitySkips;
    static int _budgetT2Skips;
    static int _budgetT3Skips;
    static int _pendingWarnSkips;
    static float _lastWarningUnscaledTime;

    public static int DrawVisibilitySkipCount => _drawVisibilitySkips;
    public static int BudgetT2SkipCount => _budgetT2Skips;
    public static int BudgetT3SkipCount => _budgetT3Skips;

#if UNITY_EDITOR
    /// <summary>EditMode tests reset counters between cases.</summary>
    public static void ResetCountersForEditModeTests()
    {
        _drawVisibilitySkips = 0;
        _budgetT2Skips = 0;
        _budgetT3Skips = 0;
        _pendingWarnSkips = 0;
        _lastWarningUnscaledTime = 0f;
    }
#endif

    /// <summary>
    /// When false, <paramref name="reason"/> is set and budget was not acquired.
    /// When true, the cast may proceed; T2/T3 budget slots are charged only when the FX root is tracked
    /// (<see cref="FxBudgetEffectRelease.TryTrackSpawn"/> on play).
    /// </summary>
    public static bool TryAllowSpawn(int casterEntityId, int skillTargetObjectId, out SkillFxSpawnSkipReason reason)
    {
        reason = SkillFxSpawnSkipReason.None;
        if (FxBudgetPriority.IsHighPriorityCaster(casterEntityId, skillTargetObjectId))
            return true;

        if (!WorldShortEffectVisibility.ShouldShowCastOrProjectile(casterEntityId, skillTargetObjectId))
        {
            reason = SkillFxSpawnSkipReason.DrawVisibility;
            RecordSkip(reason);
            return false;
        }

        CrowdDetailTier tier = CrowdTierPacketServices.GetTier(casterEntityId);
        if (tier <= CrowdDetailTier.T1Near)
            return true;

        CrowdLodProfile profile = CrowdLodProfileCatalog.LoadActive();
        using (FineagePerfProfiling.FxBudget.Auto())
        {
            if (FxBudgetRegistry.HasCapacity(tier, profile))
                return true;
        }

        reason = tier >= CrowdDetailTier.T3Far
            ? SkillFxSpawnSkipReason.BudgetTier3
            : SkillFxSpawnSkipReason.BudgetTier2;
        RecordSkip(reason);
        return false;
    }

    static void RecordSkip(SkillFxSpawnSkipReason reason)
    {
        switch (reason)
        {
            case SkillFxSpawnSkipReason.DrawVisibility:
                _drawVisibilitySkips++;
                break;
            case SkillFxSpawnSkipReason.BudgetTier2:
                _budgetT2Skips++;
                break;
            case SkillFxSpawnSkipReason.BudgetTier3:
                _budgetT3Skips++;
                break;
        }

        _pendingWarnSkips++;
        float now = Time.unscaledTime;
        if (now - _lastWarningUnscaledTime < WarningIntervalSeconds)
            return;

        Debug.LogWarning(
            "[SkillFx] skipped " + _pendingWarnSkips +
            " skill VFX spawns in the last " + WarningIntervalSeconds.ToString("0") +
            "s (draw=" + _drawVisibilitySkips +
            " budgetT2=" + _budgetT2Skips +
            " budgetT3=" + _budgetT3Skips +
            "); high-priority casts are never throttled");
        _pendingWarnSkips = 0;
        _lastWarningUnscaledTime = now;
    }
}