using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Stopwatch = System.Diagnostics.Stopwatch;
using System.Threading;
using Fineage.Net.Contract;
using UnityEngine;

/// <summary>
/// Socket-thread → main-thread apply pump (B3 budget / audit #3 / #9).
/// Preserve and coalesce share one FIFO apply order so causal per-entity packets are not reordered.
/// Coalesce lane merges/replaces per policy between preserve barriers; only discardable packets drop oldest.
/// </summary>
public sealed class NetMainThreadPump
{
    /// <summary>Max zone packet applies per frame excluding uncapped preserve traffic.</summary>
    public const int MaxNormalActionsPerFrame = 96;

    /// <summary>Soft cap on pending discardable applies; excess drops oldest discardable only.</summary>
    public const int MaxPendingDiscardable = 512;

    /// <summary>Preserve depth at or above this logs an error (no drop) so overload is visible.</summary>
    public const int PreserveHighWaterThreshold = 2048;

    /// <summary>Legacy name from the pre-policy pump.</summary>
    public const int MaxPendingNormal = MaxPendingDiscardable;

    const int DepthWarnThreshold = 256;
    const double DepthLogCooldownSeconds = 5d;

    static readonly Stopwatch Clock = Stopwatch.StartNew();

    readonly ConcurrentQueue<ApplyOrderItem> _applyOrder = new ConcurrentQueue<ApplyOrderItem>();
    readonly ConcurrentQueue<NetQueuedWork> _discardable = new ConcurrentQueue<NetQueuedWork>();

    readonly ConcurrentDictionary<long, CoalesceSlot> _coalescePending = new ConcurrentDictionary<long, CoalesceSlot>();
    readonly ConcurrentDictionary<ushort, long> _droppedByOpcode = new ConcurrentDictionary<ushort, long>();
    readonly ConcurrentDictionary<ushort, long> _coalescedByOpcode = new ConcurrentDictionary<ushort, long>();
    readonly ConcurrentQueue<string> _deferredWarnings = new ConcurrentQueue<string>();
    readonly ConcurrentQueue<string> _deferredErrors = new ConcurrentQueue<string>();

    readonly object _coalesceSync = new object();
    readonly List<ulong> _barrierEntityScratch = new List<ulong>(8);
    readonly Dictionary<ulong, long> _entityBarrierEpoch = new Dictionary<ulong, long>();
    readonly Dictionary<ulong, long> _entityDespawnBarrierEpoch = new Dictionary<ulong, long>();
    readonly Dictionary<ulong, CoalesceSlot> _movementTailByEntity = new Dictionary<ulong, CoalesceSlot>();

    /// <summary>Global preserve barrier for entity-less packets and opcode-specific global lanes.</summary>
    long _globalBarrierEpoch;

    /// <summary>Invalidates coalesced applies only after entity despawn or session reset (not every preserve packet).</summary>
    long _globalDespawnBarrierEpoch;

    /// <summary>Main-thread only: one coalesce item deferred when the frame budget is exhausted (never re-queued to _applyOrder).</summary>
    ApplyOrderItem _deferredApplyItem;
    bool _hasDeferredApplyItem;

    int _preserveQueued;
    long _preserveHighWater;
    double _nextDepthLogTime;
    double _nextDropLogTime;
    double _nextPreserveHighWaterLogTime;

    public int PreserveCount => Volatile.Read(ref _preserveQueued);
    public int DiscardableCount => _discardable.Count;
    public int CoalesceSlotCount => _coalescePending.Count;
    public int Depth => PreserveCount + DiscardableCount + CoalesceSlotCount;
    public long PreserveHighWater => Interlocked.Read(ref _preserveHighWater);

    public long DroppedDiscardable => SumCounts(_droppedByOpcode);
    public long CoalescedReplacements => SumCounts(_coalescedByOpcode);

    /// <summary>Legacy name used by diagnostics.</summary>
    public long DroppedNormal => DroppedDiscardable;

