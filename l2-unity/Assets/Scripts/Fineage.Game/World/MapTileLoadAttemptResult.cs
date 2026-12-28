/// <summary>Per-tile outcome of a single <see cref="SceneLoader"/> load attempt.</summary>
public enum MapTileLoadAttemptOutcome
{
    None,
    PresentPrefab,
    PresentUnityScene,
    Failed,
    Cancelled,
}

/// <summary>Per-tile outcome of a single <see cref="SceneLoader"/> load attempt.</summary>
public readonly struct MapTileLoadAttemptResult
{
    public MapTileLoadAttemptOutcome Outcome { get; }
    public string FailureMessage { get; }

    public MapTileLoadAttemptResult(MapTileLoadAttemptOutcome outcome, string failureMessage)
    {
        Outcome = outcome;
        FailureMessage = failureMessage;
    }

    public bool ContentPresent =>
        Outcome == MapTileLoadAttemptOutcome.PresentPrefab
        || Outcome == MapTileLoadAttemptOutcome.PresentUnityScene;

    public bool LoadedAsUnitySceneTile =>
        Outcome == MapTileLoadAttemptOutcome.PresentUnityScene;

    public bool IsCancelled => Outcome == MapTileLoadAttemptOutcome.Cancelled;

    public static MapTileLoadAttemptResult None =>
        new MapTileLoadAttemptResult(MapTileLoadAttemptOutcome.None, null);

    public static MapTileLoadAttemptResult Cancelled =>
        new MapTileLoadAttemptResult(MapTileLoadAttemptOutcome.Cancelled, null);

    public static MapTileLoadAttemptResult Failed(string failureMessage) =>
        new MapTileLoadAttemptResult(MapTileLoadAttemptOutcome.Failed, failureMessage ?? string.Empty);

    public static MapTileLoadAttemptResult PresentPrefab =>
        new MapTileLoadAttemptResult(MapTileLoadAttemptOutcome.PresentPrefab, null);

    public static MapTileLoadAttemptResult PresentUnityScene =>
        new MapTileLoadAttemptResult(MapTileLoadAttemptOutcome.PresentUnityScene, null);
}