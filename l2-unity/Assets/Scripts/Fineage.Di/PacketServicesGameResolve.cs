using VContainer;

/// <summary>
/// Single source for resolving gameplay services from the game VContainer scope in *PacketServices bridges (#2238 / #2243).
/// </summary>
public static class PacketServicesGameResolve
{
    /// <summary>
    /// Resolves <typeparamref name="T"/> from the game scope. Returns null only when there is no game scope at all (lobby,
    /// before the scope is built): the caller then takes its one explicit legacy path. When a scope exists but cannot resolve
    /// <typeparamref name="T"/> (not registered, a failing factory, a disposed scope), VContainer throws and nothing is
    /// swallowed into a silent legacy fallback.
    /// </summary>
    public static T Resolve<T>() where T : class
    {
        if (AppContainers.GameContainer == null)
            return null;

        return AppContainers.GameContainer.Resolve<T>();
    }
}