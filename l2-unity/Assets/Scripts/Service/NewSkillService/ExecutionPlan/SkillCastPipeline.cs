using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Production wiring for <see cref="SkillCastCoordinator"/> / <see cref="SkillDamageGate"/> (PR 3). Starts a session when a
/// cast plan is runnable, routes <c>MagicSkillLaunched</c> rows and animation release through the gate, and ends the session
/// with the skill run.
/// </summary>
public sealed class SkillCastPipeline
{
    readonly SkillCastCoordinator _coordinator;
    readonly Dictionary<int, SkillCastLiveContext> _liveByCaster = new Dictionary<int, SkillCastLiveContext>();
    // Keyed by the full cast id (caster + generation): generations count per caster, so a bare generation collides
    // between casters.
    readonly Dictionary<SkillCastId, SkillCastLiveContext> _liveByGeneration = new Dictionary<SkillCastId, SkillCastLiveContext>();
    readonly HashSet<int> _canceledCasters = new HashSet<int>();

    internal bool SuppressHooks { get; set; }

    /// <summary>EditMode-only sink when <see cref="CombatPacketServices.Hits"/> is not bound.</summary>
    internal static Action<Entity, int, Hit[], SkillDeliveryPlan> TestDeliverSink;

    public SkillCastPipeline(ISkillCastResourceRegistry resources)
    {
        _coordinator = new SkillCastCoordinator(
            resources,
            (id, plan) => new SkillDamageGate(id, plan, OnGateDeliver));
    }

    /// <summary>
    /// Validates an incoming <c>MagicSkillUse</c> and opens its cast lease + animation hold once at packet entry
    /// (<see cref="MagicSkillPresentation.OpenCast"/>). <see cref="SkillCastResourceRegistry.Acquire"/> at plan time adopts
    /// this hold instead of opening a second one.
    /// </summary>
    public void PrepareIncomingCast(MagicSkillUseDto magic)
    {
        if (magic == null || !MagicSkillPresentation.OpensCast(magic))
            return;

        EntityHandle.RequireObjectId(magic.AttackerObjId, "MagicSkillUse");
        IAnimationManager animations = AnimationPacketServices.Animations;
        if (animations == null)
            throw new InvalidOperationException(
                "[SkillCastPipeline] MagicSkillUse of objectId=" + magic.AttackerObjId +
                " with no animation manager (AnimationPacketServices.Animations)");
        if (!animations.TryGetEntityHandle(magic.AttackerObjId, out EntityHandle _))
            throw new InvalidOperationException(
                "[SkillCastPipeline] MagicSkillUse of objectId=" + magic.AttackerObjId +
                " has no registered pawn (IAnimationManager.RegisterController)");

        MagicSkillPresentation.OpenCast(magic);
    }

    /// <summary>Starts the cast session. Returns the cast generation the skill run must report its end with, 0 when no session started.</summary>
    public ulong OnCastPlanned(Entity entity, MagicSkillUseDto magic, SkillExecutionPlan plan)
    {
        if (SuppressHooks || entity == null || magic == null || plan == null)
            return 0;
        if (!MagicSkillPresentation.OpensCast(magic))
            return 0;
        if (entity.Identity == null)
            return 0;

        int casterId = entity.Identity.Id;
        SkillCastId castId = _coordinator.NewCastId(casterId);
        SkillCastEndLedger.BindPipelineCast(casterId, castId.Generation, magic.SkillId);
        SkillCastEndLedger.NoteNewCast(casterId);
        SkillActorProfile actor = CaptureActor(entity, plan);
        SkillCastSnapshot snapshot = SkillCastSnapshot.Capture(
            castId,
            magic,
            actor,
            () => SkillCastTargetCapture.FromMagic(magic, casterId));
        SkillTimelinePlan timeline = SkillTimelinePlanResolver.Build(snapshot, plan);

        SkillCastProductionFacing facing = new SkillCastProductionFacing(magic);
        AnimationCombo castCombo = SkillExecutionPlanResolver.CastComboOf(magic);
        var visual = new SkillCastProductionVisualDirector(magic, castCombo, plan);
        SkillCastSession session = _coordinator.StartCast(snapshot, timeline, facing, visual, magic);

        var live = new SkillCastLiveContext(session, magic, plan, Environment.TickCount);
        live.PawnWasRegistered = IsPawnRegistered(casterId);

        // A newer cast replaces the caster's current one. The previous cast is detached, not dropped: its session was
        // superseded by StartCast (lease/hold released, drivers ended, damage gate kept), and it stays bound by its own
        // cast id so hit rows still in flight are delivered to it without touching the newer cast (#2870).
        if (_liveByCaster.TryGetValue(casterId, out SkillCastLiveContext previous) && previous != null && previous != live)
        {
            _liveByCaster.Remove(casterId);
            previous.Detached = true;
            if (previous.Delivered && previous.RunEnded)
                EndLive(previous, SkillCastEndReason.Completed);
        }

        _canceledCasters.Remove(casterId);
        _liveByCaster[casterId] = live;
        _liveByGeneration[castId] = live;

        if (!timeline.Delivery.UsesAnimationContact)
            ScheduleServerImpactWall(live, timeline);
        return castId.Generation;
    }

