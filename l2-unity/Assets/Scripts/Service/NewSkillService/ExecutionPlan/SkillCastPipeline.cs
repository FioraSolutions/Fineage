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
    readonly Dictionary<ulong, SkillCastLiveContext> _liveByGeneration = new Dictionary<ulong, SkillCastLiveContext>();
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

    /// <summary>Validates an incoming cast packet before presentation; the session opens lease/channel at plan time.</summary>
    public void PrepareIncomingCast(MagicSkillUseDto magic)
    {
        if (magic == null || !MagicSkillPresentation.OpensCast(magic))
            return;

        magic.RequireCastHoldUnbound();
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
    }

    public void OnCastPlanned(Entity entity, MagicSkillUseDto magic, SkillExecutionPlan plan)
    {
        if (SuppressHooks || entity == null || magic == null || plan == null)
            return;
        // Throw voice timing: decided from this cast's plan (throw phase, or release fallback when it has none).
        // Before the empty-phase return: a creature / no-body cast has no phases and keeps the release cue.
        if (MagicSkillPresentation.OpensCast(magic))
            SkillCastSound.OnCastTimelineBuilt(entity, magic, plan);
        if (plan.Phases.Count == 0)
            return;
        if (!MagicSkillPresentation.OpensCast(magic))
            return;
        if (entity.Identity == null)
            return;

        int casterId = entity.Identity.Id;
        SkillCastId castId = _coordinator.NewCastId(casterId);
        SkillCastEndLedger.BindPipelineCast(casterId, castId.Generation, magic.SkillId);
        SkillCastEndLedger.NoteNewCast(casterId);
        SkillActorProfile actor = CaptureActor(entity);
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
        _canceledCasters.Remove(casterId);
        _liveByCaster[casterId] = live;
        _liveByGeneration[castId.Generation] = live;

        if (!timeline.Delivery.UsesAnimationContact)
            ScheduleServerImpactWall(live, timeline);
    }

    public void OnCastRunEnded(int casterObjectId, int skillId, SkillRunEnd end)
    {
        if (!_liveByCaster.TryGetValue(casterObjectId, out SkillCastLiveContext live) || live == null)
            return;
        if (live.Magic == null || live.Magic.SkillId != skillId)
            return;

        SkillCastSession session = live.Session;
        if (session == null)
            return;

        switch (end)
        {
            case SkillRunEnd.Moved:
                if (session.Timeline.Delivery.UsesAnimationContact)
                    session.NotifyReleased(Environment.TickCount);
                session.Preempt();
                break;
            case SkillRunEnd.Preempted:
                session.Preempt();
                break;
            case SkillRunEnd.Cancelled:
                session.Cancel(SkillCastEndReason.Cancelled);
                ClearLive(live);
                break;
            case SkillRunEnd.Dead:
                session.Cancel(SkillCastEndReason.CasterDied);
                ClearLive(live);
                break;
            case SkillRunEnd.Broken:
                session.Cancel(SkillCastEndReason.Cancelled);
                ClearLive(live);
                break;
            default:
                session.Complete();
                ClearLive(live);
                break;
        }
    }

    public void OnSkillHitRows(Entity attacker, int skillId, Hit[] rows)
    {
        if (attacker == null || attacker.Identity == null || rows == null || rows.Length == 0)
            return;

        int casterId = attacker.Identity.Id;
        if (_canceledCasters.Contains(casterId))
            return;
        if (!_liveByCaster.TryGetValue(casterId, out SkillCastLiveContext live) || live == null)
        {
            CombatPacketServices.Hits?.ApplySkillHitRows(attacker, skillId, rows);
            return;
        }

        if (live.Magic == null || live.Magic.SkillId != skillId)
        {
            CombatPacketServices.Hits?.ApplySkillHitRows(attacker, skillId, rows);
            return;
        }

        live.PendingRows = rows;
        live.CachedCaster = attacker;
        live.Session.NotifyRows(Environment.TickCount);
        TryServerImpactAtRowArrival(live);
    }

    public bool TryNotifyAnimationRelease(Entity attacker, int atMs)
    {
        if (attacker == null || attacker.Identity == null)
            return false;
        if (!_liveByCaster.TryGetValue(attacker.Identity.Id, out SkillCastLiveContext live) || live == null)
            return false;

        live.CachedCaster = attacker;
        live.Session.NotifyReleased(atMs);
        return live.Session.Timeline.Delivery.UsesAnimationContact;
    }

    public void NotifyProjectileImpact(int casterObjectId, int atMs)
    {
        if (!_liveByCaster.TryGetValue(casterObjectId, out SkillCastLiveContext live) || live == null)
            return;
        live.Session.NotifyImpact(atMs);
    }

    public void CancelCast(int casterObjectId, string reason) =>
        CancelCast(casterObjectId, SkillCastEndLedger.ReasonFromText(reason), reason);

    /// <summary>Unified pipeline end of the caster's live cast with an explicit reason. First end wins (idempotent).</summary>
    public void CancelCast(int casterObjectId, SkillCastEndReason endReason, string reason)
    {
        if (!_liveByCaster.TryGetValue(casterObjectId, out SkillCastLiveContext live) || live == null)
        {
            // No live session (cast without phases, or already ended): still end this caster's audio by (reason, hasReleased).
            if (endReason != SkillCastEndReason.Completed)
                SkillCastSound.EndCastWithReason(casterObjectId, endReason, reason);
            return;
        }
        live.Session.Cancel(endReason);
        FailSafeFlushIfAuthorized(live);
        _canceledCasters.Add(casterObjectId);
        ClearLive(live);
        if (CombatTrace.Enabled)
            CombatTrace.Write("skill.pipeline.cancel", "caster=" + casterObjectId + " reason=" + reason);
    }

    public void TickTimeouts(int nowMs)
    {
        if (_liveByCaster.Count == 0)
            return;

        _timeoutScratch.Clear();
        foreach (KeyValuePair<int, SkillCastLiveContext> pair in _liveByCaster)
        {
            if (pair.Value?.Session?.DamageGate == null)
                continue;
            pair.Value.Session.DamageGate.TickTimeout(nowMs);
            if (pair.Value.Delivered)
                _timeoutScratch.Add(pair.Key);
        }

        for (int i = 0; i < _timeoutScratch.Count; i++)
        {
            int casterId = _timeoutScratch[i];
            if (_liveByCaster.TryGetValue(casterId, out SkillCastLiveContext live))
                ClearLive(live);
        }
    }

    public bool HasLiveCast(int casterObjectId) =>
        _liveByCaster.TryGetValue(casterObjectId, out SkillCastLiveContext live) && live != null;

    internal void Clear()
    {
        _liveByCaster.Clear();
        _liveByGeneration.Clear();
        _canceledCasters.Clear();
        SkillCastEndLedger.ClearAll();
        _coordinator.Clear();
    }

    readonly List<int> _timeoutScratch = new List<int>();

    void OnGateDeliver(SkillCastId castId, int atMs)
    {
        if (!_liveByGeneration.TryGetValue(castId.Generation, out SkillCastLiveContext live) || live == null)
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
            return;
        }

        if (rows == null || rows.Length == 0)
        {
            Debug.LogError(
                "[SkillCastPipeline] damage gate delivered with no rows caster=" + castId.CasterObjectId +
                " skillId=" + (live.Magic != null ? live.Magic.SkillId : 0) + " atMs=" + atMs);
            return;
        }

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

        hits.DeliverSkillCastRows(attacker, live.Magic.SkillId, rows, delivery);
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
        _canceledCasters.Remove(casterId);
        _liveByCaster[casterId] = live;
        _liveByGeneration[session.CastId.Generation] = live;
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
        if (live.PendingServerImpactMs <= 0)
            return;
        int elapsed = Environment.TickCount - live.StartedAtMs;
        if (elapsed >= live.PendingServerImpactMs)
            live.Session.NotifyImpact(Environment.TickCount);
    }

    void ClearLive(SkillCastLiveContext live)
    {
        if (live == null)
            return;
        int casterId = live.Session.CastId.CasterObjectId;
        ulong generation = live.Session.CastId.Generation;
        _liveByCaster.Remove(casterId);
        _liveByGeneration.Remove(generation);
    }

    static SkillActorProfile CaptureActor(Entity entity)
    {
        int objectId = entity.Identity.Id;
        IAnimationManager animations = ControllerPacketServices.Animations;
        if (animations == null)
            throw new InvalidOperationException(
                "[SkillCastPipeline] caster objectId=" + objectId + " has no animation manager");

        SkillBodyProfile body = animations.BodyProfileOf(objectId);
        bool creature = !(entity is UserEntity);
        return new SkillActorProfile(body.Pawn, body.Race, body.Weapon, creature);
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
        public int PendingServerImpactMs;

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