    public long GetDroppedCount(ushort opcode) =>
        _droppedByOpcode.TryGetValue(opcode, out long n) ? n : 0;

    public long GetCoalescedCount(ushort opcode) =>
        _coalescedByOpcode.TryGetValue(opcode, out long n) ? n : 0;

    public void Post(Action action, ushort opcode, object coalesceBody = null, ZoneApplyPacket mergeAnchor = null)
    {
        if (action == null)
            return;

        var work = new NetQueuedWork(action, opcode, coalesceBody, mergeAnchor);
        using (NetReceiveProfiling.Queue.Auto())
        {
            switch (NetPacketApplyPolicy.GetDisposition(opcode))
            {
                case NetPacketApplyPolicy.Disposition.Preserve:
                    EnqueuePreserve(work);
                    break;
                case NetPacketApplyPolicy.Disposition.Coalesce:
                    EnqueueCoalesce(work);
                    break;
                default:
                    EnqueueDiscardable(work);
                    break;
            }
        }
    }

    /// <summary>Preserve-tier enqueue (compat shim for critical call sites).</summary>
    public void PostCritical(Action action, ushort opcode = 0) => Post(action, opcode);

    public void Post(Action action) => Post(action, 0);

    public void DrainFrame()
    {
        using (NetReceiveProfiling.Drain.Auto())
        {
            long budgetEndTicks = BudgetEndTicks();
            int applyBudget = MaxNormalActionsPerFrame;
            DrainApplyOrder(ref applyBudget, budgetEndTicks);
            DrainQueue(_discardable, applyBudget, budgetEndTicks);
            FlushDeferredLogs();
            MaybeWarnDepth();
        }
    }

    static long BudgetEndTicks() =>
        Clock.ElapsedTicks
        + (long)(NetApplyBudget.MaxNormalApplyMillisecondsPerFrame * Stopwatch.Frequency / 1000.0);

    static bool HasTimeRemaining(long budgetEndTicks) => Clock.ElapsedTicks < budgetEndTicks;

    void EnqueuePreserve(NetQueuedWork work)
    {
        lock (_coalesceSync)
        {
            BumpBarrierForPreserve(work);
        }
        _applyOrder.Enqueue(ApplyOrderItem.Preserve(work));
        TrackPreserveQueued(Interlocked.Increment(ref _preserveQueued));
    }

    public void ResetDespawnBarriers()
    {
        lock (_coalesceSync)
        {
            _entityDespawnBarrierEpoch.Clear();
            _globalDespawnBarrierEpoch++;
        }
    }

    /// <summary>Drops pending apply work and returns leased RX payloads to the pool (session teardown).</summary>
    public void ReleaseAllPendingPayloads()
    {
        while (_discardable.TryDequeue(out NetQueuedWork discardable))
            ReleaseQueuedEnvelope(discardable);

        while (_applyOrder.TryDequeue(out ApplyOrderItem item))
        {
            if (item.Kind == ApplyOrderKind.Preserve)
            {
                Interlocked.Decrement(ref _preserveQueued);
                ReleaseQueuedEnvelope(item.PreserveWork);
            }
            else
                ReleaseSlotPayload(item.CoalesceSlot);
        }

        lock (_coalesceSync)
        {
            foreach (KeyValuePair<long, CoalesceSlot> kv in _coalescePending)
                ReleaseSlotPayload(kv.Value);
            _coalescePending.Clear();
            _movementTailByEntity.Clear();
        }

        if (_hasDeferredApplyItem)
        {
            if (_deferredApplyItem.Kind == ApplyOrderKind.Preserve)
                ReleaseQueuedEnvelope(_deferredApplyItem.PreserveWork);
            else
                ReleaseSlotPayload(_deferredApplyItem.CoalesceSlot);
            _hasDeferredApplyItem = false;
        }
    }

