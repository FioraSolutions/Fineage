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
    const int ObjectIdB = 902829;
    const int TargetId = 902828;
    const int SkillA = 1177;
    const int SkillB = 1178;
    const int HitMs = 1500;
    const int CastTimeMs = 60000;
    const int TimeoutMs = 5000;

    SkillCastPipeline _pipeline;
    SkillCastResourceRegistry _resources;
    PipelineProjectileLaunchStub _projectiles;
    IProjectileManager _previousProjectiles;
    Action<float, Action> _previousDelayed;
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
        SkillCastPipelinePacketServices.Bind(_pipeline);
        _projectiles = new PipelineProjectileLaunchStub();
        _previousProjectiles = ProjectilePacketServices.Projectiles;
        ProjectilePacketServices.Bind(projectiles: _projectiles);
        _previousDelayed = InterludeSfxBridge.PlayDelayed;
        InterludeSfxBridge.PlayDelayed = null;
        SkillCastPipeline.TestDeliverSink = (_, skill, __, ___) => _deliveredSkills.Add(skill);
        CastLease.Clear();
        AnimChannel.Clear();
        SkillCastEndLedger.ClearAll();
    }

    [TearDown]
    public void TearDown()
    {
        InterludeSfxBridge.PlayDelayed = _previousDelayed;
        ProjectilePacketServices.Bind(projectiles: _previousProjectiles);
        SkillCastSound.ThrowVoiceStopSinkForTests = null;
        SkillCastPipeline.TestDeliverSink = null;
        _pipeline?.Clear();
        CastLease.Clear();
        AnimChannel.Clear();
        SkillCastEndLedger.ClearAll();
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

    static SkillTimelinePlan TimelineServerImpact(int skillId, bool animationContact = false, bool usesProjectile = false) =>
        new SkillTimelinePlan(
            skillId,
            1,
            new SkillReleasePlan(HitMs, HitMs, 0f),
            new SkillDeliveryPlan(SkillDeliveryShape.ServerImpact, true, animationContact, usesProjectile),
            new SkillTimeoutPolicy(TimeoutMs),
            MinimalPlan(skillId));

    MagicSkillUseDto Use(int casterId, int skillId)
    {
        var use = new MagicSkillUseDto();
        use.InitFromNet(casterId, TargetId, skillId, 1, HitMs, CastTimeMs, 0, 0, 0, 0, 0, 0, 0);
        return use;
    }

    AnimChannel.Handle HoldOf(int skillId) => _uses[skillId].CastHold;

    SkillCastSession StartSession(
        int casterId,
        ulong generation,
        int skillId,
        SkillTimelinePlan timeline,
        ISkillFacingDriver facing,
        ISkillVisualDirector visual)
    {
        MagicSkillUseDto use = Use(casterId, skillId);
        _uses[skillId] = use;
        SkillCastSession session = _pipeline.TestStartSession(
            SkillCastSnapshot.Capture(
                new SkillCastId(casterId, generation),
                use,
                new SkillActorProfile(new EntityHandle(casterId, 1), "MMagic", "dual", false),
                () => SkillCastTargetCapture.FromMagic(use, casterId)),
            timeline,
            facing,
            visual,
            use,
            Environment.TickCount);
        return session;
    }

    void Rows(int casterId, int skillId) =>
        _pipeline.OnSkillHitRows(EntityFor(casterId), skillId, 1, new[] { new Hit(TargetId, 10, 0) });

    PlayerEntity EntityFor(int casterId) =>
        casterId == ObjectId ? _caster : _spawned.Find(go => go.GetComponent<PlayerEntity>()?.Identity?.Id == casterId)
            ?.GetComponent<PlayerEntity>();

    void EndRunMoved(int casterId, int skillId, ulong generation)
    {
        AnimChannel.End(HoldOf(skillId));
        _pipeline.OnCastRunEnded(casterId, generation, skillId, SkillRunEnd.Moved);
    }

    void PresentationRelease(SkillCastSession session) =>
        _pipeline.NotifyLocalCastReleased(session.CastId.CasterObjectId, session.CastId.Generation, Environment.TickCount);

    void PlayReleaseTimer(SkillCastSession session)
    {
        SkillCastEndLedger.BindPipelineCast(session.CastId.CasterObjectId, session.CastId.Generation, session.Timeline.SkillId);
        LogAssert.ignoreFailingMessages = true;
        try
        {
            SkillCastSound.PlayReleaseForTests(session.CastId.CasterObjectId, _caster, "", "", "timer");
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
        }
    }

    GameObject LaunchTaggedProjectile(int casterId, ulong generation)
    {
        var orb = new GameObject("fin2827-stub-orb");
        _spawned.Add(orb);
        SkillCastVisualTag.Stamp(orb, casterId, generation);
        var target = new GameObject("fin2827-target").transform;
        _spawned.Add(target.gameObject);
        _projectiles.LaunchProjectile(orb, Vector3.zero, target, new ProjectileData { castGeneration = generation });
        return orb;
    }

    static void ClearLiveVisualHandles()
    {
        FieldInfo live = typeof(SkillCastProductionVisualDirector).GetField(
            "LiveByCastId", BindingFlags.NonPublic | BindingFlags.Static);
        if (live?.GetValue(null) is System.Collections.IDictionary dict)
            dict.Clear();
    }

    static int LiveVisualHandleCount()
    {
        FieldInfo live = typeof(SkillCastProductionVisualDirector).GetField(
            "LiveByCastId", BindingFlags.NonPublic | BindingFlags.Static);
        return live?.GetValue(null) is System.Collections.IDictionary dict ? dict.Count : 0;
    }

    [Test]
    public void Moved_rows_pending_releases_presentation_delivers_once_at_impact()
    {
        var visual = new RecordingVisual();
        var facing = new RecordingFacing();
        SkillCastSession session = StartSession(ObjectId, 1, SkillA, TimelineServerImpact(SkillA), facing, visual);
        Rows(ObjectId, SkillA);
        EndRunMoved(ObjectId, SkillA, 1);
        PresentationRelease(session);

        Assert.AreEqual(1, visual.DetachCount);
        Assert.AreEqual(1, visual.EndCount);
        Assert.AreEqual(1, facing.EndCount);
        Assert.IsFalse(_resources.IsHeld(session.CastId));
        Assert.IsFalse(session.Ended);
        Assert.AreEqual(1, _pipeline.BoundContextCount);

        _pipeline.NotifyProjectileImpact(ObjectId, 1UL, Environment.TickCount);
        CollectionAssert.AreEqual(new[] { SkillA }, _deliveredSkills);
        Assert.IsTrue(session.Ended);
        Assert.AreEqual(0, _pipeline.BoundContextCount);
        Assert.AreEqual(1, visual.EndCount);
    }

    [Test]
    public void Moved_rows_arrive_later_deliver_through_pipeline_not_fallback()
    {
        SkillCastSession session = StartSession(ObjectId, 1, SkillA, TimelineServerImpact(SkillA), new NoopFacing(), new NoopVisual());
        EndRunMoved(ObjectId, SkillA, 1);
        PresentationRelease(session);
        Assert.IsFalse(session.Ended);

        Rows(ObjectId, SkillA);
        Assert.AreEqual(0, _deliveredSkills.Count, "rows alone must not deliver before impact");
        _pipeline.NotifyProjectileImpact(ObjectId, 1UL, Environment.TickCount);
        CollectionAssert.AreEqual(new[] { SkillA }, _deliveredSkills);
        Assert.IsTrue(session.Ended);
    }

    [Test]
    public void Moved_then_same_skill_recast_old_and_new_rows_route_to_correct_casts()
    {
        SkillCastSession oldSession = StartSession(ObjectId, 1, SkillA, TimelineServerImpact(SkillA), new NoopFacing(), new NoopVisual());
        EndRunMoved(ObjectId, SkillA, 1);
        PresentationRelease(oldSession);
        SkillCastSession newSession = StartSession(ObjectId, 2, SkillA, TimelineServerImpact(SkillA), new NoopFacing(), new NoopVisual());

        Rows(ObjectId, SkillA);
        Assert.AreEqual(0, _deliveredSkills.Count, "rows must not deliver before impact");
        _pipeline.NotifyProjectileImpact(ObjectId, 1UL, Environment.TickCount);
        Assert.AreEqual(1, _deliveredSkills.Count);
        Assert.IsTrue(oldSession.Ended);
        Assert.IsFalse(newSession.Ended);

        _deliveredSkills.Clear();
        PresentationRelease(newSession);
        Rows(ObjectId, SkillA);
        Assert.AreEqual(0, _deliveredSkills.Count, "new cast rows must not deliver before impact");
        _pipeline.NotifyProjectileImpact(ObjectId, 2UL, Environment.TickCount);
        CollectionAssert.AreEqual(new[] { SkillA }, _deliveredSkills);
        Assert.IsTrue(newSession.Ended);
    }

    [Test]
    public void Preempted_replaced_cast_late_rows_still_deliver_to_old_cast()
    {
        SkillCastSession oldSession = StartSession(ObjectId, 1, SkillA, TimelineServerImpact(SkillA), new NoopFacing(), new NoopVisual());
        SkillCastSession newSession = StartSession(ObjectId, 2, SkillB, TimelineServerImpact(SkillB), new NoopFacing(), new NoopVisual());
        _pipeline.OnCastRunEnded(ObjectId, 1UL, SkillA, SkillRunEnd.Preempted);

        Rows(ObjectId, SkillA);
        _pipeline.NotifyProjectileImpact(ObjectId, 1UL, Environment.TickCount);
        CollectionAssert.AreEqual(new[] { SkillA }, _deliveredSkills);
        Assert.IsTrue(oldSession.Ended);
        Assert.IsFalse(newSession.Ended);
    }

    [Test]
    public void Moved_animation_contact_no_rows_gate_timeout_closes_cast()
    {
        var visual = new RecordingVisual();
        SkillCastSession session = StartSession(
            ObjectId, 1, SkillA, TimelineServerImpact(SkillA, animationContact: true), new NoopFacing(), visual);
        EndRunMoved(ObjectId, SkillA, 1);

        Assert.AreEqual(1, visual.EndCount);
        Assert.IsFalse(_resources.IsHeld(session.CastId));
        Assert.AreEqual(1, _pipeline.BoundContextCount);

        _pipeline.TickTimeouts(Environment.TickCount + HitMs + TimeoutMs + 1000);
        Assert.IsTrue(session.Ended);
        Assert.AreEqual(0, _pipeline.BoundContextCount);
    }

    [Test]
    public void Moved_server_impact_no_rows_pipeline_deadline_closes_and_next_cast_gets_rows()
    {
        SkillCastSession first = StartSession(ObjectId, 1, SkillA, TimelineServerImpact(SkillA), new NoopFacing(), new NoopVisual());
        EndRunMoved(ObjectId, SkillA, 1);
        Assert.IsTrue(_resources.IsHeld(first.CastId));

        int deadline = Environment.TickCount + HitMs + TimeoutMs + 500;
        _pipeline.TickTimeouts(deadline);
        Assert.IsTrue(first.Ended);
        Assert.AreEqual(0, _pipeline.BoundContextCount);

        SkillCastSession second = StartSession(ObjectId, 2, SkillA, TimelineServerImpact(SkillA), new NoopFacing(), new NoopVisual());
        PresentationRelease(second);
        Rows(ObjectId, SkillA);
        _pipeline.NotifyProjectileImpact(ObjectId, 2UL, Environment.TickCount);
        CollectionAssert.AreEqual(new[] { SkillA }, _deliveredSkills);
        Assert.IsTrue(second.Ended);
    }

    [Test]
    public void Moved_then_cancel_death_and_despawn_close_all_contexts()
    {
        SkillCastSession cancelSession = StartSession(ObjectId, 1, SkillA, TimelineServerImpact(SkillA), new NoopFacing(), new NoopVisual());
        Rows(ObjectId, SkillA);
        EndRunMoved(ObjectId, SkillA, 1);
        _pipeline.CancelCast(ObjectId, "test-cancel");
        Assert.AreEqual(0, _pipeline.BoundContextCount);

        SkillCastSession deadSession = StartSession(ObjectId, 2, SkillA, TimelineServerImpact(SkillA), new NoopFacing(), new NoopVisual());
        EndRunMoved(ObjectId, SkillA, 2);
        _pipeline.OnCastRunEnded(ObjectId, 2UL, SkillA, SkillRunEnd.Dead);
        Assert.AreEqual(0, _pipeline.BoundContextCount);

        SkillCastSession despawnSession = StartSession(ObjectIdB, 1, SkillB, TimelineServerImpact(SkillB), new NoopFacing(), new NoopVisual());
        EndRunMoved(ObjectIdB, SkillB, 1);
        _pipeline.CancelCast(ObjectIdB, SkillCastEndReason.Despawned, "pawn-destroyed");
        Assert.IsTrue(despawnSession.Ended);
        Assert.AreEqual(0, _pipeline.BoundContextCount);
    }

    [Test]
    public void Moved_endcast_teardown_does_not_destroy_unparented_projectile()
    {
        var root = new GameObject("fin2827-visual-root");
        var orb = new GameObject("fin2827-orb");
        _spawned.Add(root);
        _spawned.Add(orb);
        orb.transform.SetParent(root.transform, false);
        var director = new SkillCastProductionVisualDirector(null, null, null);
        SkillCastSession session = StartSession(ObjectId, 1, SkillA, TimelineServerImpact(SkillA), new NoopFacing(), director);
        SkillCastId castId = session.CastId;
        SkillCastVisualTag.StampTree(root, castId.CasterObjectId, castId.Generation);
        orb.transform.SetParent(null, true);
        InstallLiveVisualHandle(root, castId);

        PresentationRelease(session);
        EndRunMoved(ObjectId, SkillA, 1);
        Assert.AreEqual(0, LiveVisualHandleCount());
        Assert.IsTrue(orb != null && orb.activeSelf);
    }

    [Test]
    public void Moved_before_local_release_keeps_visual_until_play_release_and_launch()
    {
        var visual = new RecordingVisual();
        SkillCastSession session = StartSession(
            ObjectId, 1, SkillA, TimelineServerImpact(SkillA, usesProjectile: true), new NoopFacing(), visual);
        EndRunMoved(ObjectId, SkillA, 1);
        Assert.AreEqual(0, visual.EndCount, "VisualRoot must survive until PlayRelease + launch");
        Assert.AreEqual(1, visual.DetachCount);

        PlayReleaseTimer(session);
        Assert.AreEqual(0, visual.EndCount, "still waiting for projectile launch");
        LaunchTaggedProjectile(ObjectId, 1UL);
        Assert.AreEqual(1, visual.EndCount);
        Assert.AreEqual(1, _projectiles.LaunchCount);

        Rows(ObjectId, SkillA);
        Assert.AreEqual(0, _deliveredSkills.Count);
        _pipeline.NotifyProjectileImpact(ObjectId, 1UL, Environment.TickCount);
        Assert.AreEqual(1, _deliveredSkills.Count);
        Assert.IsTrue(session.Ended);
    }

    [Test]
    public void Moved_before_release_then_cancel_stops_cast_audio_and_blocks_delayed_release()
    {
        var stops = new List<int>();
        var delayed = new List<(float, Action)>();
        InterludeSfxBridge.PlayDelayed = (d, a) => delayed.Add((d, a));
        SkillCastSound.ThrowVoiceStopSinkForTests = id => stops.Add(id);
        SkillCastEndLedger.BindPipelineCast(ObjectId, 1UL, SkillA);
        SkillCastEndLedger.BeginAudioCast(ObjectId, 1, SkillA);

        SkillCastSession session = StartSession(ObjectId, 1, SkillA, TimelineServerImpact(SkillA), new NoopFacing(), new NoopVisual());
        Rows(ObjectId, SkillA);
        EndRunMoved(ObjectId, SkillA, 1);
        Assert.IsFalse(session.Ended);

        _pipeline.CancelCast(ObjectId, "moved-before-release-cancel");
        Assert.Contains(ObjectId, stops);
        Assert.IsTrue(SkillCastEndLedger.CurrentOf(ObjectId).Ended);

        PlayReleaseTimer(session);
        foreach ((float _, Action action) in delayed)
            action?.Invoke();
        Assert.AreEqual(0, _deliveredSkills.Count, "delayed release after cancel must not deliver hits");
    }

    [Test]
    public void Moved_on_caster_a_does_not_touch_caster_b_visual_with_same_generation()
    {
        var rootA = new GameObject("fin2827-root-a");
        var rootB = new GameObject("fin2827-root-b");
        _spawned.Add(rootA);
        _spawned.Add(rootB);
        SkillCastSession sessionA = StartSession(ObjectId, 1, SkillA, TimelineServerImpact(SkillA), new NoopFacing(), new SkillCastProductionVisualDirector(null, null, null));
        InstallLiveVisualHandle(rootA, sessionA.CastId);

        var goB = new GameObject("fin2827-caster-b");
        _spawned.Add(goB);
        goB.AddComponent<PlayerEntity>().Identity = new EntityIdentity { Id = ObjectIdB };
        SkillCastSession sessionB = StartSession(ObjectIdB, 1, SkillB, TimelineServerImpact(SkillB), new NoopFacing(), new SkillCastProductionVisualDirector(null, null, null));
        InstallLiveVisualHandle(rootB, sessionB.CastId);
        Assert.AreEqual(2, LiveVisualHandleCount());

        Rows(ObjectId, SkillA);
        PresentationRelease(sessionA);
        EndRunMoved(ObjectId, SkillA, 1);
        Assert.AreEqual(1, LiveVisualHandleCount(), "caster B visual handle must survive");
        Assert.IsTrue(HasLiveVisualHandle(sessionB.CastId));
        Assert.IsFalse(sessionB.Ended);
    }

    static bool HasLiveVisualHandle(SkillCastId castId)
    {
        FieldInfo live = typeof(SkillCastProductionVisualDirector).GetField(
            "LiveByCastId", BindingFlags.NonPublic | BindingFlags.Static);
        return live?.GetValue(null) is System.Collections.IDictionary dict && dict.Contains(castId);
    }

    static void InstallLiveVisualHandle(GameObject root, SkillCastId castId)
    {
        FieldInfo liveField = typeof(SkillCastProductionVisualDirector).GetField(
            "LiveByCastId", BindingFlags.NonPublic | BindingFlags.Static);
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
        dict.GetType().GetMethod("set_Item").Invoke(dict, new object[] { castId, handle });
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

    sealed class PipelineProjectileLaunchStub : IProjectileManager
    {
        public int LaunchCount;
#pragma warning disable CS0067
        public event Action<GameObject, Transform, Vector3, Vector3, int> OnHitMonster;
        public event Action<GameObject, Transform, Vector3, Vector3, int> OnHitEffectProjectile;
        public event Action<Transform, Transform, Vector3, Vector3> OnHitCollider;
#pragma warning restore CS0067

        public int LaunchProjectile(GameObject readyProjectile, Vector3 startPos, Transform target, ProjectileData settings = null, float offset = 0.3f)
        {
            LaunchCount++;
            ulong castGen = settings != null && settings.castGeneration != 0
                ? settings.castGeneration
                : SkillCastVisualTag.GenerationOf(readyProjectile, 0);
            int casterId = 0;
            SkillCastVisualTag tag = readyProjectile != null
                ? readyProjectile.GetComponent<SkillCastVisualTag>()
                : null;
            if (tag != null)
                casterId = tag.CasterObjectId;
            if (castGen != 0 && casterId > 0)
                SkillCastPipelinePacketServices.Pipeline?.NotifyLocalProjectileLaunched(casterId, castGen);
            return LaunchCount;
        }

        public void StopProjectile(int projectileId) { }
        public void StopAllProjectilesForAttacker(int attackerEntityId) { }
        public bool HasInboundToward(Entity target) => false;
    }
}