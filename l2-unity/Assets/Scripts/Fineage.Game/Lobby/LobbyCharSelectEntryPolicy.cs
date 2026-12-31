/// <summary>Pure rules for char-select entry presentation (#3182).</summary>
public static class LobbyCharSelectEntryPolicy
{
    public static bool IsForestOverlayViolation(bool charSelectWindowVisible, bool forestLoginCameraActive) =>
        charSelectWindowVisible && forestLoginCameraActive;

    public static bool ShouldDeferCharSelectReveal(bool deferHallCameraForRoster) => deferHallCameraForRoster;
}