    /// <summary>
    /// The skill run of cast <paramref name="castGeneration"/> of this caster ended. Looked up by cast id: an old run that
    /// exits late after a newer cast started finds its own (possibly detached) context or nothing, never the newer cast.
    /// </summary>
    public void OnCastRunEnded(int casterObjectId, ulong castGeneration, int skillId, SkillRunEnd end)
    {
        if (casterObjectId <= 0 || castGeneration == 0)
            return;
        if (!_liveByGeneration.TryGetValue(new SkillCastId(casterObjectId, castGeneration), out SkillCastLiveContext live) ||
            live == null || live.Closed)
            return;
        if (live.Magic != null && skillId > 0 && live.Magic.SkillId != skillId)
            return;
        HandleRunEnded(live, end);
    }

    /// <summary>EditMode entry without a generation: the caster's current cast, only if it is of <paramref name="skillId"/>.</summary>
    public void OnCastRunEnded(int casterObjectId, int skillId, SkillRunEnd end)
    {
        if (!_liveByCaster.TryGetValue(casterObjectId, out SkillCastLiveContext live) || live == null)
            return;
        if (live.Magic == null || live.Magic.SkillId != skillId)
            return;
        HandleRunEnded(live, end);
    }

    void HandleRunEnded(SkillCastLiveContext live, SkillRunEnd end)
    {
        SkillCastSession session = live.Session;
        if (session == null)
            return;

        live.RunEnded = true;
        switch (end)
        {
            case SkillRunEnd.Moved:
                if (!session.Ended)
                {
                    if (session.Timeline.Delivery.UsesAnimationContact)
                        session.NotifyReleased(Environment.TickCount);
                    session.Preempt();
                }
                // The run released its animation hold at its exit: socials are allowed from here, before delivery too.
                ReleaseAfterMoved(live);
                break;
            case SkillRunEnd.Preempted:
                if (!session.Ended)
                    session.Preempt();
                if (live.Delivered)
                    EndLive(live, SkillCastEndReason.Completed);
                else if (!live.RowsReceived)
                    ArmNoRowsCloseDeadline(live);
                break;
            case SkillRunEnd.Cancelled:
                EndLive(live, SkillCastEndReason.Cancelled);
                break;
            case SkillRunEnd.Dead:
                EndLive(live, SkillCastEndReason.CasterDied);
                break;
            case SkillRunEnd.Broken:
                EndLive(live, SkillCastEndReason.Cancelled);
                break;
            default:
                CloseAfterRunEnded(live);
                break;
        }
    }

    /// <summary>The run of this cast never started (or cannot report its end): no run end will arrive (#2870).</summary>
    public void NoteCastRunUnavailable(int casterObjectId, ulong castGeneration)
    {
        if (casterObjectId <= 0 || castGeneration == 0)
            return;
        if (!_liveByGeneration.TryGetValue(new SkillCastId(casterObjectId, castGeneration), out SkillCastLiveContext live) ||
            live == null || live.Closed)
            return;
        live.RunEnded = true;
        CloseAfterRunEnded(live);
    }

    /// <summary>
    /// The run of this cast is over (completed, or it never started). Delivery already happened: close. No hit rows were
    /// received at all (a buff, a cast without hits): nothing is owed to this cast, close now as Completed and release the
    /// lease/hold; rows that arrive later find no context and go through the ApplySkillHitRows fallback. Rows received but
    /// the impact still pending: release the lease, the hold and the presentation drivers now, and keep ONLY the damage
    /// gate open (context stays bound by cast id) until that delivery or its timeout (#2870 review).
    /// </summary>
    void CloseAfterRunEnded(SkillCastLiveContext live)
    {
        if (live == null || live.Closed || !live.RunEnded)
            return;
        live.RunCompleted = true;
        if (live.Delivered)
        {
            EndLive(live, SkillCastEndReason.Completed);
            return;
        }

        if (!live.RowsReceived)
        {
            if (ShouldDeferVisualTeardownUntilParts(live))
            {
                ReleaseAfterRunEndedDeferringVisual(live);
                return;
            }

            if (IsInstantHitlessCast(live))
            {
                ArmInstantVisualLifetime(live);
                live.Session?.ReleaseResourcesOnly();
                return;
            }

            EndLive(live, SkillCastEndReason.Completed);
            return;
        }

        if (ShouldDeferVisualTeardownUntilParts(live))
        {
            ReleaseAfterRunEndedDeferringVisual(live);
            return;
        }

        if (live.Session != null && !live.Session.Ended)
            live.Session.ReleasePresentationKeepingDelivery();
    }

