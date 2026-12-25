/// <summary>
/// PlayMode / regression probes for char-select → world handoff order (#2779).
/// </summary>
public static class WorldEntryHandoffDiagnostics
{
    public static int SelectCharacterSendCount;
    public static bool MenuSceneLoadedAtLastSelectCharacterSend;

    public static void NotifySelectCharacterSent(bool menuSceneLoaded)
    {
        SelectCharacterSendCount++;
        MenuSceneLoadedAtLastSelectCharacterSend = menuSceneLoaded;
    }

    public static void Reset()
    {
        SelectCharacterSendCount = 0;
        MenuSceneLoadedAtLastSelectCharacterSend = false;
    }
}