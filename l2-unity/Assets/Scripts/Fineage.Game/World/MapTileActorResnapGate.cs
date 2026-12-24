/// <summary>
/// Whether actor resnap is allowed after a prefab-tile load pass.
/// </summary>
public enum MapTileActorResnapOutcome
{
    Completed,
    Cancelled,
    Failed,
    BlockedNotReady
}

/// <summary>
/// Caller context for <see cref="MapTileActorResnapGate.Evaluate"/>.
/// </summary>
public readonly struct MapTileActorResnapContext
{
    public MapTileActorResnapContext(
        bool callerTilePresent,
        bool prefabTileRootRegistered,
        bool loadedAsUnitySceneTile)
    {
        CallerTilePresent = callerTilePresent;
        PrefabTileRootRegistered = prefabTileRootRegistered;
        LoadedAsUnitySceneTile = loadedAsUnitySceneTile;
    }

    public bool CallerTilePresent { get; }
    /// <summary>True when colliders come from a prior SceneLoader prefab-tile root.</summary>
    public bool PrefabTileRootRegistered { get; }
    /// <summary>True when the tile was additive-loaded as a Unity scene (no prefab instantiate pass).</summary>
    public bool LoadedAsUnitySceneTile { get; }
}

public static class MapTileActorResnapGate
{
    public static MapTileActorResnapOutcome Evaluate(
        MapTilePrefabTileLoadState state,
        MapTileActorResnapContext context)
    {
        if (state == null)
            return MapTileActorResnapOutcome.BlockedNotReady;
        if (state.AllowActorResnap)
            return MapTileActorResnapOutcome.Completed;

        if (context.CallerTilePresent
            && state.CurrentPhase == MapTilePrefabTileLoadState.Phase.Idle
            && (context.PrefabTileRootRegistered || context.LoadedAsUnitySceneTile))
        {
            return MapTileActorResnapOutcome.Completed;
        }

        switch (state.CurrentPhase)
        {
            case MapTilePrefabTileLoadState.Phase.Cancelled:
                return MapTileActorResnapOutcome.Cancelled;
            case MapTilePrefabTileLoadState.Phase.Failed:
                return MapTileActorResnapOutcome.Failed;
            default:
                return MapTileActorResnapOutcome.BlockedNotReady;
        }
    }

    public static MapTileActorResnapOutcome Evaluate(MapTilePrefabTileLoadState state)
    {
        return Evaluate(state, default);
    }
}