    static bool IsInstantHitlessCast(SkillCastLiveContext live)
    {
        SkillTimelinePlan timeline = live?.Timeline;
        if (timeline == null)
            return false;
        SkillDeliveryPlan delivery = timeline.Delivery;
        return delivery.Shape == SkillDeliveryShape.Instant &&
            !delivery.UsesProjectile &&
            !delivery.UsesAnimationContact;
    }

    static bool ShouldDeferVisualTeardownUntilParts(SkillCastLiveContext live)
    {
        SkillTimelinePlan timeline = live?.Timeline;
        if (timeline == null)
            return false;
        SkillDeliveryPlan delivery = timeline.Delivery;
        if (delivery.UsesProjectile || delivery.UsesAnimationContact)
            return true;
        return delivery.Shape == SkillDeliveryShape.ServerImpact ||
            delivery.Shape == SkillDeliveryShape.Projectile;
    }

    void ReleaseAfterRunEndedDeferringVisual(SkillCastLiveContext live)
    {
        if (live == null || live.Closed)
            return;
        ArmNoRowsCloseDeadline(live);
        live.Session?.ReleaseResourcesOnly();
        if (live.Session != null && !live.Session.AnimationDetached)
        {
            live.Session.Preempt();
        }

        live.ReleasePresentationPending = true;
        SkillTimelinePlan timeline = live.Timeline;
        if (timeline != null)
        {
            SkillDeliveryPlan delivery = timeline.Delivery;
            if (!delivery.UsesProjectile && !delivery.UsesAnimationContact &&
                live.Session != null && live.Session.HasReleased)
                live.LocalReleased = true;
        }
        TryFlushPendingMovedPresentation(live);
    }

    void ArmInstantVisualLifetime(SkillCastLiveContext live)
    {
        if (live == null || live.VisualKeepAliveUntilMs > 0)
            return;
        live.VisualKeepAliveUntilMs = unchecked(live.StartedAtMs + SkillExecutionPlanResolver.DefaultPresentationHoldMs);
    }

    /// <summary>
    /// Run ended as <see cref="SkillRunEnd.Moved"/>: release presentation when hits are still pending, but do not use
    /// <see cref="CloseAfterRunEnded"/> (that would EndLive when no rows arrived yet and break late-row delivery).
    /// </summary>
    void ReleaseAfterMoved(SkillCastLiveContext live)
    {
        if (live == null || live.Closed)
            return;
        if (live.Delivered)
        {
            EndLive(live, SkillCastEndReason.Completed);
            return;
        }

        ArmNoRowsCloseDeadline(live);

        SkillCastSession session = live.Session;
        if (session == null || session.Ended)
            return;

        live.ReleasePresentationPending = true;
        if (!live.LocalReleased && !session.HasReleased)
            return;

        TryFlushPendingMovedPresentation(live);
    }

    /// <summary>
    /// Local presentation release signal (SFX timer or animation shot). Does not call
    /// <see cref="SkillCastSession.NotifyReleased"/> — that opens the damage gate.
    /// </summary>
    public void NotifyLocalCastReleased(int casterObjectId, ulong castGeneration)
    {
        if (casterObjectId <= 0 || castGeneration == 0)
            return;
        if (!_liveByGeneration.TryGetValue(new SkillCastId(casterObjectId, castGeneration), out SkillCastLiveContext live) ||
            live == null || live.Closed)
            return;
        live.LocalReleased = true;
        TryFlushPendingMovedPresentation(live);
    }

    public void NotifyLocalProjectileLaunched(int casterObjectId, ulong castGeneration)
    {
        if (casterObjectId <= 0 || castGeneration == 0)
            return;
        if (!_liveByGeneration.TryGetValue(new SkillCastId(casterObjectId, castGeneration), out SkillCastLiveContext live) ||
            live == null || live.Closed)
            return;
        live.LocalProjectileLaunched = true;
        TryFlushPendingMovedPresentation(live);
    }