    /// <summary>
    /// #1824: drop coalesced/deferred applies keyed to <paramref name="entityValue"/> after a rejected EntitySpawn
    /// so a failed refresh does not mutate the entity later.
    /// </summary>
    public void InvalidateEntityPendingCoalesce(ulong entityValue)
    {
        if (entityValue == 0)
            return;

        lock (_coalesceSync)
        {
            _entityDespawnBarrierEpoch.TryGetValue(entityValue, out long priorDespawn);
            _entityDespawnBarrierEpoch[entityValue] = priorDespawn + 1;

            var keysToRemove = new List<long>();
            foreach (KeyValuePair<long, CoalesceSlot> kv in _coalescePending)
            {
                if (!NetPacketApplyPolicy.TryUnpackCoalesceKey(kv.Key, out _, out ulong entityId))
                    continue;
                if (entityId == entityValue)
                    keysToRemove.Add(kv.Key);
            }

            for (int i = 0; i < keysToRemove.Count; i++)
            {
                long key = keysToRemove[i];
                if (_coalescePending.TryRemove(key, out CoalesceSlot slot))
                {
                    ReleaseSlotPayload(slot);
                    if (NetPacketApplyPolicy.TryUnpackCoalesceKey(key, out ushort opcode, out ulong entityId)
                        && NetPacketApplyPolicy.IsMovementGroupOpcode(opcode)
                        && entityId != 0
                        && _movementTailByEntity.TryGetValue(entityId, out CoalesceSlot tail)
                        && ReferenceEquals(tail, slot))
                    {
                        _movementTailByEntity.Remove(entityId);
                    }
                }
            }
        }
    }

    void BumpBarrierForPreserve(NetQueuedWork work)
    {
        _barrierEntityScratch.Clear();
        NetPacketApplyPolicy.CollectBarrierEntityIds(work.Opcode, work.CoalesceBody, _barrierEntityScratch);
        if (_barrierEntityScratch.Count == 0)
        {
            _globalBarrierEpoch++;
            return;
        }

        for (int i = 0; i < _barrierEntityScratch.Count; i++)
        {
            ulong entityId = _barrierEntityScratch[i];
            _entityBarrierEpoch.TryGetValue(entityId, out long prior);
            _entityBarrierEpoch[entityId] = prior + 1;
        }
    }

    void BumpDespawnBarrierIfEntityDespawn(NetQueuedWork work)
    {
        if (work.Opcode != NetOpcode.EntityDespawn)
            return;
        lock (_coalesceSync)
            BumpDespawnBarrierForPreserve(work);
    }

    void BumpDespawnBarrierForPreserve(NetQueuedWork work)
    {
        _barrierEntityScratch.Clear();
        NetPacketApplyPolicy.CollectBarrierEntityIds(work.Opcode, work.CoalesceBody, _barrierEntityScratch);
        if (_barrierEntityScratch.Count == 0)
        {
            _globalDespawnBarrierEpoch++;
            return;
        }

        for (int i = 0; i < _barrierEntityScratch.Count; i++)
        {
            ulong entityId = _barrierEntityScratch[i];
            _entityDespawnBarrierEpoch.TryGetValue(entityId, out long prior);
            _entityDespawnBarrierEpoch[entityId] = prior + 1;
        }
    }

