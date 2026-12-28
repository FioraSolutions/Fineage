using System;
using VContainer;

public static partial class NetworkingPacketServices
{
    static World ResolveWorld()
    {
        if (_world != null)
            return _world;
        return PacketServicesGameResolve.Resolve<World>();
    }

    static WorldPacketApply ResolveWorldApply()
    {
        if (_worldApply != null)
            return _worldApply;
        return PacketServicesGameResolve.Resolve<WorldPacketApply>();
    }

    static IWorldDomainSink ResolveDomain()
    {
        IWorldDomainSink cached = UnityStaticRef.Alive(_domain);
        if (cached != null)
            return cached;
        return UnityStaticRef.Alive(PacketServicesGameResolve.Resolve<IWorldDomainSink>());
    }

    static LoginWindow LegacyLoginWindowInstance() => LoginWindow.Instance;
}
