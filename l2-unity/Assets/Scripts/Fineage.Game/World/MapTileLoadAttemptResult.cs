/// <summary>Per-tile outcome of a single <see cref="SceneLoader"/> load attempt.</summary>
public readonly struct MapTileLoadAttemptResult
{
    public bool ContentPresent { get; }
    public bool LoadedAsUnitySceneTile { get; }
    public string FailureMessage { get; }

    public MapTileLoadAttemptResult(bool contentPresent, bool loadedAsUnitySceneTile, string failureMessage = null)
    {
        ContentPresent = contentPresent;
        LoadedAsUnitySceneTile = loadedAsUnitySceneTile;
        FailureMessage = failureMessage;
    }

    public static MapTileLoadAttemptResult Absent(string failureMessage) =>
        new MapTileLoadAttemptResult(false, false, failureMessage);

    public static MapTileLoadAttemptResult PresentPrefab =>
        new MapTileLoadAttemptResult(true, false);

    public static MapTileLoadAttemptResult PresentUnityScene =>
        new MapTileLoadAttemptResult(true, true);
}