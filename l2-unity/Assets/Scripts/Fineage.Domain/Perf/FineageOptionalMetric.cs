/// <summary>Scalar perf reading; <see cref="HasValue"/> false → display N/A (no silent zero).</summary>
public readonly struct FineageOptionalMetric
{
    public readonly bool HasValue;
    public readonly double Value;

    public FineageOptionalMetric(bool hasValue, double value)
    {
        HasValue = hasValue;
        Value = value;
    }

    public static FineageOptionalMetric Unavailable => new FineageOptionalMetric(false, 0d);

    public static FineageOptionalMetric From(double value) =>
        new FineageOptionalMetric(true, value);
}