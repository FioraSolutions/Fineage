using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Tracks additive map-tile scenes (l2_lobby) that already ran sway/deco/terrain-corner bind.
/// Clears handles on <see cref="SceneManager.sceneUnloaded"/> so login cycles re-bind cleanly.
/// </summary>
public static class MapTileBoundSceneRegistry
{
    static readonly HashSet<int> BoundHandles = new HashSet<int>();
    static bool _subscribed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        BoundHandles.Clear();
        _subscribed = false;
    }

    static void EnsureSubscribed()
    {
        if (_subscribed)
            return;
        _subscribed = true;
        SceneManager.sceneUnloaded += OnSceneUnloaded;
    }

    static void OnSceneUnloaded(Scene scene) => ReleaseSceneBind(scene);

    /// <summary>Returns true the first time a loaded scene should run tile bind.</summary>
    public static bool TryClaimSceneBind(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded)
            return false;
        EnsureSubscribed();
        return BoundHandles.Add(scene.handle);
    }

    public static void ReleaseSceneBind(Scene scene)
    {
        if (scene.IsValid())
            BoundHandles.Remove(scene.handle);
    }

    public static bool IsSceneBound(Scene scene) =>
        scene.IsValid() && BoundHandles.Contains(scene.handle);
}