    void TryFlushPendingMovedPresentation(SkillCastLiveContext live)
    {
        if (live == null || live.Closed || !live.ReleasePresentationPending)
            return;
        SkillCastSession session = live.Session;
        if (session == null || session.Ended || live.Delivered)
            return;
        if (live.VisualKeepAliveUntilMs > 0 && unchecked(Environment.TickCount - live.VisualKeepAliveUntilMs) < 0)
            return;
        if (!live.LocalReleased && !session.HasReleased)
            return;
        if (session.Timeline.Delivery.UsesProjectile && !live.LocalProjectileLaunched)
            return;
        live.ReleasePresentationPending = false;
        session.ReleasePresentationKeepingDelivery();
        if (live.RunCompleted && !live.Delivered && !live.RowsReceived)
            EndLive(live, SkillCastEndReason.Completed);
    }

    bool TryEndInstantVisualLifetime(SkillCastLiveContext live, int nowMs)
    {
        if (live == null || live.Closed || live.VisualKeepAliveUntilMs <= 0)
            return false;
        if (unchecked(nowMs - live.VisualKeepAliveUntilMs) < 0)
            return false;
        live.VisualKeepAliveUntilMs = 0;
        if (live.Session != null && !live.Session.Ended)
            live.Session.ReleasePresentationKeepingDelivery();
        EndLive(live, SkillCastEndReason.Completed);
        return true;
    }

    void ArmNoRowsCloseDeadline(SkillCastLiveContext live)
    {
        if (live == null || live.RowsReceived || live.Delivered || live.HasNoRowsCloseDeadline)
            return;
        SkillTimelinePlan timeline = live.Timeline;
        if (timeline == null)
            return;
        live.HasNoRowsCloseDeadline = true;
        live.NoRowsCloseDeadlineMs = live.StartedAtMs + timeline.Release.ImpactGateMs + timeline.Timeout.RowsAfterImpactMs;
    }

    public void OnSkillHitRows(Entity attacker, int skillId, int skillLevel, Hit[] rows)
    {
        if (attacker == null || attacker.Identity == null || rows == null || rows.Length == 0)
            return;

        int casterId = attacker.Identity.Id;
        if (_canceledCasters.Contains(casterId))
            return;
        SkillCastLiveContext live = ResolveRowsContext(casterId, skillId);
        if (live == null)
        {
            CombatPacketServices.Hits?.ApplySkillHitRows(attacker, skillId, skillLevel, rows);
            return;
        }

        live.RowsReceived = true;
        live.PendingRows = rows;
        live.CachedCaster = attacker;
        TryServerImpactAtRowArrival(live);
        live.Session.NotifyRows(Environment.TickCount);
    }

    public bool TryNotifyAnimationRelease(Entity attacker, int atMs)
    {
        if (attacker == null || attacker.Identity == null)
            return false;
        if (!_liveByCaster.TryGetValue(attacker.Identity.Id, out SkillCastLiveContext live) || live == null)
            return false;

        live.CachedCaster = attacker;
        live.LocalReleased = true;
        live.Session.NotifyReleased(atMs);
        TryFlushPendingMovedPresentation(live);
        return live.Session.Timeline.Delivery.UsesAnimationContact;
    }

    /// <summary>
    /// A skill projectile landed. <paramref name="castGeneration"/> is the pipeline cast the projectile was launched for
    /// (stamped on it at launch), so when casts A and B of one caster are both in flight and B's projectile lands first,
    /// B's impact delivers B and A's stays pending until A's own projectile lands (#2870 review). Generation 0 = the
    /// projectile carries no cast (launched outside a pipeline cast): only when exactly one impact-gated cast of this
    /// caster is undelivered is the impact unambiguous and routed to it.
    /// </summary>
    public void NotifyProjectileImpact(int casterObjectId, ulong castGeneration, int atMs)
    {
        SkillCastLiveContext live = ResolveProjectileContext(casterObjectId, castGeneration);
        if (live == null || live.Session.Ended)
            return;
        live.Session.NotifyImpact(atMs);
    }

    /// <summary>EditMode entry for a caster with a single projectile cast in flight.</summary>
    public void NotifyProjectileImpact(int casterObjectId, int atMs) =>
        NotifyProjectileImpact(casterObjectId, 0UL, atMs);

    public void CancelCast(int casterObjectId, string reason) =>
        CancelCast(casterObjectId, SkillCastEndLedger.ReasonFromText(reason), reason);

