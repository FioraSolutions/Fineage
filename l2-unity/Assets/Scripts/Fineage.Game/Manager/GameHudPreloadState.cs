/// <summary>Tracked Game.unity load during world entry (login no longer preloads Game) (#2762).</summary>
public enum GameHudPreloadState
{
    NotStarted = 0,
    InProgress = 1,
    Complete = 2,
    Failed = 3,
}