using System;
using System.Collections.Generic;

public sealed partial class WorldPacketApply
{
    readonly Dictionary<int, List<Action<WorldPacketApply>>> _pendingNpcPackets =
        new Dictionary<int, List<Action<WorldPacketApply>>>();

    bool DeferUntilNpcSpawned(int objectId, Action<WorldPacketApply> replay)
    {
        if (GameWorld == null || replay == null)
            return false;

        if (GameWorld.GetEntityNoLockSync(objectId) != null || !GameWorld.IsNpcSpawnPending(objectId))
            return false;

        if (!_pendingNpcPackets.TryGetValue(objectId, out List<Action<WorldPacketApply>> list))
            _pendingNpcPackets[objectId] = list = new List<Action<WorldPacketApply>>();
        list.Add(replay);
        return true;
    }

    void ReplayPendingNpcPackets(int objectId)
    {
        if (!_pendingNpcPackets.Remove(objectId, out List<Action<WorldPacketApply>> list))
            return;

        foreach (Action<WorldPacketApply> replay in list)
            replay(this);
    }

    public void ClearPendingNpcPackets(int objectId)
    {
        _pendingNpcPackets.Remove(objectId);
    }

    void ClearAllPendingNpcPackets()
    {
        _pendingNpcPackets.Clear();
    }

    public bool DeferNpcStatusUpdate(
        int objectId,
        List<StatusUpdate.Attribute> attributes,
        bool hpIsSkillCost)
    {
        if (attributes == null)
            return false;

        var copy = new List<StatusUpdate.Attribute>(attributes);
        return DeferUntilNpcSpawned(
            objectId,
            a => a.ApplyNpcStatusUpdateNow(objectId, copy, hpIsSkillCost));
    }

    void ApplyNpcStatusUpdateNow(
        int objectId,
        List<StatusUpdate.Attribute> attributes,
        bool hpIsSkillCost)
    {
        if (GameWorld != null)
            GameWorld.StatusUpdate(objectId, attributes, hpIsSkillCost);
    }

    public void ApplyChangeMoveType(ChangeMoveTypeNetMsg msg)
    {
        if (msg == null)
            return;

        int objectId = (int)msg.EntityValue;
        Entity entity = GetEntity(objectId);
        if (entity == null)
        {
            if (DeferUntilNpcSpawned(objectId, a => a.ApplyChangeMoveType(msg)))
                return;
            return;
        }

        MovementGaitApply.Apply(entity, msg.Running, msg.RunSpeed, msg.WalkSpeed);
    }
}