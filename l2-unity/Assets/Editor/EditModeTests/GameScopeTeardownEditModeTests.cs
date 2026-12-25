using System;
using NUnit.Framework;
using UnityEngine;
using VContainer;

/// <summary>
/// #2810: game-scope static resolver teardown and publish guards.
/// </summary>
public sealed class GameScopeTeardownEditModeTests
{
    IObjectResolver _savedGame;

    [SetUp]
    public void SetUp()
    {
        _savedGame = App.GameContainer;
        App.GameContainer = null;
    }

    [TearDown]
    public void TearDown()
    {
        (App.GameContainer as IDisposable)?.Dispose();
        App.GameContainer = _savedGame;
    }

    [Test]
    public void PacketServicesGameResolve_returns_null_when_game_container_is_null()
    {
        AppContainers.GameContainer = null;
        Assert.IsNull(PacketServicesGameResolve.Resolve<World>());
    }

    [Test]
    public void PublishGameContainer_refuses_null_container()
    {
        var go = new GameObject("scope");
        var scope = go.AddComponent<GameLifetimeScope>();
        scope.autoRun = false;
        var ex = Assert.Throws<InvalidOperationException>(() =>
            GameLifetimeScope.PublishGameContainer(scope, null));
        StringAssert.Contains("Refused to publish", ex.Message);
        UnityEngine.Object.DestroyImmediate(go);
    }

    [Test]
    public void PublishGameContainer_refuses_destroyed_scope()
    {
        var go = new GameObject("scope");
        var scope = go.AddComponent<GameLifetimeScope>();
        scope.autoRun = false;
        IObjectResolver container = new ContainerBuilder().Build();
        UnityEngine.Object.DestroyImmediate(go);
        var ex = Assert.Throws<InvalidOperationException>(() =>
            GameLifetimeScope.PublishGameContainer(scope, container));
        StringAssert.Contains("Refused to publish", ex.Message);
        (container as IDisposable)?.Dispose();
    }

    [Test]
    public void ClearPublishedGameContainer_only_clears_when_this_scope_published()
    {
        var goA = new GameObject("scope-a");
        var scopeA = goA.AddComponent<GameLifetimeScope>();
        scopeA.autoRun = false;
        IObjectResolver containerA = new ContainerBuilder().Build();
        GameLifetimeScope.PublishGameContainer(scopeA, containerA);

        var goB = new GameObject("scope-b");
        var scopeB = goB.AddComponent<GameLifetimeScope>();
        scopeB.autoRun = false;
        IObjectResolver containerB = new ContainerBuilder().Build();
        GameLifetimeScope.PublishGameContainer(scopeB, containerB);

        GameLifetimeScope.ClearPublishedGameContainer(scopeA);
        Assert.AreSame(containerB, App.GameContainer, "newer publish must survive older scope clear");

        GameLifetimeScope.ClearPublishedGameContainer(scopeB);
        Assert.IsNull(App.GameContainer);

        UnityEngine.Object.DestroyImmediate(goA);
        UnityEngine.Object.DestroyImmediate(goB);
        (containerA as IDisposable)?.Dispose();
        (containerB as IDisposable)?.Dispose();
    }
}