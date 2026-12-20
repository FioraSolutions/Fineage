using NUnit.Framework;
using VContainer;

/// <summary>
/// #2243: <see cref="PacketServicesGameResolve"/> is the single game-scope resolver for *PacketServices bridges.
/// Missing registrations must throw (VContainer names the type); only absent game scope yields null.
/// </summary>
public sealed class PacketServicesGameResolveEditModeTests
{
    IObjectResolver _savedGameContainer;

    [SetUp]
    public void SetUp()
    {
        _savedGameContainer = App.GameContainer;
    }

    [TearDown]
    public void TearDown()
    {
        (App.GameContainer as System.IDisposable)?.Dispose();
        App.GameContainer = _savedGameContainer;
    }

    [Test]
    public void Resolve_returns_null_when_there_is_no_game_scope()
    {
        App.GameContainer = null;
        Assert.IsNull(PacketServicesGameResolve.Resolve<EventBus>());
    }

    [Test]
    public void Resolve_from_a_game_scope_that_cannot_resolve_the_type_throws_naming_the_type()
    {
        App.GameContainer = new ContainerBuilder().Build();
        var ex = Assert.Throws<VContainerException>(() => { var _ = PacketServicesGameResolve.Resolve<EventBus>(); });
        StringAssert.Contains(nameof(EventBus), ex.Message);
    }

    [Test]
    public void Resolve_does_not_swallow_resolve_failures_for_other_packet_service_types()
    {
        App.GameContainer = new ContainerBuilder().Build();
        var ex = Assert.Throws<VContainerException>(() => { var _ = PacketServicesGameResolve.Resolve<TargetManager>(); });
        StringAssert.Contains(nameof(TargetManager), ex.Message);
    }
}