    /// <summary>Unified pipeline end of the caster's live cast with an explicit reason. First end wins (idempotent).</summary>
    public void CancelCast(int casterObjectId, SkillCastEndReason endReason, string reason)
    {
        if (endReason == SkillCastEndReason.CasterDied || endReason == SkillCastEndReason.Despawned)
        {
            Entity caster = EntityActionSkill.ResolveEntity(casterObjectId);
            SkillCastCasterVisualCleanup.EndDetachedCastPresentationForCaster(
                casterObjectId,
                caster != null ? caster.transform : null);
        }

        List<SkillCastLiveContext> detached = DetachedContextsOf(casterObjectId);
        if (!_liveByCaster.TryGetValue(casterObjectId, out SkillCastLiveContext live) || live == null)
        {
            foreach (SkillCastLiveContext old in detached)
                CancelContext(old, endReason);
            // No live session (cast without phases, or already ended): still end this caster's audio by (reason, hasReleased).
            if (endReason != SkillCastEndReason.Completed)
                SkillCastSound.EndCastWithReason(casterObjectId, endReason, reason);
            return;
        }
        FailSafeFlushIfAuthorized(live);
        EndLive(live, endReason);
        foreach (SkillCastLiveContext old in detached)
            CancelContext(old, endReason);
        _canceledCasters.Add(casterObjectId);
        if (CombatTrace.Enabled)
            CombatTrace.Write("skill.pipeline.cancel", "caster=" + casterObjectId + " reason=" + reason);
    }

    public void TickTimeouts(int nowMs)
    {
        if (_liveByGeneration.Count == 0)
            return;

        // Collect first: a gate timeout can deliver or close a cast, which unbinds it from _liveByGeneration, so the
        // dictionary must not be enumerated while gates tick (#2870 review).
        _contextScratch.Clear();
        foreach (KeyValuePair<SkillCastId, SkillCastLiveContext> pair in _liveByGeneration)
        {
            SkillCastLiveContext live = pair.Value;
            if (live?.Session?.DamageGate == null || live.Closed)
                continue;
            _contextScratch.Add(live);
        }

        for (int i = 0; i < _contextScratch.Count; i++)
        {
            SkillCastLiveContext live = _contextScratch[i];
            if (live.Closed)
                continue;
            TryAdvanceServerImpactWall(live, nowMs);
            if (TryEndInstantVisualLifetime(live, nowMs))
                continue;
            ISkillDamageGate gate = live.Session.DamageGate;
            gate.TickTimeout(nowMs);
            if (live.Closed)
                continue;

            // The caster pawn is gone (despawned / destroyed): its run cannot report an end any more.
            if (live.PawnWasRegistered && !IsPawnRegistered(live.Session.CastId.CasterObjectId))
            {
                live.RunEnded = true;
                if (!live.Delivered)
                    FailSafeFlushIfAuthorized(live);
                if (!live.Delivered)
                {
                    EndLive(live, SkillCastEndReason.Despawned);
                    continue;
                }
            }

            if (live.Delivered)
            {
                // Delivery before run end: keep the context bound until the run ends, then close.
                if (live.RunEnded)
                    EndLive(live, SkillCastEndReason.Completed);
                continue;
            }

            if (live.RunEnded && !live.RowsReceived && !live.Delivered && live.HasNoRowsCloseDeadline &&
                unchecked(nowMs - live.NoRowsCloseDeadlineMs) >= 0)
            {
                EndLive(live, live.RunCompleted ? SkillCastEndReason.Completed : SkillCastEndReason.Cancelled);
                continue;
            }

            // Gate timed out without delivering: close the session (releases lease/hold) instead of leaking it.
            if (gate.IsCanceled)
                EndLive(live, SkillCastEndReason.Cancelled);
        }
        _contextScratch.Clear();
    }

    public bool HasLiveCast(int casterObjectId) =>
        _liveByCaster.TryGetValue(casterObjectId, out SkillCastLiveContext live) && live != null;

    /// <summary>Live contexts still bound, current and detached (EditMode assertions).</summary>
    internal int BoundContextCount => _liveByGeneration.Count;

    internal void Clear()
    {
        _liveByCaster.Clear();
        _liveByGeneration.Clear();
        _canceledCasters.Clear();
        SkillCastEndLedger.ClearAll();
        _coordinator.Clear();
    }

    readonly List<SkillCastLiveContext> _contextScratch = new List<SkillCastLiveContext>();

