/// <summary>Shared char-select → zone network wait rules (#2779).</summary>
public static class CharSelectNetworkPhase
{
    public static bool HasTimedOut(float elapsedSeconds, bool stillEntering) =>
        stillEntering && elapsedSeconds >= CharSelectEnterGuard.TimeoutSeconds;
}