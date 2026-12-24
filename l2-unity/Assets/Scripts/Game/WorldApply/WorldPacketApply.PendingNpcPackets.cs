using System;
using System.Collections.Generic;

public sealed partial class WorldPacketApply
{
    readonly Dictionary<int, List<Action>> _pendingNpcPackets = new Dictionary<int, List<Action>>();

    bool DeferUntilNpcSpawned(int objectId, Action replay)
    {
        if (GameWorld == null || replay == null)
            return false;

        if (GameWorld.GetEntityNoLockSync(objectId) != null || !GameWorld.IsNpcSpawnPending(objectId))
            return false;

        if (!_pendingNpcPackets.TryGetValue(objectId, out List<Action> list))
            _pendingNpcPackets[objectId] = list = new List<Action>();
        list.Add(replay);
        return true;
    }

    /// <summary>Networking paths that cannot reference this assembly's defer helpers use this entry.</summary>
    public bool TryDeferNpcStateUntilSpawned(int objectId, Action replay) =>
        DeferUntilNpcSpawned(objectId, replay);

    void ReplayPendingNpcPackets(int objectId)
    {
        if (!_pendingNpcPackets.Remove(objectId, out List<Action> list))
            return;

        foreach (Action replay in list)
            replay();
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
            () => ApplyNpcStatusUpdateNow(objectId, copy, hpIsSkillCost));
    }

    void ApplyNpcStatusUpdateNow(
        int objectId,
        List<StatusUpdate.Attribute> attributes,
        bool hpIsSkillCost)
    {
        if (GameWorld != null)
            GameWorld.StatusUpdate(objectId, attributes, hpIsSkillCost);
    }
}