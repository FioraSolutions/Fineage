/// <summary>Detects frames above a hitch threshold (ms).</summary>
public sealed class FineageHitchDetector
{
    readonly double _thresholdMs;

    public FineageHitchDetector(double thresholdMs)
    {
        _thresholdMs = thresholdMs;
    }

    public double ThresholdMs => _thresholdMs;

    public bool IsHitch(double frameMs) => frameMs > _thresholdMs;
}