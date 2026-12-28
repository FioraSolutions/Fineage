using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>#2827: After <see cref="SkillRunEnd.Moved"/>, release cast presentation while the damage gate stays open.</summary>
public sealed class SkillCastMoved2827EditModeTests
{
    const int ObjectId = 902827;
    const int TargetId = 902828;
    const int SkillA = 1177;
    const int SkillB = 1178;
    const int HitMs = 1500;
    const int CastTimeMs = 60000;
    const int TimeoutMs = 5000;

    SkillCastPipeline _pipeline;
    SkillCastResourceRegistry _resources;
    PlayerEntity _caster;
    PlayerEntity _previousLocal;
    readonly List<int> _deliveredSkills = new List<int>();
    readonly List<GameObject> _spawned = new List<GameObject>();
    readonly Dictionary<int, MagicSkillUseDto> _uses = new Dictionary<int, MagicSkillUseDto>();

    [OneTimeSetUp]
    public void BindSkillgrp() => EditModeSkillgrp.Bind();

    [SetUp]
    public void SetUp()
    {
        _deliveredSkills.Clear();
        _uses.Clear();
        _previousLocal = DomainPacketServices.LocalPlayer;
        var go = new GameObject("fin2827-caster");
        _spawned.Add(go);
        _caster = go.AddComponent<PlayerEntity>();
        _caster.Identity = new EntityIdentity { Id = ObjectId };
        DomainPacketServices.Bind(localPlayer: _caster);

        _resources = new SkillCastResourceRegistry();
        _pipeline = new SkillCastPipeline(_resources);
        SkillCastPipeline.TestDeliverSink = (_, skill, __, ___) => _deliveredSkills.Add(skill);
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
        foreach (GameObject go in _spawned)
        {
            if (go != null)
                UnityEngine.Object.DestroyImmediate(go);
        }
        _spawned.Clear();
        ClearLiveVisualHandles();
    }

    static SkillExecutionPlan MinimalPlan(int skillId) =>
        SkillExecutionPlanResolver.Build(new SkillPlanRequest(
            skillId, 1, SkillPlanKind.Magic, new[] { "none" },
            _ => new SkillPlanTiming(HitMs, 0f, SkillPlanPhaseLength.Clips(Array.Empty<float>()), 0f, 1, false, 0, CastTimeMs)));

    static SkillTimelinePlan TimelineServerImpact(int skillId, bool animationContact = false) =>
        new SkillTimelinePlan(
            skillId,
            1,
            new SkillReleasePlan(HitMs, HitMs, 0f),
            new SkillDeliveryPlan(SkillDeliveryShape.ServerImpact, true, animationContact, false),
            new SkillTimeoutPolicy(TimeoutMs),
            MinimalPlan(skillId));

    MagicSkillUseDto Use(int skillId)
    {
        var use = new MagicSkillUseDto();
        use.InitFromNet(ObjectId, TargetId, skillId, 1, HitMs, CastTimeMs, 0, 0, 0, 0, 0, 0, 0);
        return use;
    }

    AnimChannel.Handle HoldOf(int skillId) => _uses[skillId].CastHold;

    SkillCastSession StartSession(
        ulong generation,
        int skillId,
        SkillTimelinePlan timeline,
        ISkillFacingDriver facing,
        ISkillVisualDirector visual)
    {
        MagicSkillUseDto use = Use(skillId);
        _uses[skillId] = use;
        return _pipeline.TestStartSession(
            SkillCastSnapshot.Capture(
                new SkillCastId(ObjectId, generation),
                use,
                new SkillActorProfile(new EntityHandle(ObjectId, 1), "MMagic", "dual", false),
                () => SkillCastTargetCapture.FromMagic(use, ObjectId)),
            timeline,
            facing,
            visual,
            use,
            Environment.TickCount);
    }

    void Rows(int skillId) => _pipeline.OnSkillHitRows(_caster, skillId, 1, new[] { new Hit(TargetId, 10, 0) });

    void EndRunMoved(int skillId, ulong generation)
    {
        AnimChannel.End(HoldOf(skillId));
        _pipeline.OnCastRunEnded(ObjectId, generation, skillId, SkillRunEnd.Moved);
    }

    static void ClearLiveVisualHandles()
    {
        FieldInfo live = typeof(SkillCastProductionVisualDirector).GetField(
            "LiveByGeneration", BindingFlags.NonPublic | BindingFlags.Static);
        if (live?.GetValue(null) is System.Collections.IDictionary dict)
            dict.Clear();
    }