    void OnGateDeliver(SkillCastId castId, int atMs)
    {
        if (!_liveByGeneration.TryGetValue(castId, out SkillCastLiveContext live) || live == null || live.Closed)
            return;

        live.Delivered = true;
        Hit[] rows = live.PendingRows;
        Entity attacker = live.CachedCaster;
        if (attacker == null || attacker.Identity == null || attacker.Identity.Id != castId.CasterObjectId)
            attacker = EntityActionSkill.ResolveEntity(castId.CasterObjectId);
        if (attacker == null)
        {
            Debug.LogError(
                "[SkillCastPipeline] damage gate delivered but caster objectId=" + castId.CasterObjectId +
                " is gone skillId=" + (live.Magic != null ? live.Magic.SkillId : 0));
            // Missing / despawned caster: nothing more can arrive for this cast, leave no context or hold behind.
            live.RunEnded = true;
            EndLive(live, SkillCastEndReason.Despawned);
            return;
        }

        if (rows == null || rows.Length == 0)
        {
            Debug.LogError(
                "[SkillCastPipeline] damage gate delivered with no rows caster=" + castId.CasterObjectId +
                " skillId=" + (live.Magic != null ? live.Magic.SkillId : 0) + " atMs=" + atMs);
            if (live.RunEnded)
                EndLive(live, SkillCastEndReason.Completed);
            return;
        }

        try
        {
            SkillDeliveryPlan delivery = live.Session.Timeline.Delivery;
            if (TestDeliverSink != null)
            {
                TestDeliverSink(attacker, live.Magic.SkillId, rows, delivery);
                return;
            }

            HitManager hits = CombatPacketServices.Hits;
            if (hits == null)
            {
                Debug.LogError(
                    "[SkillCastPipeline] damage gate delivered with no HitManager caster=" + castId.CasterObjectId +
                    " skillId=" + (live.Magic != null ? live.Magic.SkillId : 0));
                return;
            }

            hits.DeliverSkillCastRows(attacker, live.Magic.SkillId, live.Magic.SkillLvl, rows, delivery);
        }
        finally
        {
            // Animation still running and not locally released: keep the cast open until run end (or cancel/death/despawn).
            // Once locally released or the run has ended, delivery closes the cast.
            if (live.RunEnded || live.LocalReleased)
                EndLive(live, SkillCastEndReason.Completed);
        }
    }

    /// <summary>Starts a cast session on this pipeline's coordinator (EditMode combat wiring).</summary>
    internal SkillCastSession TestStartSession(
        SkillCastSnapshot snapshot,
        SkillTimelinePlan timeline,
        ISkillFacingDriver facing,
        ISkillVisualDirector visual,
        MagicSkillUseDto magic,
        int startedAtMs)
    {
        SkillCastSession session = _coordinator.StartCast(snapshot, timeline, facing, visual, magic);
        TestAttachSession(session, magic, startedAtMs);
        return session;
    }

    /// <summary>Attaches a coordinator session for EditMode combat wiring (no <see cref="SkillExecutor"/> required).</summary>
    internal void TestAttachSession(SkillCastSession session, MagicSkillUseDto magic, int startedAtMs)
    {
        if (session == null || magic == null)
            return;
        var live = new SkillCastLiveContext(session, magic, null, startedAtMs);
        int casterId = session.CastId.CasterObjectId;
        live.PawnWasRegistered = IsPawnRegistered(casterId);
        if (_liveByCaster.TryGetValue(casterId, out SkillCastLiveContext previous) && previous != null && previous != live)
        {
            _liveByCaster.Remove(casterId);
            previous.Detached = true;
        }
        _canceledCasters.Remove(casterId);
        _liveByCaster[casterId] = live;
        _liveByGeneration[session.CastId] = live;
        if (!session.Timeline.Delivery.UsesAnimationContact)
            ScheduleServerImpactWall(live, session.Timeline);
    }

    void FailSafeFlushIfAuthorized(SkillCastLiveContext live)
    {
        if (live == null || live.Session?.DamageGate == null)
            return;
        if (!live.Session.DamageGate.IsAuthorizedPending)
            return;
        live.Session.DamageGate.TickTimeout(Environment.TickCount);
    }

    void ScheduleServerImpactWall(SkillCastLiveContext live, SkillTimelinePlan timeline)
    {
        int wall = timeline.Release.ImpactGateMs;
        if (wall <= 0)
        {
            live.Session.NotifyImpact(Environment.TickCount);
            return;
        }

        int elapsed = Environment.TickCount - live.StartedAtMs;
        if (elapsed >= wall)
            live.Session.NotifyImpact(Environment.TickCount);
        else
            live.PendingServerImpactMs = wall;
    }

