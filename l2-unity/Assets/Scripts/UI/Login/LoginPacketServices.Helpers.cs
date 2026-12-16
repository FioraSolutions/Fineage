public static partial class LoginPacketServices
{
    static CharSelectWindow LegacyCharSelectWindowInstance() => CharSelectWindow.Instance;

    static CharCreationWindow LegacyCharCreationWindowInstance() => CharCreationWindow.Instance;

    static CharacterSelector LegacyCharacterSelectorInstance() => CharacterSelector.Instance;

    static CharacterCreator LegacyCharacterCreatorInstance() => CharacterCreator.Instance;

    static LoginCameraManager LegacyLoginCameraInstance() => LoginCameraManager.Instance;

    static LobbyPawnViewManipulator LegacyLobbyPawnViewInstance()
    {
        LoginCameraManager cameras = LoginCameraManager.Instance;
        if (cameras == null)
            return null;
        return cameras.GetComponent<LobbyPawnViewManipulator>();
    }
}