    static int LiveVisualHandleCount()
    {
        FieldInfo live = typeof(SkillCastProductionVisualDirector).GetField(
            "LiveByGeneration", BindingFlags.NonPublic | BindingFlags.Static);
        return live?.GetValue(null) is System.Collections.IDictionary dict ? dict.Count : 0;
    }

    /// <summary>Test 1 — fails on dev before #2827: lease/visuals stay held until impact.</summary>
    [Test]
    public void Moved_rows_pending_releases_presentation_delivers_once_at_impact()
    {
        var visual = new RecordingVisual();
        var facing = new RecordingFacing();
        SkillCastSession session = StartSession(1, SkillA, TimelineServerImpact(SkillA), facing, visual);
        Rows(SkillA);
        EndRunMoved(SkillA, 1);

        Assert.AreEqual(1, visual.DetachCount);
        Assert.AreEqual(1, visual.EndCount, "presentation ends on Moved when impact pending");
        Assert.AreEqual(1, facing.EndCount);
        Assert.IsFalse(_resources.IsHeld(session.CastId));
        Assert.IsFalse(session.Ended);
        Assert.AreEqual(1, _pipeline.BoundContextCount);

        _pipeline.NotifyProjectileImpact(ObjectId, 1UL, Environment.TickCount);
        CollectionAssert.AreEqual(new[] { SkillA }, _deliveredSkills);
        Assert.IsTrue(session.Ended);
        Assert.AreEqual(SkillCastState.Completed, session.State);
        Assert.AreEqual(0, _pipeline.BoundContextCount);
        Assert.AreEqual(1, visual.EndCount, "EndCast is idempotent after delivery");
    }

    /// <summary>Test 2 — late rows after Moved still route through the preempted cast context.</summary>
    [Test]
    public void Moved_rows_arrive_later_deliver_through_pipeline_not_fallback()
    {
        SkillCastSession session = StartSession(1, SkillA, TimelineServerImpact(SkillA), new NoopFacing(), new NoopVisual());
        EndRunMoved(SkillA, 1);
        Assert.IsFalse(session.Ended);
        Assert.AreEqual(1, _pipeline.BoundContextCount);

        Rows(SkillA);
        _pipeline.NotifyProjectileImpact(ObjectId, 1UL, Environment.TickCount);
        CollectionAssert.AreEqual(new[] { SkillA }, _deliveredSkills);
        Assert.IsTrue(session.Ended);
    }

    /// <summary>Test 3 — recast same skill: old rows attach to the oldest pending cast (#2870).</summary>
    [Test]
    public void Moved_then_same_skill_recast_old_rows_deliver_to_old_cast()
    {
        SkillCastSession oldSession = StartSession(1, SkillA, TimelineServerImpact(SkillA), new NoopFacing(), new NoopVisual());
        EndRunMoved(SkillA, 1);
        SkillCastSession newSession = StartSession(2, SkillA, TimelineServerImpact(SkillA), new NoopFacing(), new NoopVisual());
        Assert.IsFalse(oldSession.Ended);
        Assert.IsFalse(newSession.Ended);

        Rows(SkillA);
        _pipeline.NotifyProjectileImpact(ObjectId, 1UL, Environment.TickCount);
        CollectionAssert.AreEqual(new[] { SkillA }, _deliveredSkills);
        Assert.IsTrue(oldSession.Ended);
        Assert.IsFalse(newSession.Ended);
        Assert.IsTrue(_resources.IsHeld(newSession.CastId));
        Assert.IsTrue(_pipeline.HasLiveCast(ObjectId));
    }

    /// <summary>Test 4 — superseded cast: Preempted run end, late rows still deliver to the old cast.</summary>
    [Test]
    public void Preempted_replaced_cast_late_rows_still_deliver_to_old_cast()
    {
        SkillCastSession oldSession = StartSession(1, SkillA, TimelineServerImpact(SkillA), new NoopFacing(), new NoopVisual());
        SkillCastSession newSession = StartSession(2, SkillB, TimelineServerImpact(SkillB), new NoopFacing(), new NoopVisual());
        _pipeline.OnCastRunEnded(ObjectId, 1UL, SkillA, SkillRunEnd.Preempted);

        Rows(SkillA);
        _pipeline.NotifyProjectileImpact(ObjectId, 1UL, Environment.TickCount);
        CollectionAssert.AreEqual(new[] { SkillA }, _deliveredSkills);
        Assert.IsTrue(oldSession.Ended);
        Assert.IsFalse(newSession.Ended);
    }