    void TryServerImpactAtRowArrival(SkillCastLiveContext live)
    {
        TryAdvanceServerImpactWall(live, Environment.TickCount);
    }

    void TryAdvanceServerImpactWall(SkillCastLiveContext live, int nowMs)
    {
        if (live == null || live.Closed || live.Session == null || live.Session.Ended)
            return;
        if (live.PendingServerImpactMs <= 0)
            return;
        int elapsed = unchecked(nowMs - live.StartedAtMs);
        if (elapsed >= live.PendingServerImpactMs)
        {
            live.PendingServerImpactMs = 0;
            live.Session.NotifyImpact(nowMs);
        }
    }

    /// <summary>
    /// The one end of a bound cast context (#2870): completes or cancels its session — which releases the cast lease and
    /// the animation hold unless the run already released the hold (idempotent) — and then unbinds the context. Used by
    /// delivery, run end, timeout, cancel and despawn, in either order of delivery and run end.
    /// </summary>
    void EndLive(SkillCastLiveContext live, SkillCastEndReason reason)
    {
        if (live == null || live.Closed)
            return;
        live.Closed = true;
        SkillCastSession session = live.Session;
        if (session != null && !session.Ended)
        {
            if (reason == SkillCastEndReason.Completed)
                session.Complete();
            else
                session.Cancel(reason);
        }
        UnbindLive(live);
    }

    void CancelContext(SkillCastLiveContext live, SkillCastEndReason reason)
    {
        if (live == null || live.Closed)
            return;
        if (!live.Delivered)
            FailSafeFlushIfAuthorized(live);
        EndLive(live, live.Delivered ? SkillCastEndReason.Completed : reason);
    }

    void UnbindLive(SkillCastLiveContext live)
    {
        if (live == null || live.Session == null)
            return;
        SkillCastId id = live.Session.CastId;
        SkillCastEndLedger.UnbindPipelineCast(id.CasterObjectId, id.Generation);
        // Only if this context is still the caster's current one: an old detached cast ending late never unbinds the newer.
        if (_liveByCaster.TryGetValue(id.CasterObjectId, out SkillCastLiveContext current) && ReferenceEquals(current, live))
            _liveByCaster.Remove(id.CasterObjectId);
        _liveByGeneration.Remove(id);
    }

    /// <summary>Oldest bound cast of this caster and skill that has not received its rows yet (a replaced cast first).</summary>
    SkillCastLiveContext ResolveRowsContext(int casterId, int skillId)
    {
        SkillCastLiveContext best = null;
        foreach (KeyValuePair<SkillCastId, SkillCastLiveContext> pair in _liveByGeneration)
        {
            SkillCastLiveContext live = pair.Value;
            if (live == null || live.Closed || live.Session == null || pair.Key.CasterObjectId != casterId)
                continue;
            if (live.Magic == null || live.Magic.SkillId != skillId || live.Delivered || live.RowsReceived)
                continue;
            if (best == null || pair.Key.Generation < best.Session.CastId.Generation)
                best = live;
        }
        if (best != null)
            return best;
        if (_liveByCaster.TryGetValue(casterId, out SkillCastLiveContext current) && current != null &&
            current.Magic != null && current.Magic.SkillId == skillId)
            return current;
        return null;
    }

    SkillCastLiveContext ResolveProjectileContext(int casterId, ulong castGeneration)
    {
        if (castGeneration != 0)
        {
            if (_liveByGeneration.TryGetValue(new SkillCastId(casterId, castGeneration), out SkillCastLiveContext own) &&
                own != null && !own.Closed && own.Session != null)
                return own;
            return null;
        }

        SkillCastLiveContext only = null;
        foreach (KeyValuePair<SkillCastId, SkillCastLiveContext> pair in _liveByGeneration)
        {
            SkillCastLiveContext live = pair.Value;
            if (live == null || live.Closed || live.Session == null || pair.Key.CasterObjectId != casterId)
                continue;
            // Impact-gated casts (projectile flight or the server hit wall); animation-contact casts are released by
            // the animation notify of the caster's current run instead.
            if (live.Delivered || live.Session.Timeline.Delivery.UsesAnimationContact)
                continue;
            if (only != null)
            {
                Debug.LogError(
                    "[SkillCastPipeline] projectile impact without a cast id caster=" + casterId +
                    " while several casts are in flight; not routed (each projectile must carry its cast generation)");
                return null;
            }
            only = live;
        }
        if (only != null)
            return only;
        return _liveByCaster.TryGetValue(casterId, out SkillCastLiveContext current) ? current : null;
    }

