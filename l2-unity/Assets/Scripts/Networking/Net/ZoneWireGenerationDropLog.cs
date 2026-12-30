using System.Collections.Generic;

/// <summary>Throttled drops for CL-4b wire-generation gates (#2758).</summary>
public static class ZoneWireGenerationDropLog
{
    static readonly Dictionary<long, int> Counts = new Dictionary<long, int>();

    public static void MaybeLog(
        string packetName,
        int objectId,
        uint wireGeneration,
        ZoneWireGenerationGate.Relation relation)
    {
        if (string.IsNullOrEmpty(packetName))
            packetName = "packet";
        long key = Key(packetName, objectId, wireGeneration, relation);
        Counts.TryGetValue(key, out int count);
        Counts[key] = count + 1;
        if (count > 1)
            return;

        string message = "[WireGen] drop " + packetName + " objectId=" + objectId + " wireGen=" + wireGeneration
            + " relation=" + relation;
        if (count == 1)
            message += " (repeated; counted only)";
        FineageLog.Error(FineageLogCategory.Net, message);
    }

    static long Key(string packet, int objectId, uint wireGeneration, ZoneWireGenerationGate.Relation relation)
    {
        unchecked
        {
            ulong tail = (ulong)(uint)relation ^ ((ulong)wireGeneration << 8);
            for (int i = 0; i < packet.Length; i++)
                tail = tail * 31 + packet[i];
            return ((long)objectId << 32) | (long)(tail & 0xffffffff);
        }
    }
}