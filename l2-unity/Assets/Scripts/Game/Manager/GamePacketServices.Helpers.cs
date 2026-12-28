using VContainer;

public static partial class GamePacketServices
{
    static IAnimationManager ResolveAnimationsFallback()
    {
        IAnimationManager resolved = UnityStaticRef.Alive(PacketServicesGameResolve.Resolve<IAnimationManager>());
        if (resolved != null)
            return resolved;
        return UnityStaticRef.Alive(AnimationPacketServices.LegacyAnimationManagerInstance());
    }
}
