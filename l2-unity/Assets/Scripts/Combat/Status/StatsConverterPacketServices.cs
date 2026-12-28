using VContainer;

/// <summary>
/// L2 stat unit conversion with [Inject] wiring and singleton fallback (#131 / #142).
/// </summary>
public static class StatsConverterPacketServices
{
    private static StatsConverter _converter;

    public static void Bind(StatsConverter converter = null)
    {
        if (converter != null)
            _converter = converter;
    }

    public static void UnbindGameScope() => _converter = null;

    public static StatsConverter Converter =>
        _converter != null
            ? _converter
            : PacketServicesGameResolve.ResolveIfRegistered<StatsConverter>() ?? LegacyStatsConverterInstance();

#pragma warning disable CS0618 // Locator fallback until all call sites are [Inject]
    static StatsConverter LegacyStatsConverterInstance() => StatsConverter.Instance;
#pragma warning restore CS0618
}