    List<SkillCastLiveContext> DetachedContextsOf(int casterId)
    {
        var result = new List<SkillCastLiveContext>();
        _liveByCaster.TryGetValue(casterId, out SkillCastLiveContext current);
        foreach (KeyValuePair<SkillCastId, SkillCastLiveContext> pair in _liveByGeneration)
        {
            if (pair.Key.CasterObjectId == casterId && pair.Value != null && !ReferenceEquals(pair.Value, current))
                result.Add(pair.Value);
        }
        return result;
    }

    static bool IsPawnRegistered(int casterId)
    {
        IAnimationManager animations = AnimationPacketServices.Animations ?? ControllerPacketServices.Animations;
        return animations != null && animations.TryGetEntityHandle(casterId, out EntityHandle _);
    }

    static SkillActorProfile CaptureActor(Entity entity, SkillExecutionPlan plan)
    {
        int objectId = entity.Identity.Id;
        if (plan != null && !plan.RequiresRegisteredAnimationBody())
            return CaptureActorWithoutRegisteredBody(entity, objectId);

        IAnimationManager animations = ControllerPacketServices.Animations ?? AnimationPacketServices.Animations;
        if (animations == null)
            throw new InvalidOperationException(
                "[SkillCastPipeline] caster objectId=" + objectId + " has no animation manager");

        SkillBodyProfile body = animations.BodyProfileOf(objectId);
        bool creature = !(entity is UserEntity);
        return new SkillActorProfile(body.Pawn, body.Race, body.Weapon, creature);
    }

    static SkillActorProfile CaptureActorWithoutRegisteredBody(Entity entity, int objectId)
    {
        IAnimationManager animations = ControllerPacketServices.Animations ?? AnimationPacketServices.Animations;
        EntityHandle pawn;
        if (animations != null && animations.TryGetEntityHandle(objectId, out EntityHandle registered))
            pawn = registered;
        else
            pawn = new EntityHandle(objectId, 1);

        Transform root = entity.transform;
        Vector3 worldPosition = root != null ? root.position : default;
        float halfHeight = 0f;
        if (root == null)
        {
            Debug.LogError(
                "[SkillCastPipeline] caster objectId=" + objectId +
                " body-less cast has no transform for VFX/sound anchoring");
        }
        else if (!RetailPawnCylinder.TryGet(entity, root, out _, out halfHeight, out string failure))
        {
            Debug.LogError(
                "[SkillCastPipeline] caster objectId=" + objectId +
                " body-less cast has no retail cylinder for VFX/sound anchoring: " + failure);
        }

        bool creature = !(entity is UserEntity);
        return SkillActorProfile.WithoutRegisteredBody(pawn, creature, worldPosition, halfHeight);
    }

    sealed class SkillCastLiveContext
    {
        public readonly SkillCastSession Session;
        public readonly MagicSkillUseDto Magic;
        public readonly SkillExecutionPlan Plan;
        public readonly int StartedAtMs;

        public Hit[] PendingRows;
        public Entity CachedCaster;
        public bool Delivered;
        public bool RowsReceived;
        /// <summary>The skill run of this cast ended (or never started / cannot end).</summary>
        public bool RunEnded;
        /// <summary>Run ended via <see cref="CloseAfterRunEnded"/> (completed), not <see cref="SkillRunEnd.Moved"/>.</summary>
        public bool RunCompleted;
        /// <summary>A newer cast of the caster replaced this one; it stays bound by cast id until its delivery.</summary>
        public bool Detached;
        public bool Closed;
        public bool PawnWasRegistered;
        public int PendingServerImpactMs;
        /// <summary>Moved ended the run before local release: tear down presentation after release + projectile launch.</summary>
        public bool ReleasePresentationPending;
        public bool LocalProjectileLaunched;
        /// <summary>SFX timer / presentation path saw local release without opening the damage gate.</summary>
        public bool LocalReleased;
        /// <summary>Run ended with no hit rows: close the bound context after impact wall + skill timeout.</summary>
        public bool HasNoRowsCloseDeadline;
        public int NoRowsCloseDeadlineMs;
        /// <summary>Instant <c>hitTime=0</c> casts: keep VFX alive until this tick without holding the channel.</summary>
        public int VisualKeepAliveUntilMs;

        public SkillTimelinePlan Timeline => Session != null ? Session.Timeline : null;

        public SkillCastLiveContext(SkillCastSession session, MagicSkillUseDto magic, SkillExecutionPlan plan, int startedAtMs)
        {
            Session = session;
            Magic = magic;
            Plan = plan;
            StartedAtMs = startedAtMs;
        }
    }
}