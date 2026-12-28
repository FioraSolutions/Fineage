using VContainer;

/// <summary>Inputs for <see cref="GameScopePacketServicesRegistry"/> bind steps (#2825).</summary>
public sealed class GameScopeBindContext
{
    public GameScopeBindContext(
        IObjectResolver container,
        GameRuntime runtime,
        World world,
        WorldPacketApply worldApply,
        MessagePacketApply messageApply,
        IWorldDomainSink domain)
    {
        Container = container;
        Runtime = runtime;
        World = world;
        WorldApply = worldApply;
        MessageApply = messageApply;
        Domain = domain;
    }

    public IObjectResolver Container { get; }
    public GameRuntime Runtime { get; }
    public World World { get; }
    public WorldPacketApply WorldApply { get; }
    public MessagePacketApply MessageApply { get; }
    public IWorldDomainSink Domain { get; }
    public StatsConverter StatsConverter { get; set; }
}