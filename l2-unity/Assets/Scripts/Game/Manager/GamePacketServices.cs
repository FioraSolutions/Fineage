using VContainer;

public static partial class GamePacketServices
{
    private static World _gameWorld;
    private static EventBus _bus;
    private static GameManager _manager;
    private static IAnimationManager _animations;


    public static World GameWorld =>
        _gameWorld != null ? _gameWorld : NetworkingPacketServices.GameWorld;

    public static EventBus Bus
    {
        get
        {
            if (_bus != null)
                return _bus;
            EventBus resolved = PacketServicesGameResolve.Resolve<EventBus>();
            if (resolved != null)
                return resolved;
#pragma warning disable CS0618 // Locator fallback until drain completes
            return EventBus.Instance;
#pragma warning restore CS0618
        }
    }

    public static GameManager Manager
    {
        get
        {
            if (_manager != null)
                return _manager;
            if (NetGameHost.TryGet() is GameManager hosted)
                return hosted;
            return NetworkingPacketServices.Manager;
        }
    }

    public static IAnimationManager Animations
    {
        get
        {
            IAnimationManager cached = UnityStaticRef.Alive(_animations);
            if (cached != null)
                return cached;
            return ResolveAnimationsFallback();
        }
    }
}