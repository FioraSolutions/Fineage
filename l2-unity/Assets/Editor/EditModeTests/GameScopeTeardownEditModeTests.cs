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

    static GameLifetimeScope CreateUnbuiltScope(string name)
    {
        var go = new GameObject(name);
        go.SetActive(false);
        GameLifetimeScope scope = go.AddComponent<GameLifetimeScope>();
        scope.autoRun = false;
        go.SetActive(true);
        return scope;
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
        GameLifetimeScope scope = CreateUnbuiltScope("scope");
        var ex = Assert.Throws<InvalidOperationException>(() =>
            GameLifetimeScope.PublishGameContainer(scope, null));
        StringAssert.Contains("Refused to publish", ex.Message);
        UnityEngine.Object.DestroyImmediate(scope.gameObject);
    }

    [Test]
    public void PublishGameContainer_refuses_destroyed_scope()
    {
        GameLifetimeScope scope = CreateUnbuiltScope("scope");
        IObjectResolver container = new ContainerBuilder().Build();
        UnityEngine.Object.DestroyImmediate(scope.gameObject);
        var ex = Assert.Throws<InvalidOperationException>(() =>
            GameLifetimeScope.PublishGameContainer(scope, container));
        StringAssert.Contains("Refused to publish", ex.Message);
        (container as IDisposable)?.Dispose();
    }

    [Test]
    public void PublishGameContainer_does_not_gate_on_scene_isLoaded()
    {
        GameLifetimeScope scope = CreateUnbuiltScope("scope");
        IObjectResolver container = new ContainerBuilder().Build();
        Assert.DoesNotThrow(() => GameLifetimeScope.PublishGameContainer(scope, container));
        Assert.AreSame(container, App.GameContainer);
        UnityEngine.Object.DestroyImmediate(scope.gameObject);
        (container as IDisposable)?.Dispose();
    }

    [Test]
    public void ClearPublishedGameContainer_only_clears_when_this_scope_published()
    {
        GameLifetimeScope scopeA = CreateUnbuiltScope("scope-a");
        IObjectResolver containerA = new ContainerBuilder().Build();
        GameLifetimeScope.PublishGameContainer(scopeA, containerA);

        GameLifetimeScope scopeB = CreateUnbuiltScope("scope-b");
        IObjectResolver containerB = new ContainerBuilder().Build();
        GameLifetimeScope.PublishGameContainer(scopeB, containerB);

        GameLifetimeScope.ClearPublishedGameContainer(scopeA);
        Assert.AreSame(containerB, App.GameContainer, "newer publish must survive older scope clear");

        GameLifetimeScope.ClearPublishedGameContainer(scopeB);
        Assert.IsNull(App.GameContainer);

        UnityEngine.Object.DestroyImmediate(scopeA.gameObject);
        UnityEngine.Object.DestroyImmediate(scopeB.gameObject);
        (containerA as IDisposable)?.Dispose();
        (containerB as IDisposable)?.Dispose();
    }
}