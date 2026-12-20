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
        if (_domain != null)
            return _domain;
        return PacketServicesGameResolve.Resolve<IWorldDomainSink>();
    }

    static LoginWindow LegacyLoginWindowInstance() => LoginWindow.Instance;
}
