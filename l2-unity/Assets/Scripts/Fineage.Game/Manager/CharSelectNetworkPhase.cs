/// <summary>Shared char-select → zone network wait rules (#2779).</summary>
public enum CharSelectNetworkPhaseResult
{
    InProgress = 0,
    Spawned = 1,
    Failed = 2,
    TimedOut = 3,
    Cancelled = 4,
}

public static class CharSelectNetworkPhase
{
    public static CharSelectNetworkPhaseResult Result { get; private set; } = CharSelectNetworkPhaseResult.InProgress;

    public static string FailureMessage { get; private set; }

    /// <summary>EditMode / PlayMode override; null uses <see cref="CharSelectEnterGuard.TimeoutSeconds"/>.</summary>
    public static float? TestTimeoutSeconds;

    public static float ActiveTimeoutSeconds =>
        TestTimeoutSeconds ?? CharSelectEnterGuard.TimeoutSeconds;

    public static void Begin() => Reset();

    public static void Reset()
    {
        Result = CharSelectNetworkPhaseResult.InProgress;
        FailureMessage = null;
    }

    public static void MarkSpawned() => Result = CharSelectNetworkPhaseResult.Spawned;

    public static void MarkFailed(string message)
    {
        Result = CharSelectNetworkPhaseResult.Failed;
        FailureMessage = message;
    }

    public static void MarkTimedOut(string message = null)
    {
        Result = CharSelectNetworkPhaseResult.TimedOut;
        FailureMessage = message ?? "Could not enter the world. Try again.";
    }

    public static void MarkCancelled()
    {
        Result = CharSelectNetworkPhaseResult.Cancelled;
        FailureMessage = null;
    }

    public static bool HasTimedOut(float elapsedSeconds, bool stillEntering) =>
        stillEntering && elapsedSeconds >= ActiveTimeoutSeconds;
}