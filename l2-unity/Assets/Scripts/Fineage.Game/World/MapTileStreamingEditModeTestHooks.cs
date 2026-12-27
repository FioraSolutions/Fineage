#if UNITY_EDITOR
using System;
using System.Collections.Generic;

/// <summary>EditMode-only controls to simulate listed-tile load failures without mutating the catalog.</summary>
public static class MapTileStreamingEditModeTestHooks
{
    struct ForcedFailure
    {
        public string Message;
        public Exception Exception;
    }

    static readonly Dictionary<string, ForcedFailure> RuntimeFailures =
        new Dictionary<string, ForcedFailure>(StringComparer.Ordinal);

    static readonly Dictionary<string, ForcedFailure> WorldEntryFailures =
        new Dictionary<string, ForcedFailure>(StringComparer.Ordinal);

    public static void ForceRuntimeTileLoadFailure(string tile, string message)
    {
        RuntimeFailures[tile] = new ForcedFailure(message, null);
    }

    public static void ForceRuntimeTileLoadException(string tile, Exception exception)
    {
        RuntimeFailures[tile] = new ForcedFailure(null, exception);
    }

    public static void ForceWorldEntryTileLoadFailure(string tile, string message)
    {
        WorldEntryFailures[tile] = new ForcedFailure(message, null);
    }

    public static void Reset()
    {
        RuntimeFailures.Clear();
        WorldEntryFailures.Clear();
    }

    internal static bool TryConsume(
        MapTileLoadInvocation invocation,
        string tile,
        out string failureMessage,
        out Exception failureException)
    {
        Dictionary<string, ForcedFailure> map = invocation == MapTileLoadInvocation.WorldEntry
            ? WorldEntryFailures
            : RuntimeFailures;
        if (map.TryGetValue(tile, out ForcedFailure failure))
        {
            map.Remove(tile);
            failureMessage = failure.Message;
            failureException = failure.Exception;
            return true;
        }

        failureMessage = null;
        failureException = null;
        return false;
    }
}
#endif