/// <summary>Client-side Game.unity + tile load during world entry (#2762 / #2779).</summary>
public enum WorldClientLoadState
{
    NotStarted = 0,
    PreparingGameHud = 1,
    ReadyForNetwork = 2,
    LoadingTile = 3,
    Complete = 4,
    Failed = 5,
    Cancelled = 6,
}