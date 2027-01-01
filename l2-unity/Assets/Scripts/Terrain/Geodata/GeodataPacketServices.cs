using VContainer;

/// <summary>
/// Terrain geodata + importer access with [Inject] wiring and live singleton fallback (#131).
/// </summary>
public static class GeodataPacketServices
{
    private static Geodata _geodata;
    private static GeodataImporterFactory _factory;
    private static PathFinderFactory _pathFinder;

    public static void Bind(Geodata geodata = null, GeodataImporterFactory factory = null, PathFinderFactory pathFinder = null)
    {
        if (geodata != null)
            _geodata = geodata;
        if (factory != null)
            _factory = factory;
        if (pathFinder != null)
            _pathFinder = pathFinder;
    }

    public static Geodata Geodata =>
        (_geodata as UnityEngine.Object) != null
            ? _geodata
            : PacketServicesGameResolve.ResolveIfRegistered<Geodata>() ?? LegacyGeodataInstance();

    public static GeodataImporterFactory Factory =>
        (_factory as UnityEngine.Object) != null
            ? _factory
            : PacketServicesGameResolve.ResolveIfRegistered<GeodataImporterFactory>() ?? LegacyFactoryInstance();

    public static PathFinderFactory PathFinder =>
        (_pathFinder as UnityEngine.Object) != null
            ? _pathFinder
            : PacketServicesGameResolve.ResolveIfRegistered<PathFinderFactory>() ?? LegacyPathFinderInstance();

#pragma warning disable CS0618 // Locator fallback until all call sites are [Inject]
    static Geodata LegacyGeodataInstance() => Geodata.Instance;
    static GeodataImporterFactory LegacyFactoryInstance() => GeodataImporterFactory.Instance;
    static PathFinderFactory LegacyPathFinderInstance() => PathFinderFactory.Instance;
#pragma warning restore CS0618
}
