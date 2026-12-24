using System;

/// <summary>App-scope hook for pre-spawn world-entry failure cleanup (#2779).</summary>
public static class WorldEntryFailureDispatcher
{
    public static Action<string, CharSelectNetworkPhaseResult> PreSpawnFailure;

    public static void Report(string message, CharSelectNetworkPhaseResult outcome)
    {
        if (PreSpawnFailure != null)
            PreSpawnFailure.Invoke(message, outcome);
    }
}