using System;
using System.Collections.Generic;
using Fineage.Net.Contract;

/// <summary>
/// Data-driven apply disposition per zone opcode. Consumers query the table — no scattered opcode if-chains.
/// </summary>
public static class NetPacketApplyPolicy
{
    public enum Disposition
    {
        /// <summary>Never dropped; FIFO preserve queue (entity lifecycle and state).</summary>
        Preserve = 0,
        /// <summary>Superseded pending work is merged or replaced per <see cref="CoalesceStrategy"/>.</summary>
        Coalesce = 1,
        /// <summary>May drop oldest entry when the discardable backlog exceeds the soft cap.</summary>
        Discardable = 2,
    }

    public enum CoalesceStrategy
    {
        /// <summary>Whole message is authoritative; keep the newest pending body.</summary>
        LatestWins = 0,
        /// <summary>Partial attribute rows (L2 StatusUpdate): union per attribute id, newest value wins per id.</summary>
        MergeAttributeMap = 1,
        /// <summary>Periodic party map positions with only changed members: union per object id.</summary>
        MergeKeyedRows = 2,
    }

    static readonly Disposition[] ByOpcode = new Disposition[ushort.MaxValue + 1];
    static readonly Func<object, long>[] CoalesceKeyByOpcode = new Func<object, long>[ushort.MaxValue + 1];
    static readonly CoalesceStrategy[] CoalesceStrategyByOpcode = new CoalesceStrategy[ushort.MaxValue + 1];
    static readonly Func<object, ulong>[] BarrierEntityByOpcode = new Func<object, ulong>[ushort.MaxValue + 1];
    static readonly Action<object, List<ulong>>[] BarrierCollectByOpcode = new Action<object, List<ulong>>[ushort.MaxValue + 1];

    static NetPacketApplyPolicy()
    {
        for (int i = 0; i < ByOpcode.Length; i++)
            ByOpcode[i] = Disposition.Preserve;

        RegisterCoalesceLatest(NetOpcode.MoveState, EntityKey<MoveStateMsg>(NetOpcode.MoveState, m => m.EntityValue));
        RegisterCoalesceLatest(NetOpcode.PositionCorrection, EntityKey<PositionCorrectionMsg>(NetOpcode.PositionCorrection, m => m.EntityValue));
        RegisterCoalesceMerge(NetOpcode.StatusUpdate, CoalesceStrategy.MergeAttributeMap, EntityKey<StatusUpdateNetMsg>(NetOpcode.StatusUpdate, m => m.EntityValue));
        RegisterCoalesceLatest(NetOpcode.ChangeMoveType, EntityKey<ChangeMoveTypeNetMsg>(NetOpcode.ChangeMoveType, m => m.EntityValue));
        RegisterCoalesceLatest(NetOpcode.PartyMemberUpdate, EntityKey<PartyMemberUpdateNetMsg>(NetOpcode.PartyMemberUpdate, m => (ulong)m.ObjectId));
        RegisterCoalesce(NetOpcode.PartyMemberPosition, CoalesceStrategy.MergeKeyedRows, PartyMemberPositionKey);

        RegisterBarrierEntity<MagicSkillCanceledNetMsg>(NetOpcode.MagicSkillCanceled, m => (ulong)(uint)m.ObjectId);
        RegisterBarrierEntity<TeleportToLocationNetMsg>(NetOpcode.TeleportToLocation, m => (ulong)(uint)m.ObjectId);

        RegisterBarrierCollect(NetOpcode.MagicSkillUse, CollectMagicSkillUseBarrierEntities);
        RegisterBarrierCollect(NetOpcode.MagicSkillLaunched, CollectMagicSkillLaunchedBarrierEntities);
        RegisterBarrierCollect(NetOpcode.AttackState, CollectAttackStateBarrierEntities);

        RegisterBarrierEntity<EntitySpawnMsg>(NetOpcode.EntitySpawn, m => m.EntityValue);
        RegisterBarrierEntity<EntityDespawnMsg>(NetOpcode.EntityDespawn, m => m.EntityValue);
        RegisterBarrierEntity<EntityDieMsg>(NetOpcode.EntityDie, m => m.EntityValue);
        RegisterBarrierEntity<AttackStanceNetMsg>(NetOpcode.AutoAttackStart, m => m.EntityValue);
        RegisterBarrierEntity<AttackStanceNetMsg>(NetOpcode.AutoAttackStop, m => m.EntityValue);
        RegisterBarrierEntity<ChangeWaitTypeNetMsg>(NetOpcode.ChangeWaitType, m => m.EntityValue);
        RegisterBarrierEntity<SocialActionNetMsg>(NetOpcode.SocialAction, m => m.EntityValue);
        RegisterBarrierEntity<ReviveNetMsg>(NetOpcode.Revive, m => (ulong)(uint)m.ObjectId);
        RegisterBarrierEntity<AbnormalStatusUpdateNetMsg>(NetOpcode.AbnormalStatusUpdate, m => (ulong)(uint)m.ObjectId);
        RegisterBarrierEntity<RelationChangedNetMsg>(NetOpcode.RelationChanged, m => (ulong)(uint)m.ObjectId);
        RegisterBarrierEntity<RideNetMsg>(NetOpcode.Ride, m => (ulong)(uint)m.ObjectId);
        RegisterBarrierEntity<UserInfoNetMsg>(NetOpcode.UserInfo, m => m.EntityValue);
        RegisterBarrierEntity<DropItemNetMsg>(NetOpcode.DropItem, m => m.EntityValue);
        RegisterBarrierEntity<GetItemNetMsg>(NetOpcode.GetItem, m => (ulong)(uint)m.PickerObjectId);
        RegisterBarrierCollect(NetOpcode.TargetSelected, CollectTargetSelectedBarrierEntities);
        RegisterBarrierCollect(NetOpcode.TargetUnselected, CollectTargetUnselectedBarrierEntities);
        RegisterBarrierEntity<SummonInfoNetMsg>(NetOpcode.SummonInfo, m => (ulong)(uint)m.ObjectId);
        RegisterBarrierEntity<SummonGoneNetMsg>(NetOpcode.SummonGone, m => (ulong)(uint)m.ObjectId);
        RegisterBarrierEntity<DoorStatusNetMsg>(NetOpcode.DoorStatus, m => (ulong)(uint)m.ObjectId);

        RegisterDiscardable(NetOpcode.PlaySound);
        RegisterCoalesceLatest(NetOpcode.SetupGauge, _ => 0L);
    }