    /// <summary>Test 5 — fails on dev before #2827: presentation stays held; gate arms on Moved+animation contact.</summary>
    [Test]
    public void Moved_no_rows_releases_presentation_then_gate_timeout_closes_cast()
    {
        var visual = new RecordingVisual();
        SkillCastSession session = StartSession(
            1, SkillA, TimelineServerImpact(SkillA, animationContact: true), new NoopFacing(), visual);
        EndRunMoved(SkillA, 1);

        Assert.AreEqual(1, visual.EndCount);
        Assert.IsFalse(_resources.IsHeld(session.CastId));
        Assert.IsFalse(session.Ended);
        Assert.AreEqual(1, _pipeline.BoundContextCount);

        int deadline = Environment.TickCount + HitMs + TimeoutMs + 1000;
        _pipeline.TickTimeouts(deadline);
        Assert.IsTrue(session.Ended);
        Assert.AreEqual(SkillCastState.Canceled, session.State);
        Assert.AreEqual(0, _pipeline.BoundContextCount);
        Assert.AreEqual(0, _deliveredSkills.Count);
    }

    /// <summary>Test 6 — authority cancel after Moved clears every bound context.</summary>
    [Test]
    public void Moved_then_cancel_closes_everything()
    {
        SkillCastSession session = StartSession(1, SkillA, TimelineServerImpact(SkillA), new NoopFacing(), new NoopVisual());
        Rows(SkillA);
        EndRunMoved(SkillA, 1);
        Assert.IsFalse(session.Ended);

        _pipeline.CancelCast(ObjectId, "test-cancel-after-moved");
        Assert.IsTrue(session.Ended);
        Assert.AreEqual(0, _pipeline.BoundContextCount);
        Assert.IsFalse(_resources.IsHeld(session.CastId));
    }

    /// <summary>Test 7 — unparented projectile survives EndCast after Moved (launched orb is not under VisualRoot).</summary>
    [Test]
    public void Moved_endcast_teardown_does_not_destroy_unparented_projectile()
    {
        var root = new GameObject("fin2827-visual-root");
        var orb = new GameObject("fin2827-orb");
        _spawned.Add(root);
        _spawned.Add(orb);
        orb.transform.SetParent(root.transform, false);
        SkillCastVisualTag.StampTree(root, ObjectId, 1UL);
        orb.transform.SetParent(null, true);
        Assert.AreEqual(1UL, SkillCastVisualTag.GenerationOf(orb, ObjectId));

        var director = new SkillCastProductionVisualDirector(null, null, null);
        SkillCastSession session = StartSession(1, SkillA, TimelineServerImpact(SkillA), new NoopFacing(), director);
        InstallLiveVisualHandle(root, session.CastId);
        Assert.AreEqual(1, LiveVisualHandleCount());

        EndRunMoved(SkillA, 1);

        Assert.AreEqual(0, LiveVisualHandleCount(), "Moved released the director handle");
        Assert.IsTrue(orb != null && orb.activeSelf, "unparented projectile survives visual teardown");
        Assert.IsFalse(session.Ended, "gate still open until delivery or timeout");
    }

    static void InstallLiveVisualHandle(GameObject root, SkillCastId castId)
    {
        FieldInfo liveField = typeof(SkillCastProductionVisualDirector).GetField(
            "LiveByGeneration", BindingFlags.NonPublic | BindingFlags.Static);
        Type handleType = typeof(SkillCastProductionVisualDirector).GetNestedType(
            "SkillCastVisualHandle", BindingFlags.NonPublic);
        object handle = Activator.CreateInstance(
            handleType,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
            null,
            new object[] { castId },
            null);
        handleType.GetField("VisualRoot").SetValue(handle, root);
        object dict = liveField.GetValue(null);
        dict.GetType().GetMethod("set_Item").Invoke(dict, new object[] { castId.Generation, handle });
    }

    sealed class RecordingFacing : ISkillFacingDriver
    {
        public int EndCount;
        public void BeginCast(in SkillCastSnapshot snapshot) { }
        public void EndCast(in SkillCastId castId) => EndCount++;
    }

    sealed class RecordingVisual : ISkillVisualDirector
    {
        public int DetachCount;
        public int EndCount;
        public void BeginCast(SkillCastSession session) { }
        public void DetachAnimation(in SkillCastId castId) => DetachCount++;
        public void EndCast(in SkillCastId castId) => EndCount++;
    }

    sealed class NoopFacing : ISkillFacingDriver
    {
        public void BeginCast(in SkillCastSnapshot snapshot) { }
        public void EndCast(in SkillCastId castId) { }
    }

    sealed class NoopVisual : ISkillVisualDirector
    {
        public void BeginCast(SkillCastSession session) { }
        public void DetachAnimation(in SkillCastId castId) { }
        public void EndCast(in SkillCastId castId) { }
    }
}