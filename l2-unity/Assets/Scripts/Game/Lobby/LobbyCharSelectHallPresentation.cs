using UnityEngine;

/// <summary>
/// Switches to the character-select hall camera once roster pawns are visible (or immediately when there is nothing to build).
/// </summary>
public static class LobbyCharSelectHallPresentation
{
    public static void TrySwitchToCharSelectHall()
    {
        LoginCameraManager camera = LoginPacketServices.LoginCamera;
        if (camera == null)
        {
            Debug.LogError(
                "[LobbyCharSelectHallPresentation] LoginCameraManager missing — cannot show character hall.");
            return;
        }

        camera.SwitchCamera("CharSelect");
    }
}