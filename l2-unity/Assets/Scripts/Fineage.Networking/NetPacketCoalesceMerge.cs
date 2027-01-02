using System.Collections.Generic;
using Fineage.Net.Contract;

/// <summary>Shared merge helpers for coalesced zone packets (partial L2 attribute rows, etc.).</summary>
public static class NetPacketCoalesceMerge
{
    public static object Merge(ushort opcode, object accumulated, object incoming)
    {
        if (incoming == null)
            return accumulated;
        if (accumulated == null)
            return incoming;

        return opcode switch
        {
            NetOpcode.MoveState => MergeMoveState((MoveStateMsg)accumulated, (MoveStateMsg)incoming),
            NetOpcode.StatusUpdate => MergeStatusUpdate((StatusUpdateNetMsg)accumulated, (StatusUpdateNetMsg)incoming),
            NetOpcode.PartyMemberPosition => MergePartyMemberPosition(
                (PartyMemberPositionNetMsg)accumulated,
                (PartyMemberPositionNetMsg)incoming),
            _ => incoming,
        };
    }

    /// <summary>
    /// Coalesced chase ticks: first packet's origin, last packet's destination (refs #3179).
    /// Clones <paramref name="last"/> so future <see cref="MoveStateMsg"/> fields cannot be dropped silently.
    /// </summary>
    public static MoveStateMsg MergeMoveState(MoveStateMsg first, MoveStateMsg last)
    {
        if (last == null)
            return CloneMoveState(first);
        if (first == null)
            return CloneMoveState(last);
        if (first.EntityGeneration != last.EntityGeneration)
            return CloneMoveState(last);

        MoveStateMsg merged = CloneMoveState(last);
        merged.OriginX = first.OriginX;
        merged.OriginY = first.OriginY;
        merged.OriginZ = first.OriginZ;
        return merged;
    }

    internal static MoveStateMsg CloneMoveState(MoveStateMsg src)
    {
        if (src == null)
            return null;
        return new MoveStateMsg
        {
            EntityValue = src.EntityValue,
            EntityGeneration = src.EntityGeneration,
            OriginX = src.OriginX,
            OriginY = src.OriginY,
            OriginZ = src.OriginZ,
            DestX = src.DestX,
            DestY = src.DestY,
            DestZ = src.DestZ,
            Running = src.Running,
        };
    }

    public static StatusUpdateNetMsg MergeStatusUpdate(StatusUpdateNetMsg prior, StatusUpdateNetMsg incoming)
    {
        var map = new Dictionary<int, int>(prior.AttributeIds.Length + incoming.AttributeIds.Length);
        MergeAttributes(map, prior.AttributeIds, prior.Values);
        MergeAttributes(map, incoming.AttributeIds, incoming.Values);

        var ids = new int[map.Count];
        var vals = new int[map.Count];
        int i = 0;
        foreach (KeyValuePair<int, int> row in map)
        {
            ids[i] = row.Key;
            vals[i] = row.Value;
            i++;
        }

        return new StatusUpdateNetMsg
        {
            EntityValue = incoming.EntityValue,
            EntityGeneration = incoming.EntityGeneration,
            AttributeIds = ids,
            Values = vals,
            // The flag describes the HP value that survived the merge, not the frame: follow whichever packet wrote
            // CUR_HP last (incoming wins), and keep the prior flag only when the incoming frame carried no HP at all.
            HpIsSkillCost = HasCurHp(incoming.AttributeIds) ? incoming.HpIsSkillCost
                : HasCurHp(prior.AttributeIds) && prior.HpIsSkillCost,
        };
    }

    static bool HasCurHp(int[] attributeIds)
    {
        if (attributeIds == null)
            return false;
        for (int i = 0; i < attributeIds.Length; i++)
        {
            if (attributeIds[i] == (int)StatusUpdate.AttributeType.CUR_HP)
                return true;
        }
        return false;
    }

    public static PartyMemberPositionNetMsg MergePartyMemberPosition(
        PartyMemberPositionNetMsg prior,
        PartyMemberPositionNetMsg incoming)
    {
        var byId = new Dictionary<int, PartyMemberPositionEntryNet>();
        if (prior.Members != null)
        {
            foreach (PartyMemberPositionEntryNet row in prior.Members)
                byId[row.ObjectId] = row;
        }

        if (incoming.Members != null)
        {
            foreach (PartyMemberPositionEntryNet row in incoming.Members)
                byId[row.ObjectId] = row;
        }

        var merged = new PartyMemberPositionEntryNet[byId.Count];
        int i = 0;
        foreach (PartyMemberPositionEntryNet row in byId.Values)
            merged[i++] = row;

        return new PartyMemberPositionNetMsg { Members = merged };
    }

    static void MergeAttributes(Dictionary<int, int> map, int[] attributeIds, int[] values)
    {
        if (attributeIds == null || values == null)
            return;

        int count = System.Math.Min(attributeIds.Length, values.Length);
        for (int i = 0; i < count; i++)
            map[attributeIds[i]] = values[i];
    }
}