    void EnqueueCoalesce(NetQueuedWork work)
    {
        long key = NetPacketApplyPolicy.GetCoalesceKey(work.Opcode, work.CoalesceBody);
        if (key == 0 || work.MergeAnchor == null)
        {
            EnqueuePreserve(work);
            return;
        }

        lock (_coalesceSync)
        {
            if (work.Opcode == NetOpcode.PositionCorrection)
                BumpBarrierForPreserve(work);

            BarrierSnapshot barrierAtPost = ReadBarrierSnapshotForKey(key);
            NetPacketApplyPolicy.TryUnpackCoalesceKey(key, out ushort opcode, out ulong entityId);
            bool movementGroup = NetPacketApplyPolicy.IsMovementGroupOpcode(opcode);

            if (_coalescePending.TryGetValue(key, out CoalesceSlot prior)
                && prior.MatchesBarrier(barrierAtPost)
                && (!movementGroup || IsMovementTail(entityId, prior)))
            {
                RecordCoalesced(work.Opcode);
                if (prior.Opcode != work.Opcode)
                    RecordCoalesced(prior.Opcode);

                NetPacketApplyPolicy.CoalesceStrategy strategy = NetPacketApplyPolicy.GetCoalesceStrategy(work.Opcode);
                if (strategy == NetPacketApplyPolicy.CoalesceStrategy.LatestWins)
                {
                    TryMergeLatestWinsMoveState(prior, work, opcode);

                    ReleaseSupersededCoalesceAnchor(prior.Anchor, work.MergeAnchor);
                    prior.Apply = work.Apply;
                    prior.Opcode = work.Opcode;
                    prior.Anchor = work.MergeAnchor;
                }
                else
                {
                    NetRxPayloadAccess.ReleasePayload(work.MergeAnchor?.Envelope);
                    prior.Anchor.Body = NetPacketApplyPolicy.MergeCoalesceBodies(
                        work.Opcode,
                        prior.Anchor.Body,
                        work.CoalesceBody);
                    prior.CoalescedBodies++;
                }
                return;
            }

            BarrierSnapshot despawnAtPost = ReadDespawnBarrierSnapshotForKey(key);
            var slot = new CoalesceSlot(
                key,
                barrierAtPost.GlobalEpoch,
                barrierAtPost.EntityEpoch,
                despawnAtPost.GlobalEpoch,
                despawnAtPost.EntityEpoch,
                work);
            _coalescePending[key] = slot;
            if (movementGroup && entityId != 0)
                _movementTailByEntity[entityId] = slot;
            _applyOrder.Enqueue(ApplyOrderItem.Coalesce(slot));
        }
    }

    static void TryMergeLatestWinsMoveState(CoalesceSlot prior, NetQueuedWork work, ushort opcode)
    {
        if (opcode != NetOpcode.MoveState || work.MergeAnchor == null)
            return;
        if (prior.Anchor?.Body is not MoveStateMsg priorMove || work.CoalesceBody is not MoveStateMsg incomingMove)
            return;
        if (priorMove.EntityGeneration != incomingMove.EntityGeneration)
            return;
        // In-place wire stop (origin == dest) or separate StopMove opcode — do not stretch chase origin.
        if (MovementWireStop.IsInPlaceMoveState(incomingMove) || MovementWireStop.IsInPlaceMoveState(priorMove))
            return;

        incomingMove.OriginX = priorMove.OriginX;
        incomingMove.OriginY = priorMove.OriginY;
        incomingMove.OriginZ = priorMove.OriginZ;
        work.MergeAnchor.Body = incomingMove;
    }

    bool IsMovementTail(ulong entityId, CoalesceSlot prior) =>
        _movementTailByEntity.TryGetValue(entityId, out CoalesceSlot tail) && ReferenceEquals(tail, prior);

    BarrierSnapshot ReadBarrierSnapshotForKey(long key)
    {
        long globalEpoch = _globalBarrierEpoch;
        if (!NetPacketApplyPolicy.TryUnpackCoalesceKey(key, out ushort opcode, out ulong entityId))
            return new BarrierSnapshot(globalEpoch, 0);

        if (NetPacketApplyPolicy.UsesGlobalBarrierEpoch(opcode) || entityId == 0)
            return new BarrierSnapshot(globalEpoch, 0);

        long entityEpoch = _entityBarrierEpoch.TryGetValue(entityId, out long epoch) ? epoch : 0;
        return new BarrierSnapshot(globalEpoch, entityEpoch);
    }

