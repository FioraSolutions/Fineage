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
///
/// Lives in <c>Assets/Editor/EditModeTests</c> (Assembly-CSharp-Editor) like
/// <see cref="LobbyRosterWorkHostPlayModeTests"/> / <see cref="AnimatorOverrideController2618PlayModeTests"/>;
/// CI runs these under the <c>unity-editmode</c> job via <c>EnterPlayMode</c>, not <c>unity-playmode</c>
/// (which only runs non-Editor test assemblies such as <c>Fineage.PlayModeTests</c>).
/// </summary>
public sealed class GameScopeTeardownRestartPlayModeTests
{
    IObjectResolver _savedGame;

    [UnitySetUp]
    public IEnumerator EnterPlayModeAndResetGameContainer()
    {
        yield return new EnterPlayMode();
        _savedGame = App.GameContainer;
        App.GameContainer = null;
    }

    [UnityTearDown]
    public IEnumerator ExitPlayModeAndRestoreGameContainer()
    {
        GameLifetimeScope[] scopes = UnityEngine.Object.FindObjectsByType<GameLifetimeScope>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < scopes.Length; i++)
        {
            if (scopes[i] != null)
                UnityEngine.Object.Destroy(scopes[i].gameObject);
        }

        (App.GameContainer as IDisposable)?.Dispose();
        App.GameContainer = _savedGame;
        yield return new ExitPlayMode();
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

    static IObjectResolver RegisterWorldInstance(World world)
    {
        var builder = new ContainerBuilder();
        builder.RegisterInstance(world);
        return builder.Build();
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
    public IEnumerator Dispose_on_scope_clears_App_GameContainer_after_frame()
    {
        GameLifetimeScope scope = CreateUnbuiltScope("teardown-dispose");
        IObjectResolver container = new ContainerBuilder().Build();
        GameLifetimeScope.PublishGameContainer(scope, container);

        ((IDisposable)scope).Dispose();
        yield return null;

        Assert.IsNull(App.GameContainer);
        (container as IDisposable)?.Dispose();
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
        IObjectResolver container = RegisterWorldInstance(world);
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
        IObjectResolver containerA = RegisterWorldInstance(worldA);
        GameLifetimeScope.PublishGameContainer(first, containerA);
        Assert.AreSame(worldA, containerA.Resolve<World>());

        ((IDisposable)first).Dispose();
        yield return null;
        Assert.IsNull(App.GameContainer);
        UnityEngine.Object.Destroy(worldGo);

        GameLifetimeScope second = CreateUnbuiltScope("teardown-second");
        var worldGoB = new GameObject("world-b");
        worldGoB.SetActive(false);
        World worldB = worldGoB.AddComponent<World>();
        IObjectResolver containerB = RegisterWorldInstance(worldB);
        GameLifetimeScope.PublishGameContainer(second, containerB);

        Assert.AreSame(worldB, containerB.Resolve<World>());

        ((IDisposable)second).Dispose();
        UnityEngine.Object.Destroy(worldGoB);
        (containerA as IDisposable)?.Dispose();
        (containerB as IDisposable)?.Dispose();
        yield return null;
    }

    [UnityTest]
    public IEnumerator PublishGameContainer_succeeds_from_scope_Awake()
    {
        var go = new GameObject("awake-publish-host");
        go.SetActive(false);
        GameLifetimeScope scope = go.AddComponent<GameLifetimeScope>();
        scope.autoRun = false;
        IObjectResolver container = new ContainerBuilder().Build();
        var probe = go.AddComponent<AwakePublishProbe>();
        probe.ContainerToPublish = container;

        go.SetActive(true);
        yield return null;

        Assert.IsTrue(probe.PublishedInAwake, "publish must run during Awake, not after a later frame");
        Assert.AreSame(container, App.GameContainer);

        UnityEngine.Object.Destroy(go);
        (container as IDisposable)?.Dispose();
        yield return null;
        Assert.IsNull(App.GameContainer);
    }

    sealed class AwakePublishProbe : MonoBehaviour
    {
        public IObjectResolver ContainerToPublish;
        public bool PublishedInAwake;

        void Awake()
        {
            GameLifetimeScope scope = GetComponent<GameLifetimeScope>();
            GameLifetimeScope.PublishGameContainer(scope, ContainerToPublish);
            PublishedInAwake = ReferenceEquals(App.GameContainer, ContainerToPublish);
        }
    }
}