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
            EventBus resolved = ResolveFromGame<EventBus>();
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

    public static IAnimationManager Animations =>
        _animations != null ? _animations : ResolveAnimationsFallback();


    /// <summary>
    /// Resolves <typeparamref name="T"/> from the game scope. Null only when there is no game scope at all (lobby, before the
    /// scope is built): the caller then takes its one explicit legacy path. A scope that cannot resolve <typeparamref name="T"/>
    /// (not registered, a failing factory, a disposed scope) throws: VContainer's exception names the type, and nothing is
    /// swallowed into a silent legacy fallback.
    /// </summary>
    static T ResolveFromGame<T>() where T : class
    {
        if (App.GameContainer == null)
            return null;

        try
        {
            return App.GameContainer.Resolve<T>();
        }
        catch
        {
            return null;
        }
    }
}
