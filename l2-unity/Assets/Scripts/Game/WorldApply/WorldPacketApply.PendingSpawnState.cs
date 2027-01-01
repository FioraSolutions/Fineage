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
    /// Main-thread packet ingress for NpcInfo: mark expected spawn and overlay presence vitals once per wire apply (before budget-deferred <see cref="UpdateNpc"/>).
    /// </summary>
    public void OnNpcInfoWireApplied(NpcInfoDto npcInfo)
    {
        if (npcInfo?.Identity == null)
            return;

        int id = npcInfo.Identity.Id;
        if (GameWorld != null && GameWorld.GetEntityNoLockSync(id) != null)
            return;

        // A new NpcInfo snapshot restarts bounded client spawn retries for this objectId.
        _spawnAttempts.Remove(id);
        _npcAsyncRetryQueued.Remove(id);

        if (!_expectedSpawns.Contains(id))
            NoteExpectedSpawn(id);
        MergePendingPresenceFromNpc(npcInfo);
        PromoteOrphanCastBuffer(id);
    }

    /// <summary>
    /// Main-thread packet ingress for CharInfo (same ordering contract as <see cref="OnNpcInfoWireApplied"/>).
    /// </summary>
    public void OnCharInfoWireApplied(CharInfoDto info)
    {
        if (info?.Identity == null)
            return;

        int id = info.Identity.Id;
        if (GameWorld != null && GameWorld.GetEntityNoLockSync(id) != null)
            return;

        if (!_expectedSpawns.Contains(id))
            NoteExpectedSpawn(id);
        MergePendingPresenceFromChar(info);
        PromoteOrphanCastBuffer(id);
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
        ClearAllOrphanCastTracks();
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
            + " with no entity and no expected spawn — not deferred; entity wait still applies (up to "
            + (int)World.EntityWaitTimeout.TotalMilliseconds
            + " ms).");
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
        int curHp = info.CurHpAuthoritative ? (int)info.Status.GetHp() : -1;
        int curMp = info.CurHpAuthoritative ? (int)info.Status.GetMp() : -1;
        state.MergePresenceVitals(
            info.Stats.MaxHp,
            curHp,
            info.Stats.MaxMp,
            curMp);
    }

    /// <summary>
    /// Single flush entry: called from <see cref="World.RegisterNpc"/> / RegisterUser / RegisterPlayer.
    /// </summary>
    public void OnEntityRegistered(int objectId)
    {
        ZoneWireEntityRegistry.NoteLocalInstanceBound(objectId);

        World world = GameWorld;
        if (world == null || objectId <= 0)
            return;

        Entity entity = world.GetEntityNoLockSync(objectId);
        if (entity == null)
            return;

        _expectedSpawns.Remove(objectId);

        if (_pendingSpawnCombat.Remove(objectId, out PendingSpawnEntityCombatState combat) && !combat.IsEmpty)
            ApplyPendingCombatToEntity(entity, objectId, combat, suppressCombatPresentation: true);

        world.RefreshLocalPlayerStatusUiAfterDeferredSpawnFlush(entity);

        AbnormalStatusUpdateApplyIncomingPacketServices.FlushPendingPeerAbnormals(objectId);
        FlushPendingCastPackets(objectId, entity);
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