/// <summary>
/// Tracks whether a prefab-tile instantiate pass completed so actor resnap can run safely.
/// </summary>
public sealed class MapTilePrefabTileLoadState
{
    public enum Phase
    {
        Idle,
        Instantiating,
        Complete,
        Cancelled,
        Failed
    }

    public Phase CurrentPhase { get; private set; } = Phase.Idle;

    public bool AllowActorResnap => CurrentPhase == Phase.Complete;

    public void BeginInstantiate()
    {
        CurrentPhase = Phase.Instantiating;
    }

    public void MarkComplete()
    {
        if (CurrentPhase == Phase.Instantiating)
            CurrentPhase = Phase.Complete;
    }

    /// <summary>Prefab-tile already present (cache hit) — colliders exist without a new instantiate pass.</summary>
    public void MarkReadyWithoutInstantiatePass()
    {
        CurrentPhase = Phase.Complete;
    }

    public void MarkCancelled()
    {
        if (CurrentPhase == Phase.Instantiating)
            CurrentPhase = Phase.Cancelled;
    }

    public void MarkFailed()
    {
        if (CurrentPhase == Phase.Instantiating)
            CurrentPhase = Phase.Failed;
    }

    /// <summary>Marks a listed tile failed even when no instantiate pass was started.</summary>
    public void ForceFailed()
    {
        if (CurrentPhase == Phase.Complete)
            return;
        CurrentPhase = Phase.Failed;
    }

    public void Reset()
    {
        CurrentPhase = Phase.Idle;
    }
}