using VContainer;

/// <summary>Inputs for <see cref="GameScopePacketServicesRegistry"/> bind steps (#2825).</summary>
public sealed class GameScopeBindContext
{
    public GameLifetimeScope Scope { get; init; }
    public IObjectResolver Container { get; init; }
    public int BindingScopeId { get; init; }
    public GameRuntime Runtime { get; init; }
    public World World { get; init; }
    public WorldPacketApply WorldApply { get; init; }
    public MessagePacketApply MessageApply { get; init; }
    public IWorldDomainSink Domain { get; init; }
    public StatsConverter StatsConverter { get; set; }
}