    public static Disposition GetDisposition(ushort opcode) => ByOpcode[opcode];

    public static CoalesceStrategy GetCoalesceStrategy(ushort opcode) => CoalesceStrategyByOpcode[opcode];

    /// <summary>Non-zero when <see cref="GetDisposition"/> is <see cref="Disposition.Coalesce"/> and the body supports a key.</summary>
    public static long GetCoalesceKey(ushort opcode, object body)
    {
        if (body == null)
            return 0;
        Func<object, long> fn = CoalesceKeyByOpcode[opcode];
        return fn == null ? 0 : fn(body);
    }

    /// <summary>Entity id for per-entity preserve barriers; 0 = global barrier only.</summary>
    public static ulong GetBarrierEntityId(ushort opcode, object body)
    {
        if (body == null)
            return 0;

        var scratch = new List<ulong>(4);
        CollectBarrierEntityIds(opcode, body, scratch);
        return scratch.Count > 0 ? scratch[0] : 0;
    }

    /// <summary>All entity ids that must receive a per-entity preserve barrier for this packet.</summary>
    public static void CollectBarrierEntityIds(ushort opcode, object body, List<ulong> into)
    {
        if (body == null || into == null)
            return;

        Action<object, List<ulong>> collect = BarrierCollectByOpcode[opcode];
        if (collect != null)
        {
            collect(body, into);
            return;
        }

        long coalesceKey = GetCoalesceKey(opcode, body);
        if (coalesceKey != 0)
        {
            into.Add((ulong)(uint)coalesceKey);
            return;
        }

        Func<object, ulong> fn = BarrierEntityByOpcode[opcode];
        if (fn == null)
            return;

        ulong entityId = fn(body);
        if (entityId != 0)
            into.Add(entityId);
    }

    public static bool TryUnpackCoalesceKey(long key, out ushort opcode, out ulong entityId)
    {
        if (key == 0)
        {
            opcode = 0;
            entityId = 0;
            return false;
        }

        opcode = (ushort)(key >> 32);
        entityId = (ulong)(uint)key;
        return true;
    }

    public static bool UsesGlobalBarrierEpoch(ushort opcode) => opcode == NetOpcode.PartyMemberPosition;

    /// <summary>Movement opcodes that share causal ordering within an entity and must not coalesce across intervening siblings.</summary>
    public static bool IsMovementGroupOpcode(ushort opcode) =>
        opcode == NetOpcode.MoveState
        || opcode == NetOpcode.PositionCorrection
        || opcode == NetOpcode.ChangeMoveType;

    public static object MergeCoalesceBodies(ushort opcode, object accumulated, object incoming) =>
        NetPacketCoalesceMerge.Merge(opcode, accumulated, incoming);

    public static string OpcodeLabel(ushort opcode) => $"0x{opcode:X4}";