    BarrierSnapshot ReadDespawnBarrierSnapshotForKey(long key)
    {
        long globalEpoch = _globalDespawnBarrierEpoch;
        if (!NetPacketApplyPolicy.TryUnpackCoalesceKey(key, out ushort opcode, out ulong entityId))
            return new BarrierSnapshot(globalEpoch, 0);

        if (NetPacketApplyPolicy.UsesGlobalBarrierEpoch(opcode) || entityId == 0)
            return new BarrierSnapshot(globalEpoch, 0);

        long entityEpoch = _entityDespawnBarrierEpoch.TryGetValue(entityId, out long epoch) ? epoch : 0;
        return new BarrierSnapshot(globalEpoch, entityEpoch);
    }

    void EnqueueDiscardable(NetQueuedWork work)
    {
        int dropped = 0;
        ushort droppedOpcode = 0;
        while (_discardable.Count >= MaxPendingDiscardable && _discardable.TryDequeue(out NetQueuedWork removed))
        {
            dropped++;
            droppedOpcode = removed.Opcode;
            ReleaseQueuedEnvelope(removed);
            RecordDrop(removed.Opcode);
        }

        if (dropped > 0)
            MaybeWarnDrops(dropped, droppedOpcode);

        _discardable.Enqueue(work);
    }

    void DrainApplyOrder(ref int applyBudget, long budgetEndTicks)
    {
        if (_hasDeferredApplyItem)
        {
            ApplyOrderItem deferred = _deferredApplyItem;
            _hasDeferredApplyItem = false;
            if (!TryProcessApplyOrderItem(deferred, ref applyBudget, budgetEndTicks))
                return;
        }

        while (_applyOrder.TryDequeue(out ApplyOrderItem item))
        {
            if (!TryProcessApplyOrderItem(item, ref applyBudget, budgetEndTicks))
                return;
        }
    }

    bool TryProcessApplyOrderItem(ApplyOrderItem item, ref int applyBudget, long budgetEndTicks)
    {
        if (item.Kind == ApplyOrderKind.Preserve)
        {
            BumpDespawnBarrierIfEntityDespawn(item.PreserveWork);
            RunWork(item.PreserveWork);
            Interlocked.Decrement(ref _preserveQueued);
            return true;
        }

        bool preserveAhead = Volatile.Read(ref _preserveQueued) > 0;
        if (!preserveAhead && (applyBudget <= 0 || !HasTimeRemaining(budgetEndTicks)))
        {
            _deferredApplyItem = item;
            _hasDeferredApplyItem = true;
            return false;
        }

        if (!preserveAhead)
            applyBudget--;

        ApplyCoalesceSlot(item.CoalesceSlot);
        return true;
    }

    void ApplyCoalesceSlot(CoalesceSlot slot)
    {
        if (slot == null)
            return;

        NetQueuedWork work;
        lock (_coalesceSync)
        {
            if (_coalescePending.TryGetValue(slot.Key, out CoalesceSlot pending) && ReferenceEquals(pending, slot))
            {
                _coalescePending.TryRemove(slot.Key, out _);
                if (NetPacketApplyPolicy.TryUnpackCoalesceKey(slot.Key, out ushort opcode, out ulong entityId)
                    && NetPacketApplyPolicy.IsMovementGroupOpcode(opcode)
                    && entityId != 0
                    && _movementTailByEntity.TryGetValue(entityId, out CoalesceSlot tail)
                    && ReferenceEquals(tail, slot))
                {
                    _movementTailByEntity.Remove(entityId);
                }
            }

            if (!slot.MatchesDespawnBarrier(ReadDespawnBarrierSnapshotForKey(slot.Key)))
            {
                ReleaseSlotPayload(slot);
                return;
            }

            work = new NetQueuedWork(slot.Apply, slot.Opcode, slot.Anchor?.Body, slot.Anchor);
        }

        RunWork(work);
    }

