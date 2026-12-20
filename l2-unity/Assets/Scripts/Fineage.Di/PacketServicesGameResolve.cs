using VContainer;

/// <summary>
/// Single source for resolving gameplay services from the game VContainer scope in *PacketServices bridges (#2238 / #2243).
/// </summary>
public static class PacketServicesGameResolve
{
    /// <summary>
    /// Resolves <typeparamref name="T"/> from the game scope. Returns null only when there is no game scope at all (lobby,
    /// before the scope is built). When a scope exists, a missing registration or a failing factory throws.
    /// </summary>
    public static T Resolve<T>() where T : class
    {
        if (AppContainers.GameContainer == null)
            return null;

        return AppContainers.GameContainer.Resolve<T>();
    }

    /// <summary>
    /// For bridges that may fall back to an explicit legacy singleton when a scene type was not registered
    /// (<c>RegisterIfFound</c>). Returns null when there is no game scope or <typeparamref name="T"/> is not registered;
    /// still throws when a registration exists but resolution fails.
    /// </summary>
    public static T ResolveIfRegistered<T>() where T : class
    {
        if (AppContainers.GameContainer == null)
            return null;

        try
        {
            return AppContainers.GameContainer.Resolve<T>();
        }
        catch (VContainerException ex)
        {
            if (ex.InvalidType == typeof(T))
                return null;

            throw;
        }
    }
}