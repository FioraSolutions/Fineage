/// <summary>
/// Interlude MinimapWnd <c>AdjustMapView(player)</c> runs only when the local player
/// exists in world state. Early HUD open must not log-and-continue.
/// </summary>
public static class MapPlayerAdjustViewPolicy
{
    public static bool ShouldSnapMapToLocalPlayer(bool localPlayerOnMap) => localPlayerOnMap;

    public static bool ShouldDeferSnapUntilLocalPlayer(bool localPlayerOnMap) => !localPlayerOnMap;
}