    void TrackPreserveQueued(int depth)
    {
        long observed = depth;
        long prior;
        do
        {
            prior = Interlocked.Read(ref _preserveHighWater);
            if (observed <= prior)
                break;
        }
        while (Interlocked.CompareExchange(ref _preserveHighWater, observed, prior) != prior);

        if (depth < PreserveHighWaterThreshold)
            return;

        double now = Clock.Elapsed.TotalSeconds;
        if (now < _nextPreserveHighWaterLogTime)
            return;

        _nextPreserveHighWaterLogTime = now + DepthLogCooldownSeconds;
        _deferredErrors.Enqueue(
            $"[Net] preserve queue high-water {depth} (threshold {PreserveHighWaterThreshold}, peak {_preserveHighWater}); "
            + "packets are not dropped — main-thread apply is behind.");
    }

    static void DrainQueue(ConcurrentQueue<NetQueuedWork> queue, int maxActions, long budgetEndTicks)
    {
        int remaining = maxActions;
        while (remaining > 0 && HasTimeRemaining(budgetEndTicks) && queue.TryDequeue(out NetQueuedWork work))
        {
            remaining--;
            RunWork(work);
        }
    }

    static void RunWork(NetQueuedWork work)
    {
        try
        {
            using (NetReceiveProfiling.Apply.Auto())
                work.Apply();
        }
        catch (Exception ex)
        {
            // The ONE isolation boundary of packet applies: a handler that throws costs that packet only, never the pump
            // (the next work item runs, the frame drains on). Name the packet so the failing handler is findable.
            UnityEngine.Debug.LogError("[NetPump] packet apply threw, pump continues: opcode=" + work.Opcode +
                " (" + NetPacketTrace.OpName(work.Opcode) + ")");
            UnityEngine.Debug.LogException(ex);
        }
    }

    void RecordDrop(ushort opcode) =>
        _droppedByOpcode.AddOrUpdate(opcode, 1, (_, prev) => prev + 1);

    void RecordCoalesced(ushort opcode) =>
        _coalescedByOpcode.AddOrUpdate(opcode, 1, (_, prev) => prev + 1);

    void MaybeWarnDepth()
    {
        int depth = Depth;
        if (depth < DepthWarnThreshold)
            return;

        double now = Clock.Elapsed.TotalSeconds;
        if (now < _nextDepthLogTime)
            return;

        _nextDepthLogTime = now + DepthLogCooldownSeconds;
        UnityEngine.Debug.LogWarning(
            $"[Net] main-thread packet queue depth {depth} (preserve {PreserveCount}, coalesce {CoalesceSlotCount}, discardable {DiscardableCount}); "
            + $"apply budget {MaxNormalActionsPerFrame}/frame or {NetApplyBudget.MaxNormalApplyMillisecondsPerFrame:0.##} ms, "
            + $"discardable soft-cap {MaxPendingDiscardable}.");
    }

    void MaybeWarnDrops(int justDropped, ushort opcode)
    {
        double now = Clock.Elapsed.TotalSeconds;
        if (now < _nextDropLogTime)
            return;

        _nextDropLogTime = now + DepthLogCooldownSeconds;
        _deferredWarnings.Enqueue(
            $"[Net] discardable apply backpressure: dropped {justDropped} oldest (opcode {NetPacketApplyPolicy.OpcodeLabel(opcode)}); "
            + $"total dropped {DroppedDiscardable}; soft-cap {MaxPendingDiscardable}.");
    }

    void FlushDeferredLogs()
    {
        while (_deferredWarnings.TryDequeue(out string warn))
            UnityEngine.Debug.LogWarning(warn);
        while (_deferredErrors.TryDequeue(out string error))
            UnityEngine.Debug.LogError(error);
    }

    static long SumCounts(ConcurrentDictionary<ushort, long> map)
    {
        long sum = 0;
        foreach (KeyValuePair<ushort, long> kv in map)
            sum += kv.Value;
        return sum;
    }

