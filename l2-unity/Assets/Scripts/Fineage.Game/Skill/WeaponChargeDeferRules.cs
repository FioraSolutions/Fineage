/// <summary>Deferred weapon-charge packet replay policy (#3053 PR2 C).</summary>
public static class WeaponChargeDeferRules
{
    /// <summary>Activation cast SFX is fresh only when replay lands within this window after wire arrival.</summary>
    public const int LateActivationThresholdMs = 50;

    /// <summary>Deferred charge packets older than this are dropped as consumed/stale on the server.</summary>
    public const int StaleDropMs = 5000;
}