/// <summary>
/// Timing expectations for Fineage #2348: same phase rate as pre-fix <c>dev</c> at 60 Hz
/// (<c>0.05</c> S1 units per reference frame, 60 frames/s → 3 S1 units/s), integrated in
/// wall-clock seconds. See <c>Docs/interlude-ref/world/staticmesh-sway-fwind.md</c>.
/// </summary>
public static class StaticMeshSwayFWindDeltaSecondsInterpretation
{
    public const float PhaseUnitsPerSecond = 3f;

    public const float ReferenceMeshFrequency = 1f;

    /// <summary><c>Frequency / PhaseUnitsPerSecond</c> — e.g. F=2 → ≈0.67 s (matches dev 60 Hz feel).</summary>
    public static float HalfWaveSeconds(float frequency) => frequency / PhaseUnitsPerSecond;

    public const float HalfWaveSecondsAtFrequency2 = 2f / PhaseUnitsPerSecond;

    public const float FullCycleSecondsAtFrequency1 = 2f * ReferenceMeshFrequency / PhaseUnitsPerSecond;

    public const float MaxLeanDegreesAtMaxSwayAngle1 = 1f;

    public const float PeriodToleranceSeconds = 0.05f;
    public const float LeanToleranceDegrees = 0.08f;
    public const float PhaseTolerance = 1e-3f;
}