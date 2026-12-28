using System;
using VContainer;

public static partial class NetworkingPacketServices
{
    static World ResolveWorld()
    {
        World cached = UnityStaticRef.Alive(_world);
        if (cached != null)
            return cached;
        return UnityStaticRef.Alive(PacketServicesGameResolve.Resolve<World>());
    }

    static WorldPacketApply ResolveWorldApply()
    {
        if (_worldApply != null)
            return _worldApply;
        return PacketServicesGameResolve.Resolve<WorldPacketApply>();
    }

    static IWorldDomainSink ResolveDomain()
    {
        if (_domain != null)
            return _domain;
        return PacketServicesGameResolve.Resolve<IWorldDomainSink>();
    }

    static LoginWindow LegacyLoginWindowInstance() => LoginWindow.Instance;
}
