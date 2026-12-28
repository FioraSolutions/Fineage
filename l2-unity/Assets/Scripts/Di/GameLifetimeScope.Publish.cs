using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;

public sealed partial class GameLifetimeScope
{
    IObjectResolver _published;
    bool _tornDown;
    int _gameScopeBindingId;
    bool _gameScopeBindingBuildCompleted;
    bool _gameScopeTeardownRan;

    internal int GameScopeBindingId => _gameScopeBindingId;
    internal bool GameScopeBindingBuildCompleted => _gameScopeBindingBuildCompleted;
    internal bool GameScopeTeardownRan => _gameScopeTeardownRan;

    internal void SetGameScopeBindingId(int scopeId, bool buildCompleted)
    {
        _gameScopeBindingId = scopeId;
        _gameScopeBindingBuildCompleted = buildCompleted;
    }

    internal void MarkGameScopeTeardownRan() => _gameScopeTeardownRan = true;

    /// <summary>
    /// Publishes the built game container to <see cref="App.GameContainer"/> when this scope is live.
    /// All writes to the static game resolver must go through this API (and <see cref="ClearPublishedGameContainer"/>).
    /// Does not gate on <see cref="Scene.isLoaded"/> — Unity reports false during scene-load <c>Awake</c> (known Unity behavior).
    /// </summary>
    public static void PublishGameContainer(GameLifetimeScope scope, IObjectResolver container)
    {
        if (!CanPublishFromScope(scope, container))
        {
            throw new InvalidOperationException(
                "[GameLifetimeScope] Refused to publish game container — scope is not live or container is null.");
        }

        scope._published = container;
        App.GameContainer = container;
    }

    /// <summary>
    /// Clears <see cref="App.GameContainer"/> when this scope published it. Safe after <c>DisposeCore</c> nulls
    /// <see cref="LifetimeScope.Container"/> because publish ownership is tracked in <see cref="_published"/>.
    /// </summary>
    public static void ClearPublishedGameContainer(GameLifetimeScope scope)
    {
        // Reference null check — Unity's == treats destroyed components as null and would skip cleanup.
        if (scope is null)
            return;

        if (scope._published != null && ReferenceEquals(App.GameContainer, scope._published))
            App.GameContainer = null;
        scope._published = null;
    }

    /// <summary>
    /// Attempts to adopt an existing scene scope for injection only (no overwrite when another container is published).
    /// Requires a loaded scene so a dying unload scope is not re-published.
    /// </summary>
    internal static bool TryAdoptLiveScopeForInjection(GameLifetimeScope scope)
    {
        if (scope is null || App.GameContainer != null || scope._tornDown || !scope)
            return false;

        IObjectResolver container = scope.Container;
        if (container == null)
            return false;

        Scene scene = scope.gameObject.scene;
        if (!scene.IsValid() || !scene.isLoaded)
            return false;

        scope._published = container;
        App.GameContainer = container;
        return true;
    }

    static bool CanPublishFromScope(GameLifetimeScope scope, IObjectResolver container)
    {
        if (container == null)
            return false;

        if (!scope || scope._tornDown)
            return false;

        return true;
    }

    void ClearPublishedFromInstance()
    {
        ClearPublishedGameContainer(this);
    }

    protected override void OnDestroy()
    {
        _tornDown = true;
        ClearPublishedFromInstance();
        GameScopePacketServicesRegistry.TeardownIfOwner(this);
        base.OnDestroy();
    }
}