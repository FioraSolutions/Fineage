using System.Reflection;
using NUnit.Framework;
using VContainer;

/// <summary>
/// #2238: GamePacketServices.ResolveFromGame used to catch every resolve failure and return null, so a game scope that
/// could not resolve a service silently handed callers the legacy singleton. A scope that exists must resolve or throw
/// (VContainerException names the type); only "no game scope at all" yields null.
/// </summary>
public sealed class GamePacketServicesResolveEditModeTests
{
    const BindingFlags StaticPrivate = BindingFlags.Static | BindingFlags.NonPublic;

    IObjectResolver _savedGameContainer;
    object _savedAnimations;
    object _savedBus;

    static FieldInfo Slot(string name)
    {
        FieldInfo f = typeof(GamePacketServices).GetField(name, StaticPrivate);
        Assert.IsNotNull(f, "GamePacketServices static slot " + name);
        return f;
    }

    [SetUp]
    public void SetUp()
    {
        _savedGameContainer = App.GameContainer;
        _savedAnimations = Slot("_animations").GetValue(null);
        _savedBus = Slot("_bus").GetValue(null);
        Slot("_animations").SetValue(null, null);
        Slot("_bus").SetValue(null, null);
        // A scope that exists but has nothing registered: every resolve of a game service fails.
        App.GameContainer = new ContainerBuilder().Build();
    }

    [TearDown]
    public void TearDown()
    {
        (App.GameContainer as System.IDisposable)?.Dispose();
        App.GameContainer = _savedGameContainer;
        Slot("_animations").SetValue(null, _savedAnimations);
        Slot("_bus").SetValue(null, _savedBus);
    }

    [Test]
    public void Animations_from_a_game_scope_that_cannot_resolve_them_throws_naming_the_type()
    {
        var ex = Assert.Throws<VContainerException>(() => { var _ = GamePacketServices.Animations; });
        StringAssert.Contains(nameof(IAnimationManager), ex.Message);
    }

    [Test]
    public void Bus_from_a_game_scope_that_cannot_resolve_it_throws_naming_the_type()
    {
        var ex = Assert.Throws<VContainerException>(() => { var _ = GamePacketServices.Bus; });
        StringAssert.Contains(nameof(EventBus), ex.Message);
    }
}
