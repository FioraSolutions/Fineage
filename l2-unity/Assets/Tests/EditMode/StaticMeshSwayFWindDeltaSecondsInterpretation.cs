/// <summary>
/// Expected period/lean for <c>field_deco_S.Aden_grass.Aden_gardengrass003</c>
/// (<c>Frequency=1</c>, <c>MaxSwayAngle=1</c> from <c>ue2-staticmesh-sway.tsv</c>) when prod uses
/// <c>S1 += deltaSeconds</c> and <c>Frequency</c> = half-wave seconds (see
/// <c>Docs/interlude-ref/world/staticmesh-sway-fwind.md</c> — interpretation, not Clayton/disasm).
/// Not copied from <see cref="L2StaticMeshSwayStep"/> math in tests.
/// </summary>
public static class StaticMeshSwayFWindDeltaSecondsInterpretation
{
    /// <summary>Half-wave duration when <c>Frequency == 1</c> under the interpretation above.</summary>
    public const float HalfWaveSecondsAtFrequency1 = 1f;

    /// <summary>Full S0 cycle when <c>Frequency == 1</c>.</summary>
    public const float FullCycleSecondsAtFrequency1 = 2f * HalfWaveSecondsAtFrequency1;

    /// <summary>Peak lean in degrees when <c>MaxSwayAngle == 1</c> (mesh field is degrees).</summary>
    public const float MaxLeanDegreesAtMaxSwayAngle1 = 1f;

    public const float PeriodToleranceSeconds = 0.12f;
    public const float LeanToleranceDegrees = 0.08f;
}