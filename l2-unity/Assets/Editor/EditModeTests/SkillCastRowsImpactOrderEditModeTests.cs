using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// SkillCastPipeline must apply a due server-impact wall before <see cref="SkillCastSession.NotifyRows"/>, so delivery
/// cannot close the session and fault a live NotifyImpact.
/// </summary>
public sealed class SkillCastRowsImpactOrderEditModeTests
{
    const int ObjectId = 902969;
    const int TargetId = 902970;
    const int SkillA = 1177;
    const int HitMs = 1500;
    const int CastTimeMs = 60000;

    SkillCastPipeline _pipeline;
    SkillCastResourceRegistry _resources;
    PlayerEntity _caster;
    PlayerEntity _previousLocal;
    int _deliverCount;

    [OneTimeSetUp]
    public void BindSkillgrp() => EditModeSkillgrp.Bind();

    [SetUp]
    public void SetUp()
    {
        _deliverCount = 0;
        _previousLocal = DomainPacketServices.LocalPlayer;
        var go = new GameObject("rows-impact-caster");
        _caster = go.AddComponent<PlayerEntity>();
        _caster.Identity = new EntityIdentity { Id = ObjectId };
        DomainPacketServices.Bind(localPlayer: _caster);

        _resources = new SkillCastResourceRegistry();
        _pipeline = new SkillCastPipeline(_resources);
        SkillCastPipeline.TestDeliverSink = (_, __, ___, ____) => _deliverCount++;
        CastLease.Clear();
        AnimChannel.Clear();
    }

    [TearDown]
    public void TearDown()
    {
        SkillCastPipeline.TestDeliverSink = null;
        _pipeline?.Clear();
        CastLease.Clear();
        AnimChannel.Clear();
        DomainPacketServices.Bind(localPlayer: _previousLocal);
        if (_caster != null)
            UnityEngine.Object.DestroyImmediate(_caster.gameObject);
        _caster = null;
    }

    static SkillTimelinePlan ServerImpactTimeline()
    {
        SkillExecutionPlan plan = SkillExecutionPlanResolver.Build(new SkillPlanRequest(
            SkillA, 1, SkillPlanKind.Magic, new[] { "none" },
            _ => new SkillPlanTiming(HitMs, 0f, SkillPlanPhaseLength.Clips(Array.Empty<float>()), 0f, 1, false, 0, CastTimeMs)));
        return new SkillTimelinePlan(
            SkillA, 1, new SkillReleasePlan(HitMs, HitMs, 0f),
            new SkillDeliveryPlan(SkillDeliveryShape.ServerImpact, true, false, false),
            new SkillTimeoutPolicy(5000), plan);
    }

    MagicSkillUseDto Use()
    {
        var use = new MagicSkillUseDto();
        use.InitFromNet(ObjectId, TargetId, SkillA, 1, HitMs, CastTimeMs, 0, 0, 0, 0, 0, 0, 0);
        return use;
    }

    SkillCastSession StartPastImpactWall(ulong generation)
    {
        int startedMs = Environment.TickCount - HitMs - 200;
        MagicSkillUseDto use = Use();
        SkillCastSession session = _pipeline.TestStartSession(
            SkillCastSnapshot.Capture(
                new SkillCastId(ObjectId, generation),
                use,
                new SkillActorProfile(new EntityHandle(ObjectId, 1), "MFighter", "hand", false),
                () => SkillCastTargetCapture.FromMagic(use, ObjectId)),
            ServerImpactTimeline(),
            new RecordingFacing(),
            new RecordingVisual(),
            use,
            startedMs);
        SetPendingServerImpactWallOnLive(HitMs);
        return session;
    }

    void SetPendingServerImpactWallOnLive(int wallMs)
    {
        FieldInfo liveByCaster = typeof(SkillCastPipeline).GetField(
            "_liveByCaster", BindingFlags.Instance | BindingFlags.NonPublic);
        var map = (System.Collections.IDictionary)liveByCaster.GetValue(_pipeline);
        Assert.IsTrue(map.Contains(ObjectId), "live cast context");
        object live = map[ObjectId];
        FieldInfo pending = live.GetType().GetField("PendingServerImpactMs", BindingFlags.Instance | BindingFlags.Public);
        pending.SetValue(live, wallMs);
    }

    static Hit[] StubRows() => new[] { new Hit(TargetId, 10, 0) };

    [Test]
    public void Rows_after_Moved_run_end_with_due_impact_wall_delivers_once_without_session_fault()
    {
        SkillCastSession session = StartPastImpactWall(1UL);
        _pipeline.OnCastRunEnded(ObjectId, 1UL, SkillA, SkillRunEnd.Moved);
        Assert.IsFalse(session.Ended, "presentation released but session stays open for rows");

        Assert.DoesNotThrow(() => _pipeline.OnSkillHitRows(_caster, SkillA, 1, StubRows()));
        Assert.AreEqual(1, _deliverCount);
        Assert.IsTrue(session.Ended);
    }

    [Test]
    public void Rows_after_Preempted_run_end_with_due_impact_wall_delivers_once_without_session_fault()
    {
        SkillCastSession session = StartPastImpactWall(2UL);
        _pipeline.OnCastRunEnded(ObjectId, 2UL, SkillA, SkillRunEnd.Preempted);
        Assert.IsFalse(session.Ended);

        Assert.DoesNotThrow(() => _pipeline.OnSkillHitRows(_caster, SkillA, 1, StubRows()));
        Assert.AreEqual(1, _deliverCount);
        Assert.IsTrue(session.Ended);
    }

    [Test]
    public void Rows_before_impact_wall_wait_until_impact_then_deliver_once()
    {
        MagicSkillUseDto use = Use();
        int startedMs = Environment.TickCount;
        SkillCastSession session = _pipeline.TestStartSession(
            SkillCastSnapshot.Capture(
                new SkillCastId(ObjectId, 3),
                use,
                new SkillActorProfile(new EntityHandle(ObjectId, 1), "MFighter", "hand", false),
                () => SkillCastTargetCapture.FromMagic(use, ObjectId)),
            ServerImpactTimeline(),
            new RecordingFacing(),
            new RecordingVisual(),
            use,
            startedMs);
        SetPendingServerImpactWallOnLive(HitMs);

        _pipeline.OnSkillHitRows(_caster, SkillA, 1, StubRows());
        Assert.AreEqual(0, _deliverCount, "impact wall not reached yet");

        _pipeline.NotifyProjectileImpact(ObjectId, Environment.TickCount);
        Assert.AreEqual(1, _deliverCount);
        Assert.IsFalse(session.Ended, "run still active: delivery alone does not end until run end or context close");
    }

    sealed class RecordingFacing : ISkillFacingDriver
    {
        public void BeginCast(in SkillCastSnapshot snapshot) { }
        public void EndCast(in SkillCastId castId) { }
    }

    sealed class RecordingVisual : ISkillVisualDirector
    {
        public void BeginCast(SkillCastSession session) { }
        public void DetachAnimation(in SkillCastId castId) { }
        public void EndCast(in SkillCastId castId, SkillCastEndReason reason) { }
    }
}
