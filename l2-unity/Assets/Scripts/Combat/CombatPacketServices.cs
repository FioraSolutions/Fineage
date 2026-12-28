using VContainer;
public static partial class CombatPacketServices
{
    private static World _gameWorld;
    private static TargetManager _targets;
    private static CombatFacingService _facing;
    private static StatsConverter _statsConverter;


    public static void UnbindGameScope() => _statsConverter = null;

    public static World GameWorld
    {
        get
        {
            World cached = UnityStaticRef.Alive(_gameWorld);
            if (cached != null)
                return cached;
            return NetworkingPacketServices.GameWorld;
        }
    }

    public static TargetManager Targets
    {
        get
        {
            TargetManager cached = UnityStaticRef.Alive(_targets);
            if (cached != null)
                return cached;
            return ControllerPacketServices.Targets;
        }
    }

    public static CombatFacingService Facing =>
        _facing != null
            ? _facing
            : PacketServicesGameResolve.ResolveIfRegistered<CombatFacingService>() ?? LegacyFacingInstance();

    /// <summary>Non-null facing service; may spawn a host object when none is registered yet.</summary>

    public static HitManager Hits => HitPacketServices.Hits;

    public static StatsConverter StatsConverter =>
        _statsConverter != null ? _statsConverter : StatsConverterPacketServices.Converter;

#pragma warning disable CS0618 // Locator fallback until all call sites are [Inject]
#pragma warning restore CS0618
}
