using VContainer;

public static partial class GamePacketServices
{
    static IAnimationManager ResolveAnimationsFallback() =>
        PacketServicesGameResolve.Resolve<IAnimationManager>() ?? AnimationPacketServices.LegacyAnimationManagerInstance();
}
