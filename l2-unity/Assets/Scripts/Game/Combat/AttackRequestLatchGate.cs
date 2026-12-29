/// <summary>
/// Correlates unforced <c>AttackRequest</c> with Mobius silent refusals (NeedsForce / party / clan / white /
/// own summon): the zone does not fan an <c>ActionFailed</c> frame today, so the latch is cleared when the shared
/// gate says the swing would be refused and forced auto-attack is not still active on that target.
/// Acceptance is tracked from inbound <c>Attack</c> / <c>AutoAttackStart</c> for the local hero.
/// </summary>
public static class AttackRequestLatchGate
{
    const int MaxPending = 16;

    readonly struct Pending
    {
        public readonly int TargetId;
        public readonly int Generation;
        public readonly bool Forced;

        public Pending(int targetId, int generation, bool forced)
        {
            TargetId = targetId;
            Generation = generation;
            Forced = forced;
        }
    }

    static readonly System.Collections.Generic.Queue<Pending> PendingQueue =
        new System.Collections.Generic.Queue<Pending>(MaxPending);

    static int _generation;
    static int _forcedStanceTargetId;
    static int _droppedOldestCount;

    public static int PendingCount => PendingQueue.Count;

    public static void Reset()
    {
        PendingQueue.Clear();
        _generation = 0;
        _forcedStanceTargetId = 0;
        _droppedOldestCount = 0;
    }

    /// <summary>Outbound <c>AttackRequest</c> (after the stalled-link gate passes).</summary>
    public static void OnRequested(int targetObjectId, bool forced)
    {
        _generation++;
        if (forced)
            _forcedStanceTargetId = targetObjectId;

        while (PendingQueue.Count >= MaxPending)
        {
            PendingQueue.Dequeue();
            _droppedOldestCount++;
        }

        PendingQueue.Enqueue(new Pending(targetObjectId, _generation, forced));

        if (!forced)
            TryClearLatchForSilentRefusal(targetObjectId);
    }

    /// <summary>Inbound swing from the zone for the local hero.</summary>
    public static void OnAttackAccepted(int attackerObjectId, int targetObjectId)
    {
        PlayerEntity local = DomainPacketServices.LocalPlayer;
        if (local == null || local.Identity == null || local.Identity.Id != attackerObjectId)
            return;

        ConsumePendingForTarget(targetObjectId);
        _forcedStanceTargetId = 0;
    }

    /// <summary>Inbound <c>AutoAttackStart</c> for the local hero.</summary>
    public static void OnAutoAttackStance(int entityObjectId)
    {
        PlayerEntity local = DomainPacketServices.LocalPlayer;
        if (local == null || local.Identity == null || local.Identity.Id != entityObjectId)
            return;

        _forcedStanceTargetId = 0;
        int targetId = local.TargetId;
        if (targetId > 0)
            ConsumePendingForTarget(targetId);
    }

    /// <summary>
    /// Test / future wire hook: Mobius <c>ActionFailed</c> carries no target — consume the oldest unanswered
    /// unforced pending attempt only.
    /// </summary>
    public static bool TryConsumeSilentRefusal()
    {
        if (_droppedOldestCount > 0)
        {
            _droppedOldestCount--;
            return false;
        }

        if (PendingQueue.Count == 0)
            return false;

        var buffer = new System.Collections.Generic.List<Pending>(PendingQueue.Count);
        while (PendingQueue.Count > 0)
            buffer.Add(PendingQueue.Dequeue());

        bool consumed = false;
        bool removedOne = false;
        for (int i = 0; i < buffer.Count; i++)
        {
            Pending p = buffer[i];
            if (!removedOne && !p.Forced && !ForcedAutoAttackActiveOn(p.TargetId))
            {
                ClearAttackLatchForTarget(p.TargetId);
                consumed = true;
                removedOne = true;
                continue;
            }

            PendingQueue.Enqueue(p);
        }

        if (PendingQueue.Count == 0)
            _droppedOldestCount = 0;

        return consumed;
    }

    static void TryClearLatchForSilentRefusal(int targetObjectId)
    {
        if (targetObjectId <= 0)
            return;

        PlayerEntity self = DomainPacketServices.LocalPlayer;
        if (self == null)
            return;

        Entity target = ResolveEntity(targetObjectId);
        if (!NeedsForce(self, target))
            return;

        if (ForcedAutoAttackActiveOn(targetObjectId))
            return;

        // Mobius queues non-forced swings during an active cast when NeedsForce is false.
        if (MagicSkillPresentation.IsLocalCastLocked && target != null && !NeedsForce(self, target))
            return;

        ClearAttackLatchForTarget(targetObjectId);
    }

    static void ConsumePendingForTarget(int targetObjectId)
    {
        if (PendingQueue.Count == 0)
            return;

        var rebuilt = new System.Collections.Generic.Queue<Pending>(PendingQueue.Count);
        bool removed = false;
        while (PendingQueue.Count > 0)
        {
            Pending p = PendingQueue.Dequeue();
            if (!removed && p.TargetId == targetObjectId)
            {
                removed = true;
                continue;
            }

            rebuilt.Enqueue(p);
        }

        while (rebuilt.Count > 0)
            PendingQueue.Enqueue(rebuilt.Dequeue());

        if (PendingQueue.Count == 0)
            _droppedOldestCount = 0;
    }

    static bool ForcedAutoAttackActiveOn(int targetObjectId)
    {
        PlayerEntity player = DomainPacketServices.LocalPlayer;
        if (player == null || targetObjectId <= 0)
            return false;

        if (player.TargetId != targetObjectId)
            return false;

        if (player.isAutoAttack)
            return true;

        return _forcedStanceTargetId == targetObjectId;
    }

    /// <summary>Mirror of Fineage-Backend <c>ZoneWorld.NeedsForce</c>.</summary>
    internal static bool NeedsForce(PlayerEntity attacker, Entity target)
    {
        if (attacker == null || target == null || ReferenceEquals(attacker, target))
            return false;

        if (TargetRelation.IsHostileTarget(attacker, target))
            return false;

        if (target is PlayerEntity || target is UserEntity)
            return true;

        if (target.Identity != null && target.Identity.SummonOwnerObjectId > 0 &&
            target.Identity.SummonOwnerObjectId == attacker.Identity.Id)
        {
            return true;
        }

        return target.Identity != null && target.Identity.Owned;
    }

    static Entity ResolveEntity(int objectId)
    {
        World world = LocatorApplyIncomingPacketServices.GameWorld;
        return world != null ? world.GetEntityNoLockSync(objectId) : null;
    }

    static void ClearAttackLatchForTarget(int targetObjectId)
    {
        TargetManager targets = ControllerPacketServices.Targets;
        if (targets == null || !targets.IsAttackTargetSet())
            return;

        if (targets.Target == null || targets.Target.Identity == null)
            return;

        if (targets.Target.Identity.Id != targetObjectId)
            return;

        targets.ClearAttackTarget();
    }
}