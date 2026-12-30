using System;
using System.Collections.Generic;
using System.Diagnostics;

/// <summary>Throttled drops for CL-4b wire-generation gates (#2758).</summary>
public static class ZoneWireGenerationDropLog
{
    const int LogIntervalMs = 2_000;
    static readonly TimeSpan SessionWindow = TimeSpan.FromMinutes(10);

    static readonly Dictionary<string, int> Counts = new Dictionary<string, int>();
    static readonly Dictionary<string, long> LastLogTickMs = new Dictionary<string, long>();
    static DateTime _sessionStartUtc = DateTime.UtcNow;

    public static void Reset()
    {
        Counts.Clear();
        LastLogTickMs.Clear();
        _sessionStartUtc = DateTime.UtcNow;
    }

    /// <summary>Session drop count per packet + relation (rolls over every <see cref="SessionWindow"/>).</summary>
    public static int GetSessionDropCount(string packetName, ZoneWireGenerationGate.Relation relation)
    {
        if (string.IsNullOrEmpty(packetName))
            packetName = "packet";
        PruneSessionIfExpired();
        return Counts.TryGetValue(CountKey(packetName, relation), out int count) ? count : 0;
    }

    public static void MaybeLog(
        string packetName,
        int objectId,
        uint wireGeneration,
        ZoneWireGenerationGate.Relation relation)
    {
        if (string.IsNullOrEmpty(packetName))
            packetName = "packet";

        PruneSessionIfExpired();

        string countKey = CountKey(packetName, relation);
        Counts.TryGetValue(countKey, out int count);
        Counts[countKey] = count + 1;

        long nowMs = MonotonicMilliseconds();
        if (LastLogTickMs.TryGetValue(countKey, out long lastMs) && nowMs - lastMs < LogIntervalMs)
            return;
        LastLogTickMs[countKey] = nowMs;

        string message = "[WireGen] drop " + packetName + " objectId=" + objectId + " wireGen=" + wireGeneration
            + " relation=" + relation;
        if (count > 0)
            message += " (repeated; counted=" + (count + 1) + " for " + packetName + "+" + relation + ")";

        if (relation == ZoneWireGenerationGate.Relation.ZeroGeneration)
            FineageLog.Error(FineageLogCategory.Net, message);
        else
            FineageLog.Warn(FineageLogCategory.Net, message);
    }

    static void PruneSessionIfExpired()
    {
        if (DateTime.UtcNow - _sessionStartUtc < SessionWindow)
            return;
        Counts.Clear();
        LastLogTickMs.Clear();
        _sessionStartUtc = DateTime.UtcNow;
    }

    static string CountKey(string packetName, ZoneWireGenerationGate.Relation relation) =>
        packetName + "\0" + relation;

    static long MonotonicMilliseconds() => (Stopwatch.GetTimestamp() * 1000L) / Stopwatch.Frequency;
}