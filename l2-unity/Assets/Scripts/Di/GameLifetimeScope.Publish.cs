using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;

public sealed partial class GameLifetimeScope
{
    IObjectResolver _published;

    /// <summary>
    /// Publishes the built game container to <see cref="App.GameContainer"/> when this scope is live.
    /// All writes to the static game resolver must go through this API (and <see cref="ClearPublishedGameContainer"/>).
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
        if (scope == null)
            return;

        if (scope._published != null && ReferenceEquals(App.GameContainer, scope._published))
            App.GameContainer = null;
        scope._published = null;
    }

    /// <summary>
    /// Attempts to adopt an existing scene scope for injection only (no overwrite when another container is published).
    /// </summary>
    internal static bool TryAdoptLiveScopeForInjection(GameLifetimeScope scope)
    {
        if (scope == null || App.GameContainer != null)
            return false;
        if (!CanPublishFromScope(scope, scope.Container))
            return false;

        scope._published = scope.Container;
        App.GameContainer = scope.Container;
        return true;
    }

    static bool CanPublishFromScope(GameLifetimeScope scope, IObjectResolver container)
    {
        if (container == null)
            return false;

        // UnityEngine.Object fake-null after destroy.
        if (!scope)
            return false;

        Scene scene = scope.gameObject.scene;
        if (!scene.IsValid() || !scene.isLoaded)
            return false;

        return true;
    }

    void ClearPublishedFromInstance()
    {
        ClearPublishedGameContainer(this);
    }

    public new void Dispose()
    {
        ClearPublishedFromInstance();
        base.Dispose();
    }

    protected override void OnDestroy()
    {
        ClearPublishedFromInstance();
        base.OnDestroy();
    }
}