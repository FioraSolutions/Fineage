/// <summary>
/// HP/MP/CP max vs current for entity state and UI bars. Authoritative max from StatusUpdate / UserInfo must be
/// allowed to drop below current (unequip); only infer max from current when the wire left max at zero.
/// </summary>
using System;

public static class PlayerResourceCaps
{
    public readonly struct HudVitalReadout
    {
        public readonly int Current;
        public readonly int Max;
        public readonly float FillRatio;

        public HudVitalReadout(int current, int max, float fillRatio)
        {
            Current = current;
            Max = max;
            FillRatio = fillRatio;
        }
    }

    public static HudVitalReadout ReadHp(PlayerStats stats, PlayerStatus status)
    {
        int max = EffectiveMax(stats.MaxHp, status.GetHp());
        int cur = DisplayCurrent(status.GetHp(), max);
        return new HudVitalReadout(cur, max, BarFillRatio(status.GetHp(), stats.MaxHp));
    }

    public static HudVitalReadout ReadMp(PlayerStats stats, PlayerStatus status)
    {
        int max = EffectiveMax(stats.MaxMp, status.GetMp());
        int cur = DisplayCurrent(status.GetMp(), max);
        return new HudVitalReadout(cur, max, BarFillRatio(status.GetMp(), stats.MaxMp));
    }

    public static HudVitalReadout ReadCp(PlayerStats stats, PlayerStatus status)
    {
        int max = EffectiveMax(stats.MaxCp, status.Cp);
        int cur = DisplayCurrent(status.Cp, max);
        return new HudVitalReadout(cur, max, BarFillRatio(status.Cp, stats.MaxCp));
    }

    /// <summary>After wire max/current apply: clamp currents, then fill missing max for stub packets.</summary>
    public static void ReconcilePlayerVitals(PlayerStats stats, PlayerStatus status)
    {
        if (stats == null || status == null)
            return;

        ClampCurrentToMax(stats, status);
        InferMaxFromCurrentWhenMissing(stats, status);
    }

    public static void EnsureMaxAtLeastCurrent(PlayerStats stats, PlayerStatus status) =>
        ReconcilePlayerVitals(stats, status);

    static void ClampCurrentToMax(PlayerStats stats, PlayerStatus status)
    {
        if (stats.MaxHp > 0 && status.GetHp() > stats.MaxHp)
            status.SetHp(stats.MaxHp);
        if (stats.MaxMp > 0 && status.GetMp() > stats.MaxMp)
            status.SetMp(stats.MaxMp);
        if (stats.MaxCp > 0 && status.Cp > stats.MaxCp)
            status.Cp = stats.MaxCp;
    }

    static void InferMaxFromCurrentWhenMissing(PlayerStats stats, PlayerStatus status)
    {
        int curHp = CeilingPositive(status.GetHp());
        int curMp = CeilingPositive(status.GetMp());
        int curCp = status.Cp > 0 ? status.Cp : 0;

        if (stats.MaxHp <= 0 && curHp > 0)
            stats.MaxHp = curHp;
        if (stats.MaxMp <= 0 && curMp > 0)
            stats.MaxMp = curMp;
        if (stats.MaxCp <= 0 && curCp > 0)
            stats.MaxCp = curCp;
    }

    public static int DisplayCurrent(double current, int max)
    {
        int cur = CeilingPositive(current);
        if (max > 0 && cur > max)
            return max;
        return cur;
    }

    public static int EffectiveMax(int max, double current)
    {
        int cur = CeilingPositive(current);
        return max >= cur ? max : cur;
    }

    /// <summary>UI bar fill in [0,1] when max can lag current (StatusUpdate / stub spawn).</summary>
    public static float BarFillRatio(double current, int max)
    {
        int effectiveMax = EffectiveMax(max, current);
        if (effectiveMax <= 0)
            return 0f;
        float ratio = (float)CeilingPositive(current) / effectiveMax;
        return ratio > 1f ? 1f : ratio;
    }

    static int CeilingPositive(double value)
    {
        if (value <= 0)
            return 0;
        return (int)System.Math.Ceiling(value);
    }
}
