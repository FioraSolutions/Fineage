using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;

/// <summary>
/// #2810 PlayMode: destroying or disposing <see cref="GameLifetimeScope"/> must not leave a stale
/// <see cref="App.GameContainer"/> that injects destroyed scene components (e.g. lobby pawn
/// <see cref="SurfaceDetector"/>).
/// </summary>
public sealed class GameScopeTeardownRestartPlayModeTests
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
        var scopes = UnityEngine.Object.FindObjectsByType<GameLifetimeScope>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < scopes.Length; i++)
        {
            if (scopes[i] != null)
                UnityEngine.Object.Destroy(scopes[i].gameObject);
        }

        (App.GameContainer as IDisposable)?.Dispose();
        App.GameContainer = _savedGame;
    }

    static GameLifetimeScope CreateUnbuiltScope(string name)
    {
        var go = new GameObject(name);
        var scope = go.AddComponent<GameLifetimeScope>();
        scope.autoRun = false;
        return scope;
    }

    [UnityTest]
    public IEnumerator Destroying_scope_clears_App_GameContainer_after_a_frame()
    {
        GameLifetimeScope scope = CreateUnbuiltScope("teardown-destroy");
        IObjectResolver container = new ContainerBuilder().Build();
        GameLifetimeScope.PublishGameContainer(scope, container);
        Assert.AreSame(container, App.GameContainer);

        UnityEngine.Object.Destroy(scope.gameObject);
        yield return null;

        Assert.IsNull(App.GameContainer);
        (container as IDisposable)?.Dispose();
    }

    [UnityTest]
    public IEnumerator Dispose_on_scope_clears_App_GameContainer_immediately()
    {
        GameLifetimeScope scope = CreateUnbuiltScope("teardown-dispose");
        IObjectResolver container = new ContainerBuilder().Build();
        GameLifetimeScope.PublishGameContainer(scope, container);

        scope.Dispose();
        Assert.IsNull(App.GameContainer);
        (container as IDisposable)?.Dispose();
        yield return null;
    }

    [UnityTest]
    public IEnumerator Destroying_older_scope_does_not_clear_newer_GameContainer()
    {
        GameLifetimeScope older = CreateUnbuiltScope("teardown-older");
        IObjectResolver olderContainer = new ContainerBuilder().Build();
        GameLifetimeScope.PublishGameContainer(older, olderContainer);

        GameLifetimeScope newer = CreateUnbuiltScope("teardown-newer");
        IObjectResolver newerContainer = new ContainerBuilder().Build();
        GameLifetimeScope.PublishGameContainer(newer, newerContainer);

        UnityEngine.Object.Destroy(older.gameObject);
        yield return null;

        Assert.AreSame(newerContainer, App.GameContainer);
        UnityEngine.Object.Destroy(newer.gameObject);
        yield return null;
        Assert.IsNull(App.GameContainer);

        (olderContainer as IDisposable)?.Dispose();
        (newerContainer as IDisposable)?.Dispose();
    }

    [UnityTest]
    public IEnumerator SurfaceDetector_inject_after_scope_teardown_does_not_throw()
    {
        GameLifetimeScope scope = CreateUnbuiltScope("teardown-surface");
        var worldGo = new GameObject("world");
        worldGo.SetActive(false);
        var world = worldGo.AddComponent<World>();

        var builder = new ContainerBuilder();
        builder.RegisterComponent(world);
        IObjectResolver container = builder.Build();
        GameLifetimeScope.PublishGameContainer(scope, container);

        UnityEngine.Object.Destroy(worldGo);
        UnityEngine.Object.Destroy(scope.gameObject);
        yield return null;
        Assert.IsNull(App.GameContainer);

        var pawn = new GameObject("lobby-pawn-probe");
        LogAssert.NoUnexpectedReceived();
        pawn.AddComponent<SurfaceDetector>();
        yield return null;
        LogAssert.NoUnexpectedReceived();

        UnityEngine.Object.Destroy(pawn);
        (container as IDisposable)?.Dispose();
    }

    [UnityTest]
    public IEnumerator Republishing_after_teardown_resolves_fresh_world()
    {
        GameLifetimeScope first = CreateUnbuiltScope("teardown-first");
        var worldGo = new GameObject("world-a");
        worldGo.SetActive(false);
        World worldA = worldGo.AddComponent<World>();
        var builderA = new ContainerBuilder();
        builderA.RegisterComponent(worldA);
        IObjectResolver containerA = builderA.Build();
        GameLifetimeScope.PublishGameContainer(first, containerA);
        Assert.AreSame(worldA, App.GameContainer.Resolve<World>());

        first.Dispose();
        Assert.IsNull(App.GameContainer);
        UnityEngine.Object.Destroy(worldGo);

        GameLifetimeScope second = CreateUnbuiltScope("teardown-second");
        var worldGoB = new GameObject("world-b");
        worldGoB.SetActive(false);
        World worldB = worldGoB.AddComponent<World>();
        var builderB = new ContainerBuilder();
        builderB.RegisterComponent(worldB);
        IObjectResolver containerB = builderB.Build();
        GameLifetimeScope.PublishGameContainer(second, containerB);

        Assert.AreSame(worldB, App.GameContainer.Resolve<World>());

        second.Dispose();
        UnityEngine.Object.Destroy(worldGoB);
        (containerA as IDisposable)?.Dispose();
        (containerB as IDisposable)?.Dispose();
        yield return null;
    }
}