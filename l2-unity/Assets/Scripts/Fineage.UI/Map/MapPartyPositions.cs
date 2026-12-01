using System.Collections.Generic;
using UnityEngine;

/// <summary>Latest L2 world (X,Y) for party members on the map (from PartyMemberPosition).</summary>
public static class MapPartyPositions
{
    public readonly struct MemberPosition
    {
        public MemberPosition(int objectId, float l2X, float l2Y, float l2Z)
        {
            ObjectId = objectId;
            L2X = l2X;
            L2Y = l2Y;
            L2Z = l2Z;
        }

        public int ObjectId { get; }
        public float L2X { get; }
        public float L2Y { get; }
        public float L2Z { get; }
    }

    static readonly Dictionary<int, MemberPosition> _positions = new();

    public static IReadOnlyDictionary<int, MemberPosition> Positions => _positions;

    public static void Apply(int objectId, int l2X, int l2Y, int l2Z)
    {
        if (objectId <= 0)
            return;
        _positions[objectId] = new MemberPosition(objectId, l2X, l2Y, l2Z);
    }

    public static void Clear()
    {
        _positions.Clear();
    }

    /// <summary>Stable order for Party Loc cycling (Interlude <c>m_PartyLocIndex</c>).</summary>
    public static List<MemberPosition> SnapshotOrdered(int excludeObjectId = 0)
    {
        var list = new List<MemberPosition>(_positions.Count);
        foreach (KeyValuePair<int, MemberPosition> kv in _positions)
        {
            if (excludeObjectId > 0 && kv.Key == excludeObjectId)
                continue;
            list.Add(kv.Value);
        }

        list.Sort((a, b) => a.ObjectId.CompareTo(b.ObjectId));
        return list;
    }
}