    static void ReleaseQueuedEnvelope(NetQueuedWork work) =>
        NetRxPayloadAccess.ReleasePayload(work.MergeAnchor?.Envelope);

    static void ReleaseSlotPayload(CoalesceSlot slot) =>
        NetRxPayloadAccess.ReleasePayload(slot?.Anchor?.Envelope);

    static void ReleaseSupersededCoalesceAnchor(ZoneApplyPacket prior, ZoneApplyPacket incoming)
    {
        if (prior == null || ReferenceEquals(prior, incoming))
            return;
        NetRxPayloadAccess.ReleasePayload(prior.Envelope);
    }

    enum ApplyOrderKind
    {
        Preserve,
        Coalesce,
    }

    readonly struct ApplyOrderItem
    {
        internal readonly ApplyOrderKind Kind;
        internal readonly NetQueuedWork PreserveWork;
        internal readonly CoalesceSlot CoalesceSlot;

        ApplyOrderItem(ApplyOrderKind kind, NetQueuedWork preserveWork, CoalesceSlot coalesceSlot)
        {
            Kind = kind;
            PreserveWork = preserveWork;
            CoalesceSlot = coalesceSlot;
        }

        public static ApplyOrderItem Preserve(NetQueuedWork work) =>
            new ApplyOrderItem(ApplyOrderKind.Preserve, work, null);

        public static ApplyOrderItem Coalesce(CoalesceSlot slot) =>
            new ApplyOrderItem(ApplyOrderKind.Coalesce, default, slot);
    }

    readonly struct BarrierSnapshot
    {
        public readonly long GlobalEpoch;
        public readonly long EntityEpoch;

        public BarrierSnapshot(long globalEpoch, long entityEpoch)
        {
            GlobalEpoch = globalEpoch;
            EntityEpoch = entityEpoch;
        }
    }

    sealed class CoalesceSlot
    {
        public readonly long Key;
        public readonly long GlobalBarrierEpoch;
        public readonly long EntityBarrierEpoch;
        public readonly long GlobalDespawnBarrierEpoch;
        public readonly long EntityDespawnBarrierEpoch;
        public Action Apply;
        public ushort Opcode;
        public ZoneApplyPacket Anchor;
        public int CoalescedBodies;

        public CoalesceSlot(
            long key,
            long globalBarrierEpoch,
            long entityBarrierEpoch,
            long globalDespawnBarrierEpoch,
            long entityDespawnBarrierEpoch,
            NetQueuedWork work)
        {
            Key = key;
            GlobalBarrierEpoch = globalBarrierEpoch;
            EntityBarrierEpoch = entityBarrierEpoch;
            GlobalDespawnBarrierEpoch = globalDespawnBarrierEpoch;
            EntityDespawnBarrierEpoch = entityDespawnBarrierEpoch;
            Apply = work.Apply;
            Opcode = work.Opcode;
            Anchor = work.MergeAnchor;
        }

        public bool MatchesBarrier(BarrierSnapshot snapshot) =>
            GlobalBarrierEpoch == snapshot.GlobalEpoch && EntityBarrierEpoch == snapshot.EntityEpoch;

        public bool MatchesDespawnBarrier(BarrierSnapshot snapshot) =>
            GlobalDespawnBarrierEpoch == snapshot.GlobalEpoch && EntityDespawnBarrierEpoch == snapshot.EntityEpoch;
    }

    internal readonly struct NetQueuedWork
    {
        internal readonly Action Apply;
        internal readonly ushort Opcode;
        internal readonly object CoalesceBody;
        internal readonly ZoneApplyPacket MergeAnchor;

        public NetQueuedWork(Action apply, ushort opcode, object coalesceBody = null, ZoneApplyPacket mergeAnchor = null)
        {
            Apply = apply;
            Opcode = opcode;
            CoalesceBody = coalesceBody;
            MergeAnchor = mergeAnchor;
        }
    }
}