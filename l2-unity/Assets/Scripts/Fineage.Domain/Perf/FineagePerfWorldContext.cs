/// <summary>Gameplay context attached to perf snapshots (position, scene, entities, ping).</summary>
public readonly struct FineagePerfWorldContext
{
    public readonly bool HasPlayerPosition;
    public readonly float PlayerX;
    public readonly float PlayerY;
    public readonly float PlayerZ;

    public readonly string ActiveSceneName;
    public readonly string StandingTile;
    public readonly int SpawnedEntityCount;
    public readonly int VisiblePawnCount;

    public readonly FineageOptionalMetric ZonePingMs;

    public FineagePerfWorldContext(
        bool hasPlayerPosition,
        float playerX,
        float playerY,
        float playerZ,
        string activeSceneName,
        string standingTile,
        int spawnedEntityCount,
        int visiblePawnCount,
        FineageOptionalMetric zonePingMs)
    {
        HasPlayerPosition = hasPlayerPosition;
        PlayerX = playerX;
        PlayerY = playerY;
        PlayerZ = playerZ;
        ActiveSceneName = activeSceneName ?? string.Empty;
        StandingTile = standingTile ?? string.Empty;
        SpawnedEntityCount = spawnedEntityCount;
        VisiblePawnCount = visiblePawnCount;
        ZonePingMs = zonePingMs;
    }

    public static FineagePerfWorldContext Empty =>
        new FineagePerfWorldContext(false, 0, 0, 0, string.Empty, string.Empty, 0, 0, FineageOptionalMetric.Unavailable);
}