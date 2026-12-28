using System.Collections.Generic;
using UnityEngine;

public sealed partial class WorldPacketApply
{
    readonly HashSet<int> _expectedSpawns = new HashSet<int>();
    readonly Dictionary<int, PendingSpawnEntityCombatState> _pendingSpawnCombat = new Dictionary<int, PendingSpawnEntityCombatState>();

    static double _nextLateStatusWarnTime;

    public void NoteExpectedSpawn(int objectId)
    {
        if (objectId <= 0)
            return;
        _expectedSpawns.Add(objectId);
    }

    /// <summary>
    /// Marks an absent entity as spawn-expected and overlays NpcInfo presence vitals into pending combat state.
    /// Skipped for budget/spawn retries (<paramref name="budgetRetry"/>) so stale packet rows do not clobber newer StatusUpdate rows.
    /// </summary>
    void ApplyDeferredSpawnPresenceFromNpc(NpcInfoDto npcInfo, bool budgetRetry)
    {
        if (budgetRetry || npcInfo?.Identity == null || GameWorld == null)
            return;

        int id = npcInfo.Identity.Id;
        if (GameWorld.GetEntityNoLockSync(id) != null)
            return;

        if (!_expectedSpawns.Contains(id))
            NoteExpectedSpawn(id);
        MergePendingPresenceFromNpc(npcInfo);
    }

    void ApplyDeferredSpawnPresenceFromChar(CharInfoDto info, bool budgetRetry)
    {
        if (budgetRetry || info?.Identity == null || GameWorld == null)
            return;

        int id = info.Identity.Id;
        if (GameWorld.GetEntityNoLockSync(id) != null)
            return;

        if (!_expectedSpawns.Contains(id))
            NoteExpectedSpawn(id);
        MergePendingPresenceFromChar(info);
    }

    public bool IsExpectedSpawn(int objectId) => objectId > 0 && _expectedSpawns.Contains(objectId);

    public void ClearExpectedSpawnState(int objectId)
    {
        if (objectId <= 0)
            return;
        _expectedSpawns.Remove(objectId);
        _pendingSpawnCombat.Remove(objectId);
        ApplyServices.Status?.ClearPeerPending(objectId);
    }

    public void ClearAllExpectedSpawnState()
    {
        _expectedSpawns.Clear();
        _pendingSpawnCombat.Clear();
    }

    public bool TryDeferStatusUntilSpawned(
        int objectId,
        List<StatusUpdate.Attribute> attributes,
        bool hpIsSkillCost)
    {
        if (objectId <= 0)
            return false;

        World world = GameWorld;
        if (world != null && world.GetEntityNoLockSync(objectId) != null)
            return false;

        if (!ShouldDeferUntilSpawned(objectId))
        {
            MaybeWarnLateStatusUpdate(objectId);
            return false;
        }

        PendingSpawnEntityCombatState state = GetOrCreatePendingCombat(objectId);
        state.MergeAttributes(ToPendingRows(attributes), hpIsSkillCost);
        return true;
    }

    bool ShouldDeferUntilSpawned(int objectId) =>
        _expectedSpawns.Contains(objectId) || (GameWorld != null && GameWorld.IsNpcSpawnPending(objectId));

    static void MaybeWarnLateStatusUpdate(int objectId)
    {
        double now = Time.unscaledTimeAsDouble;
        if (now < _nextLateStatusWarnTime)
            return;
        _nextLateStatusWarnTime = now + 2d;
        Debug.LogWarning(
            "[World] StatusUpdate for objectId="
            + objectId
            + " with no entity and no expected spawn — dropped.");
    }

    PendingSpawnEntityCombatState GetOrCreatePendingCombat(int objectId)
    {
        if (!_pendingSpawnCombat.TryGetValue(objectId, out PendingSpawnEntityCombatState state))
            _pendingSpawnCombat[objectId] = state = new PendingSpawnEntityCombatState();
        return state;
    }

    public void MergePendingPresenceFromNpc(NpcInfoDto npcInfo)
    {
        if (npcInfo?.Identity == null || npcInfo.Stats == null || npcInfo.Status == null)
            return;

        int id = npcInfo.Identity.Id;
        if (!_pendingSpawnCombat.ContainsKey(id) && !_expectedSpawns.Contains(id))
            return;

        PendingSpawnEntityCombatState state = GetOrCreatePendingCombat(id);
        int maxHp = npcInfo.Stats.MaxHp;
        int curHp = (int)npcInfo.Status.GetHp();
        int maxMp = npcInfo.Stats.MaxMp;
        int curMp = (int)npcInfo.Status.GetMp();
        state.MergePresenceVitals(maxHp, curHp, maxMp, curMp);
    }

    public void MergePendingPresenceFromChar(CharInfoDto info)
    {
        if (info?.Identity == null || info.Stats == null || info.Status == null)
            return;

        int id = info.Identity.Id;
        if (!_pendingSpawnCombat.ContainsKey(id) && !_expectedSpawns.Contains(id))
            return;

        PendingSpawnEntityCombatState state = GetOrCreatePendingCombat(id);
        state.MergePresenceVitals(
            info.Stats.MaxHp,
            (int)info.Status.GetHp(),
            info.Stats.MaxMp,
            (int)info.Status.GetMp());
    }

    /// <summary>
    /// Single flush entry: called from <see cref="World.RegisterNpc"/> / RegisterUser / RegisterPlayer.
    /// </summary>
    public void OnEntityRegistered(int objectId)
    {
        World world = GameWorld;
        if (world == null || objectId <= 0)
            return;

        Entity entity = world.GetEntityNoLockSync(objectId);
        if (entity == null)
            return;

        _expectedSpawns.Remove(objectId);

        if (_pendingSpawnCombat.Remove(objectId, out PendingSpawnEntityCombatState combat) && !combat.IsEmpty)
            ApplyPendingCombatToEntity(entity, objectId, combat, suppressCombatPresentation: true);

        AbnormalStatusUpdateApplyIncomingPacketServices.FlushPendingPeerAbnormals(objectId);
        ReplayPendingNpcPackets(objectId);
    }

    void ApplyPendingCombatToEntity(
        Entity entity,
        int objectId,
        PendingSpawnEntityCombatState combat,
        bool suppressCombatPresentation)
    {
        World world = GameWorld;
        WorldCombat combatSystem = world != null ? world.WorldCombatForApply : null;
        if (combatSystem == null)
            return;

        var ordered = new List<KeyValuePair<int, int>>();
        combat.BuildApplyOrder(ordered);
        if (ordered.Count == 0)
            return;

        var attributes = new List<StatusUpdate.Attribute>(ordered.Count);
        for (int i = 0; i < ordered.Count; i++)
        {
            KeyValuePair<int, int> row = ordered[i];
            attributes.Add(new StatusUpdate.Attribute(row.Key, row.Value));
        }

        combatSystem.StatusUpdate(entity, attributes, objectId, combat.HpIsSkillCost, suppressCombatPresentation);
    }

    static IReadOnlyList<PendingSpawnAttributeRow> ToPendingRows(List<StatusUpdate.Attribute> attributes)
    {
        if (attributes == null || attributes.Count == 0)
            return System.Array.Empty<PendingSpawnAttributeRow>();

        var rows = new List<PendingSpawnAttributeRow>(attributes.Count);
        for (int i = 0; i < attributes.Count; i++)
        {
            StatusUpdate.Attribute row = attributes[i];
            rows.Add(new PendingSpawnAttributeRow(row.id, row.value));
        }
        return rows;
    }
}