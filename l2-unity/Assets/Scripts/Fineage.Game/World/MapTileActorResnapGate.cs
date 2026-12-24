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

public static class MapTileActorResnapGate
{
    public static MapTileActorResnapOutcome Evaluate(MapTilePrefabTileLoadState state)
    {
        if (state == null)
            return MapTileActorResnapOutcome.BlockedNotReady;
        if (state.AllowActorResnap)
            return MapTileActorResnapOutcome.Completed;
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
}