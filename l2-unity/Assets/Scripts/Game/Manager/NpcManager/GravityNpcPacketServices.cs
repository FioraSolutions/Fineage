using VContainer;

/// <summary>
/// NPC gravity access with [Inject] wiring and container/live fallback (#131).
/// </summary>
public static class GravityNpcPacketServices
{
    private static IGravity _gravity;

    public static void Bind(IGravity gravity = null)
    {
        if (gravity != null)
            _gravity = gravity;
    }

    public static IGravity Gravity =>
        (_gravity as UnityEngine.Object) != null
            ? _gravity
            : PacketServicesGameResolve.ResolveIfRegistered<GravityNpc>() ?? LegacyGravityInstance();

#pragma warning disable CS0618 // Locator fallback until all call sites are [Inject]
    static IGravity LegacyGravityInstance() => GravityNpc.Instance;
#pragma warning restore CS0618
}
