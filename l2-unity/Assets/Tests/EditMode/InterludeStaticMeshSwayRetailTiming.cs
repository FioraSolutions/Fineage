/// <summary>
/// Retail timing/amplitude targets for <c>field_deco_S.Aden_grass.Aden_gardengrass003</c>
/// (<c>Frequency=1</c>, <c>MaxSwayAngle=1</c> from <c>ue2-staticmesh-sway.tsv</c>).
/// Sourced from <c>Docs/interlude-ref/world/staticmesh-sway-fwind.md</c> (phase in seconds,
/// <c>GameEngine.FWind.DeltaSeconds</c>); not copied from <see cref="L2StaticMeshSwayStep"/>.
/// </summary>
public static class InterludeStaticMeshSwayRetailTiming
{
    /// <summary>Seconds for one half-wave when <c>UStaticMesh.Frequency == 1</c>.</summary>
    public const float HalfWaveSecondsAtFrequency1 = 1f;

    /// <summary>Seconds for a full S0 flip cycle when <c>Frequency == 1</c>.</summary>
    public const float FullCycleSecondsAtFrequency1 = 2f * HalfWaveSecondsAtFrequency1;

    /// <summary>Peak lean in degrees when <c>MaxSwayAngle == 1</c> (mesh field is degrees).</summary>
    public const float MaxLeanDegreesAtMaxSwayAngle1 = 1f;

    public const float PeriodToleranceSeconds = 0.12f;
    public const float LeanToleranceDegrees = 0.08f;
}