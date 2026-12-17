/// <summary>Zone RTT (ms) published by the net stack when NetPing or transport timing is available.</summary>
public static class FineageZoneRttRegistry
{
    static bool _hasValue;
    static double _rttMs;

    public static void Publish(double rttMs)
    {
        _hasValue = true;
        _rttMs = rttMs;
    }

    public static void Clear()
    {
        _hasValue = false;
        _rttMs = 0d;
    }

    public static FineageOptionalMetric Read() =>
        _hasValue ? FineageOptionalMetric.From(_rttMs) : FineageOptionalMetric.Unavailable;
}