    static void RegisterCoalesce(ushort opcode, CoalesceStrategy strategy, Func<object, long> keyFromBody)
    {
        ByOpcode[opcode] = Disposition.Coalesce;
        CoalesceStrategyByOpcode[opcode] = strategy;
        CoalesceKeyByOpcode[opcode] = keyFromBody;
    }

    static void RegisterCoalesceLatest<T>(ushort opcode, Func<T, long> keyFromBody) =>
        RegisterCoalesceMerge(opcode, CoalesceStrategy.LatestWins, keyFromBody);

    static void RegisterCoalesceMerge<T>(ushort opcode, CoalesceStrategy strategy, Func<T, long> keyFromBody) =>
        RegisterCoalesce(opcode, strategy, body => body is T typed ? keyFromBody(typed) : 0);

    static void RegisterDiscardable(ushort opcode) => ByOpcode[opcode] = Disposition.Discardable;

    static void RegisterBarrierEntity<T>(ushort opcode, Func<T, ulong> fromBody) where T : class =>
        BarrierEntityByOpcode[opcode] = body => body is T typed ? fromBody(typed) : 0;

    static void RegisterBarrierCollect(ushort opcode, Action<object, List<ulong>> collect) =>
        BarrierCollectByOpcode[opcode] = collect;

    static void AddUniqueBarrierEntity(List<ulong> into, ulong entityId)
    {
        if (entityId == 0)
            return;

        for (int i = 0; i < into.Count; i++)
        {
            if (into[i] == entityId)
                return;
        }

        into.Add(entityId);
    }

    static void CollectAttackStateBarrierEntities(object body, List<ulong> into)
    {
        if (body is not AttackStateMsg msg)
            return;

        AddUniqueBarrierEntity(into, msg.AttackerValue);
        AddUniqueBarrierEntity(into, msg.TargetValue);
        AttackHitNet[] extra = msg.ExtraHits;
        if (extra == null)
            return;
        for (int i = 0; i < extra.Length; i++)
        {
            AttackHitNet hit = extra[i];
            if (hit != null && hit.TargetObjectId > 0)
                AddUniqueBarrierEntity(into, (ulong)(uint)hit.TargetObjectId);
        }
    }

    static void CollectMagicSkillUseBarrierEntities(object body, List<ulong> into)
    {
        if (body is not MagicSkillUseNetMsg msg)
            return;

        AddUniqueBarrierEntity(into, (ulong)(uint)msg.CasterObjectId);
        AddUniqueBarrierEntity(into, (ulong)(uint)msg.TargetObjectId);
    }

    static void CollectMagicSkillLaunchedBarrierEntities(object body, List<ulong> into)
    {
        if (body is not MagicSkillLaunchedNetMsg msg)
            return;

        AddUniqueBarrierEntity(into, (ulong)(uint)msg.CasterObjectId);
        int[] targets = msg.TargetObjectIds;
        if (targets != null)
        {
            for (int i = 0; i < targets.Length; i++)
                AddUniqueBarrierEntity(into, (ulong)(uint)targets[i]);
        }

        SkillHitNet[] hits = msg.Hits;
        if (hits == null)
            return;

        for (int i = 0; i < hits.Length; i++)
            AddUniqueBarrierEntity(into, (ulong)(uint)hits[i].TargetObjectId);
    }

    static void CollectTargetSelectedBarrierEntities(object body, List<ulong> into)
    {
        if (body is not TargetSelectedNetMsg msg)
            return;

        AddUniqueBarrierEntity(into, (ulong)(uint)msg.TargetObjectId);
        if (msg.SelectorObjectId != 0)
            AddUniqueBarrierEntity(into, (ulong)(uint)msg.SelectorObjectId);
    }

    static void CollectTargetUnselectedBarrierEntities(object body, List<ulong> into)
    {
        if (body is not TargetUnselectedNetMsg msg)
            return;

        AddUniqueBarrierEntity(into, (ulong)(uint)msg.TargetObjectId);
        if (msg.SelectorObjectId != 0)
            AddUniqueBarrierEntity(into, (ulong)(uint)msg.SelectorObjectId);
    }

    static Func<T, long> EntityKey<T>(ushort opcode, Func<T, ulong> entityValue) where T : class =>
        m => PackCoalesceKey(opcode, entityValue(m));

    static long PartyMemberPositionKey(object body)
    {
        if (body is not PartyMemberPositionNetMsg)
            return 0;
        return PackCoalesceKey(NetOpcode.PartyMemberPosition, 0UL);
    }

    static long PackCoalesceKey(ushort opcode, ulong entityValue) =>
        ((long)opcode << 32) | (long)(uint)entityValue;
}