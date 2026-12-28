using VContainer;

public static partial class GamePacketServices
{
    private static World _gameWorld;
    private static EventBus _bus;
    private static GameManager _manager;
    private static IAnimationManager _animations;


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

    public static EventBus Bus
    {
        get
        {
            EventBus cached = UnityStaticRef.Alive(_bus);
            if (cached != null)
                return cached;
            EventBus resolved = UnityStaticRef.Alive(PacketServicesGameResolve.Resolve<EventBus>());
            if (resolved != null)
                return resolved;
#pragma warning disable CS0618 // Locator fallback until drain completes
            return UnityStaticRef.Alive(EventBus.Instance);
#pragma warning restore CS0618
        }
    }

    public static GameManager Manager
    {
        get
        {
            GameManager cached = UnityStaticRef.Alive(_manager);
            if (cached != null)
                return cached;
            if (NetGameHost.TryGet() is GameManager hosted)
                return UnityStaticRef.Alive(hosted);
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
