using UnityEngine;

/// <summary>
/// Preloads shared character-select pawn assets on the login screen while account lobby tables are ready.
/// </summary>
public static class LobbyRosterLoginWarmup
{
    public static int Generation => LobbyRosterPreloadSession.Generation;

    public static bool IsRunning => LobbyRosterPreloadSession.IsLoginWarmupRunning;

    /// <summary>Begins (or continues) login-time preload; no-op when tables are not ready.</summary>
    public static void TryStartOnAccountLobbyReady(MonoBehaviour coroutineHost) =>
        LobbyRosterPreloadSession.TryStartLoginWarmup(coroutineHost);

    /// <summary>Hands off login preload to the first roster build without cancelling in-flight loads.</summary>
    public static void YieldToRosterBuild() => LobbyRosterPreloadSession.YieldToRosterBuild();

    public static void Cancel() => LobbyRosterPreloadSession.Cancel();
}