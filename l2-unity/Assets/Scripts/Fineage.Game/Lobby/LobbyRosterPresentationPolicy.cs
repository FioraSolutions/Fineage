/// <summary>When the char-select hall camera should stay off until roster pawns are ready.</summary>
public static class LobbyRosterPresentationPolicy
{
    public static bool IsRosterBuildInFlight(bool rosterBuildActive, bool hasBatchRevealCoordinator) =>
        rosterBuildActive || hasBatchRevealCoordinator;

    public static bool ShouldDeferCharSelectHallCamera(bool rosterBuildActive, bool hasBatchRevealCoordinator) =>
        IsRosterBuildInFlight(rosterBuildActive, hasBatchRevealCoordinator);
}