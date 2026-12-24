using System;
using System.Collections;
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2739: mage cast-end (hands-up) must not replay when the motion graph chains CastMid → CastEnd → MagicShot.
/// </summary>
public sealed class CastEndPhaseRepeat2739EditModeTests
{
    const int ObjectId = 9002739;
    const int RemoteObjectId = 9002740;
    const int WindStrike = 1177;
    const int HitMs = 4000;
    const int CastTimeMs = 60000;
    const float RunWaitSeconds = 8f;

    static readonly string[] WindStrikeCycle = { "CastMid", "CastEnd", "MagicShot" };

    sealed class SteppedClock : IAnimationClock
    {
        public float Now { get; private set; }
        public void Advance(float seconds) => Now += seconds;
    }

    const BindingFlags StaticNonPublic = BindingFlags.NonPublic | BindingFlags.Static;
    const BindingFlags InstanceNonPublic = BindingFlags.NonPublic | BindingFlags.Instance;
    static readonly FieldInfo ControllerGameWorldField =
        typeof(ControllerPacketServices).GetField("_gameWorld", StaticNonPublic);
    static readonly FieldInfo WorldEntitiesField =
        typeof(World).GetField("_entities", InstanceNonPublic);

    SteppedClock _clock;
    WorldEntityRegistry<Entity> _castEntityRegistry;
    IAnimationManager _previousAnimations;
    PlayerEntity _previousPlayer;
    World _previousGameWorld;
    GameObject _editModeWorldGo;
    World _editModeWorld;
    GameObject _playerGo;
    SkillPlanRealTiming _fixture;

    int _phaseFinishCount;

    [OneTimeSetUp]
    public void BindSkillgrp() => EditModeSkillgrp.Bind();

    [SetUp]
    public void SetUp()
    {
        _phaseFinishCount = 0;
#if UNITY_INCLUDE_TESTS
        AnimationManager.EditModeMagicPhaseFinished = (_, __) => _phaseFinishCount++;
#endif

        _clock = new SteppedClock();
        _previousGameWorld = ControllerPacketServices.GameWorld;
        _fixture = new SkillPlanRealTiming(ObjectId, "MMagic", _clock);
        EnsureMotionPipelineRig(Body);
        _previousAnimations = AnimationPacketServices.Animations;
        AnimationPacketServices.Bind(animations: _fixture.Manager);
        _previousPlayer = DomainPacketServices.LocalPlayer;
        _playerGo = new GameObject("Cast2739Local");
        PlayerEntity local = _playerGo.AddComponent<PlayerEntity>();
        local.Identity = new EntityIdentity { Id = ObjectId };
        DomainPacketServices.Bind(local);
        AnimChannel.Clear();
        CastLease.Clear();
        Body.EditModeResetCrossFadeCount();
    }

    [TearDown]
    public void TearDown()
    {
#if UNITY_INCLUDE_TESTS
        AnimationManager.EditModeMagicPhaseFinished = null;
#endif
        AnimationPacketServices.Bind(animations: _previousAnimations);
        DomainPacketServices.Bind(_previousPlayer);
        if (_editModeWorldGo != null)
            UnityEngine.Object.DestroyImmediate(_editModeWorldGo);
        _editModeWorldGo = null;
        _editModeWorld = null;
        _castEntityRegistry = null;
        RestoreControllerGameWorld(_previousGameWorld);
        if (_playerGo != null)
            UnityEngine.Object.DestroyImmediate(_playerGo);
        _fixture?.Dispose();
        _clock = null;
        _fixture = null;
        AnimChannel.Clear();
        CastLease.Clear();
    }

    BaseAnimationController Body =>
        (BaseAnimationController)_fixture.Manager.GetRegisteredController(ObjectId);

    SkillExecutionPlan WindStrikePlan()
    {
        MagicSkillUseDto use = _fixture.Use(WindStrike, HitMs, CastTimeMs, 0, 1);
        return _fixture.Build(use, SkillPlanKind.Magic, WindStrikeCycle, null);
    }

    void Advance(BaseAnimationController body, float seconds)
    {
        _clock?.Advance(seconds);
        body.EvaluateMotionGraph(seconds);
    }

    /// <summary>
    /// <see cref="EntityActionSkill.ResolveCastData"/> reads the pawn via <see cref="ControllerPacketServices.GameWorld"/>,
    /// not the animation manager. Remote inline fixtures bind <c>DomainPacketServices</c> null so register cast data here.
    /// </summary>
    void RegisterCastEntityInWorld(PlayerEntity entity)
    {
        if (_editModeWorld == null)
        {
            _castEntityRegistry = new WorldEntityRegistry<Entity>();
            _editModeWorldGo = new GameObject("Cast2739EditModeWorld");
            _editModeWorld = _editModeWorldGo.AddComponent<World>();
            Assert.IsNotNull(WorldEntitiesField, "World._entities for EditMode cast lookup");
            WorldEntitiesField.SetValue(_editModeWorld, _castEntityRegistry);
            ControllerPacketServices.Bind(gameWorld: _editModeWorld);
        }

        _castEntityRegistry.TryRegisterUser(entity.Identity.Id, entity);
    }

    /// <summary>
    /// <see cref="ControllerPacketServices.Bind"/> ignores null; tests must clear a destroyed world explicitly.
    /// </summary>
    static void RestoreControllerGameWorld(World world)
    {
        Assert.IsNotNull(ControllerGameWorldField, "ControllerPacketServices._gameWorld for EditMode cleanup");
        ControllerGameWorldField.SetValue(null, world);
    }

    /// <summary>
    /// MotionBoneScale.BindBones needs at least one child bone; SkillPlanRealTiming builds only a generic
    /// avatar root (same gap as SharedMotionPipelineEditModeTests / SkillRunLifecycleEditModeTests).
    /// Call before the first cast graph bind on this pawn.
    /// </summary>
    static void EnsureMotionPipelineRig(BaseAnimationController body)
    {
        Animator animator = body.GetComponent<Animator>();
        Assert.IsNotNull(animator, "motion rig: pawn has no Animator");
        Transform root = animator.transform;
        if (root.Find("Bone") == null)
        {
            var bone = new GameObject("Bone");
            bone.transform.SetParent(root, false);
        }
    }

    IEnumerator WaitUntilCastOverlayReleased(BaseAnimationController body, float maxSeconds = 2f)
    {
        float deadline = Time.realtimeSinceStartup + maxSeconds;
        while ((body.IsCastClipActive || body.CastOverlayMixerWeight > 0.01f)
               && Time.realtimeSinceStartup < deadline)
        {
            Advance(body, 0.08f);
            yield return null;
        }
    }

    static IEnumerator Settle(Task task)
    {
        float deadline = Time.realtimeSinceStartup + 8f;
        while (!task.IsCompleted && Time.realtimeSinceStartup < deadline)
            yield return null;

        Assert.IsTrue(task.IsCompleted, "skill run did not finish");
        Assert.IsFalse(task.IsFaulted, "skill run must not fault: " + (task.Exception?.GetBaseException().Message ?? ""));
        Assert.IsFalse(task.IsCanceled, "skill run must not cancel the task");
    }

    static bool IsCastEndPhase(IAnimationManager manager, int objectId)
    {
        return manager.TryGetLivePhase(objectId, out SkillPlanPhase phase) == RunPhaseSpeedStatus.Found
            && phase.Trigger != null
            && phase.Trigger.StartsWith("CastEnd", StringComparison.Ordinal);
    }

    IEnumerator WaitForRun(Task run, BaseAnimationController body, string label)
    {
        float deadline = Time.realtimeSinceStartup + RunWaitSeconds;
        while (!run.IsCompleted && Time.realtimeSinceStartup < deadline)
        {
            Advance(body, 0.08f);
            yield return null;
        }

        Assert.IsTrue(run.IsCompleted, label + ": skill run did not finish within " + RunWaitSeconds + "s");
        yield return Settle(run);
    }

    static PlayerOverriddenMagicAtk CreateSmb(string parameter, int stateIndex, bool finalShot = false)
    {
        var smb = ScriptableObject.CreateInstance<PlayerOverriddenMagicAtk>();
        smb.parameterName = parameter;
        smb.stateIndex = stateIndex;
        smb.isFinalShotState = finalShot;
        return smb;
    }

    static void SetField(object target, string name, object value)
    {
        FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, "field " + name);
        field.SetValue(target, value);
    }

    [Test]
    public void AnimChannel_IsHeldBy_is_per_object_id_not_local_only()
    {
        var hero = new EntityHandle(100, 1);
        var remote = new EntityHandle(200, 1);
        AnimChannel.Clear();
        try
        {
            AnimChannel.Handle heroHold = AnimChannel.Begin(AnimChannel.Kind.Cast, hero);
            Assert.IsTrue(AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, 100));
            Assert.IsFalse(AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, 200));

            AnimChannel.Handle remoteHold = AnimChannel.Begin(AnimChannel.Kind.Cast, remote);
            Assert.IsTrue(AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, 200));
            Assert.IsTrue(AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, 100));

            AnimChannel.End(heroHold);
            Assert.IsFalse(AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, 100));
            Assert.IsTrue(AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, 200));
        }
        finally
        {
            AnimChannel.Clear();
        }
    }

    /// <summary>
    /// Confirm A: mid-chain phases use zero stance-exit overlay blend; no base crossfade; overlay does not hold a long blend-out.
    /// Reverts if CastClipPlayable reintroduces mid-chain stance blend-out or crossfade.
    /// </summary>
    [UnityTest]
    public IEnumerator Magic_three_phase_cast_overlay_weight_stays_continuous()
    {
        SkillExecutionPlan plan = WindStrikePlan();
        _fixture.Caster.ApplyCastTiming(plan.SkillId, plan.Timing);
        AnimChannel.Handle hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        Task run = new SkillAnimationRunner().Run(plan.WithCastHold(hold), ObjectId, _fixture.Manager, (_, __) => { });

        float minOverlay = 1f;
        bool castMidBlendInDone = false;
        bool magicShotSeen = false;
        float deadline = Time.realtimeSinceStartup + RunWaitSeconds;
        while (!run.IsCompleted && Time.realtimeSinceStartup < deadline)
        {
            if (_fixture.Manager.TryGetLivePhase(ObjectId, out SkillPlanPhase live) == RunPhaseSpeedStatus.Found)
            {
                if (live.Trigger != null && live.Trigger.StartsWith("MagicShot", StringComparison.Ordinal))
                    magicShotSeen = true;

                if (live.Index < plan.Phases.Count - 1)
                {
                    Assert.IsFalse(Body.IsBlendingOut,
                        "non-final phase " + live.Trigger + " must not run a stance-exit overlay blend-out");
                    if (live.Trigger != null && live.Trigger.StartsWith("CastMid", StringComparison.Ordinal)
                        && Body.CastOverlayMixerWeight >= 0.99f)
                    {
                        castMidBlendInDone = true;
                    }
                }
            }

            if (castMidBlendInDone && !magicShotSeen)
            {
                RunPhaseSpeedStatus liveStatus = _fixture.Manager.TryGetLivePhase(ObjectId, out SkillPlanPhase handoffLive);
                bool beforeMagicShot = liveStatus != RunPhaseSpeedStatus.Found
                    || handoffLive.Trigger == null
                    || !handoffLive.Trigger.StartsWith("MagicShot", StringComparison.Ordinal);
                if (beforeMagicShot)
                    minOverlay = Math.Min(minOverlay, Body.CastOverlayMixerWeight);
            }

            Advance(Body, 0.08f);
            yield return null;
        }

        Assert.IsTrue(run.IsCompleted, "Wind Strike cast must finish within " + RunWaitSeconds + "s");
        Assert.AreEqual(0, Body.EditModeCrossFadeInFixedTimeCount,
            "local hero must not get base-layer stance crossfade between cast phases");
        Assert.IsTrue(castMidBlendInDone, "precondition: CastMid overlay reached full weight");
        Assert.Greater(minOverlay, 0.9f,
            "overlay weight must stay high from end of CastMid through CastEnd until MagicShot (zero-gap handoff)");
        yield return Settle(run);
    }

    /// <summary>Wind Strike: three phase finishes and one run completion. Reverts if phase chain breaks.</summary>
    [UnityTest]
    public IEnumerator Magic_three_phase_cast_completes_three_phases_once()
    {
        SkillExecutionPlan plan = WindStrikePlan();
        _fixture.Caster.ApplyCastTiming(plan.SkillId, plan.Timing);
        AnimChannel.Handle hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        int runCompletions = 0;
        _phaseFinishCount = 0;
        Task run = new SkillAnimationRunner().Run(plan.WithCastHold(hold), ObjectId, _fixture.Manager,
            (_, __) => runCompletions++);

        for (int phase = 0; phase < 3; phase++)
        {
            Assert.IsFalse(run.IsCompleted, "precondition: phase " + phase + " is still playing");
            Assert.IsTrue(MagicCastMotionOwnership.CastGraphOwnsPhases(ObjectId));
            Assert.IsTrue(Body.IsCastClipActive, "phase " + phase + " plays on the overlay graph");
            Advance(Body, phase + 2f);
            yield return null;
        }

        yield return Settle(run);
        Assert.AreEqual(3, _phaseFinishCount, "each cast override phase must finish exactly once");
        Assert.AreEqual(1, runCompletions, "the cast run must complete exactly once");
        Assert.IsFalse(AnimChannel.IsHeld(AnimChannel.Kind.Cast), "cast channel released at run exit");
    }

    /// <summary>
    /// Remote caster gets exactly one base-layer stance crossfade on the final MagicShot (_finalShot), not mid-chain.
    /// </summary>
    [UnityTest]
    public IEnumerator Remote_caster_crossfades_stance_once_after_final_shot()
    {
        using SkillPlanRealTiming remoteFixture = new SkillPlanRealTiming(RemoteObjectId, "MMagic", _clock);
        AnimationPacketServices.Bind(animations: remoteFixture.Manager);
        DomainPacketServices.Bind(null);

        var remoteBody = (BaseAnimationController)remoteFixture.Manager.GetRegisteredController(RemoteObjectId);
        EnsureMotionPipelineRig(remoteBody);
        remoteBody.EditModeResetCrossFadeCount();

        MagicSkillUseDto use = remoteFixture.Use(WindStrike, HitMs, CastTimeMs, 0, 1);
        SkillExecutionPlan plan = remoteFixture.Build(use, SkillPlanKind.Magic, WindStrikeCycle, null);
        remoteFixture.Caster.ApplyCastTiming(plan.SkillId, plan.Timing);
        RegisterCastEntityInWorld(remoteFixture.Caster);
        AnimChannel.Handle hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(RemoteObjectId, 1));
        Task run = new SkillAnimationRunner().Run(plan.WithCastHold(hold), RemoteObjectId, remoteFixture.Manager, (_, __) => { });

        yield return WaitForRun(run, remoteBody, "remote Wind Strike");
        Assert.AreEqual(1, remoteBody.EditModeCrossFadeInFixedTimeCount,
            "remote pawn stance crossfade runs once on the final shot (_finalShot), not between CastMid/CastEnd");

        AnimationPacketServices.Bind(animations: _fixture.Manager);
        DomainPacketServices.Bind(_playerGo != null ? _playerGo.GetComponent<PlayerEntity>() : _previousPlayer);
    }

    /// <summary>
    /// Real SMB: graph-owned visit must block stale fields after cancel. Reverts PlayerOverriddenMagicAtk latch fix.
    /// </summary>
    [UnityTest]
    public IEnumerator Smb_graph_owned_visit_blocks_stale_finish_after_cancel()
    {
        SkillExecutionPlan plan = WindStrikePlan();
        _fixture.Caster.ApplyCastTiming(plan.SkillId, plan.Timing);
        AnimChannel.Handle hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        Task run = new SkillAnimationRunner().Run(plan.WithCastHold(hold), ObjectId, _fixture.Manager, (_, __) => { });
        yield return null;

        PlayerOverriddenMagicAtk smb = CreateSmb("CastEnd", 1);
        _phaseFinishCount = 0;
        smb.OnStateEnter(Body.GetComponent<Animator>(), default, 0);
        Assert.IsTrue((bool)GetField(smb, "_graphOwnedVisit")!);

        MagicSkillPresentation.CancelCastChannel(ObjectId, "test");
        yield return null;

        SetField(smb, "_phaseFinished", false);
        SetField(smb, "_stateEnterTime", Time.time - 120f);
        SetField(smb, "_clipLengthAtEnter", 0.25f);
        SetField(smb, "_castData", null);

        int before = _phaseFinishCount;
        smb.OnStateUpdate(Body.GetComponent<Animator>(), default, 0);
        Assert.AreEqual(before, _phaseFinishCount, "stale SMB state must not finish a phase after graph-owned cancel");

        smb.OnStateExit(Body.GetComponent<Animator>(), default, 0);
        yield return Settle(run);
    }

    /// <summary>
    /// Real SMB still drives phase finish when the motion graph is not bound (legacy animator path).
    /// </summary>
    [Test]
    public void Smb_completes_phase_when_motion_graph_does_not_own()
    {
        SkillExecutionPlan plan = WindStrikePlan();
        _fixture.Caster.ApplyCastTiming(plan.SkillId, plan.Timing);
        Assert.IsFalse(MagicCastMotionOwnership.CastGraphOwnsPhases(ObjectId));

        _phaseFinishCount = 0;
        PlayerOverriddenMagicAtk smb = CreateSmb("CastEnd", 1);
        Animator animator = Body.GetComponent<Animator>();
        smb.OnStateEnter(animator, default, 0);
        SetField(smb, "_stateEnterTime", Time.time - 10f);
        SetField(smb, "_clipLengthAtEnter", 0.25f);

        smb.OnStateUpdate(animator, default, 0);
        Assert.AreEqual(1, _phaseFinishCount, "SMB must still notify phase finish without the cast graph");
    }

    [UnityTest]
    public IEnumerator Smb_duplicate_notify_ignored_while_motion_graph_owns_the_cast()
    {
        SkillExecutionPlan plan = WindStrikePlan();
        AnimChannel.Handle hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        Task run = new SkillAnimationRunner().Run(plan.WithCastHold(hold), ObjectId, _fixture.Manager, (_, __) => { });
        yield return null;

        PhaseToken live = _fixture.Manager.CapturePlaybackToken(ObjectId);
        Assert.IsTrue(live.IsValid);

        PhaseToken fakeEnter = _fixture.Manager.RecordStateEnter(ObjectId, "CastEnd");
        _fixture.Manager.NotifyMagicPhaseFinished(fakeEnter, "MagicShot");
        yield return null;
        Assert.IsTrue(live.SamePlayback(_fixture.Manager.CapturePlaybackToken(ObjectId)),
            "orphan SMB notify must not complete the live phase token");

        MagicSkillPresentation.CancelCastChannel(ObjectId, "test");
        yield return Settle(run);
    }

    [UnityTest]
    public IEnumerator Cancel_during_cast_end_phase_ends_run_once()
    {
        SkillExecutionPlan plan = WindStrikePlan();
        AnimChannel.Handle hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        var ends = new System.Collections.Generic.List<SkillRunEnd>();
        Task run = new SkillAnimationRunner().Run(plan.WithCastHold(hold), ObjectId, _fixture.Manager,
            (end, _) => ends.Add(end));

        float cancelDeadline = Time.realtimeSinceStartup + RunWaitSeconds;
        while (!IsCastEndPhase(_fixture.Manager, ObjectId) && !run.IsCompleted && Time.realtimeSinceStartup < cancelDeadline)
        {
            Advance(Body, 0.25f);
            yield return null;
        }

        Assert.IsTrue(Time.realtimeSinceStartup < cancelDeadline, "timed out waiting for CastEnd phase");

        Assert.IsTrue(IsCastEndPhase(_fixture.Manager, ObjectId), "precondition: cancel lands on CastEnd");
        Assert.IsTrue(MagicCastMotionOwnership.CastGraphOwnsPhases(ObjectId));

        MagicSkillPresentation.CancelCastChannel(ObjectId, "movement-interrupt");
        yield return Settle(run);
        yield return WaitUntilCastOverlayReleased(Body);
        CollectionAssert.AreEqual(new[] { SkillRunEnd.Cancelled }, ends);
        Assert.IsFalse(MagicCastMotionOwnership.CastGraphOwnsPhases(ObjectId));
        Assert.IsFalse(Body.IsCastClipActive, "cancel must release the cast overlay clip");
    }

    [UnityTest]
    public IEnumerator Back_to_back_casts_preempt_first_run_exactly()
    {
        SkillExecutionPlan plan = WindStrikePlan();
        AnimChannel.Handle hold1 = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        var ends = new System.Collections.Generic.List<SkillRunEnd>();
        Task first = new SkillAnimationRunner().Run(plan.WithCastHold(hold1), ObjectId, _fixture.Manager,
            (end, _) => ends.Add(end));
        Advance(Body, 4f);
        yield return null;

        AnimChannel.Handle hold2 = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        Task second = new SkillAnimationRunner().Run(plan.WithCastHold(hold2), ObjectId, _fixture.Manager, (_, __) => { });
        yield return null;

        MagicSkillPresentation.CancelCastChannel(ObjectId, "test-second");
        yield return Settle(second);
        yield return Settle(first);

        CollectionAssert.AreEqual(new[] { SkillRunEnd.Preempted }, ends, "only the first run is preempted");
    }

    /// <summary>Graph-owned visit must not skip animator.speed reset on MagicShot exit (#2739 review).</summary>
    [Test]
    public void Smb_resets_animator_speed_on_exit_even_when_graph_owned_visit()
    {
        PlayerOverriddenMagicAtk smb = CreateSmb("MagicShot", 2, finalShot: true);
        Animator animator = Body.GetComponent<Animator>();
        AnimPlayback.SetAnimatorSpeed(animator, 1.85f);
        SetField(smb, "_graphOwnedVisit", true);

        smb.OnStateExit(animator, default, 0);

        Assert.AreEqual(1f, animator.speed, 0.001f);
    }

    /// <summary>Single-phase magic plans mark the only phase as final (_finalShot) for blend-out / remote stance.</summary>
    [UnityTest]
    public IEnumerator Single_phase_cast_end_completes_as_final_plan_phase()
    {
        MagicSkillUseDto use = _fixture.Use(WindStrike, HitMs, CastTimeMs, 0, 1);
        SkillExecutionPlan plan = _fixture.Build(use, SkillPlanKind.Magic, new[] { "CastEnd" }, null);
        Assert.AreEqual(1, plan.Phases.Count);
        _fixture.Caster.ApplyCastTiming(plan.SkillId, plan.Timing);
        AnimChannel.Handle hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        _phaseFinishCount = 0;
        Task run = new SkillAnimationRunner().Run(plan.WithCastHold(hold), ObjectId, _fixture.Manager, (_, __) => { });
        yield return WaitForRun(run, Body, "single CastEnd local");
        Assert.AreEqual(1, _phaseFinishCount);
        Assert.AreEqual(1, Body.EditModeCrossFadeInFixedTimeCount,
            "local single-phase CastEnd is a final non-MagicShot phase and crossfades stance once");
    }

    [UnityTest]
    public IEnumerator Single_phase_remote_cast_crossfades_stance_once_at_run_end()
    {
        const int remoteId = 9002741;
        using SkillPlanRealTiming remoteFixture = new SkillPlanRealTiming(remoteId, "MMagic", _clock);
        AnimationPacketServices.Bind(animations: remoteFixture.Manager);
        DomainPacketServices.Bind(null);

        var remoteBody = (BaseAnimationController)remoteFixture.Manager.GetRegisteredController(remoteId);
        EnsureMotionPipelineRig(remoteBody);
        remoteBody.EditModeResetCrossFadeCount();

        MagicSkillUseDto use = remoteFixture.Use(WindStrike, HitMs, CastTimeMs, 0, 1);
        SkillExecutionPlan plan = remoteFixture.Build(use, SkillPlanKind.Magic, new[] { "CastEnd" }, null);
        remoteFixture.Caster.ApplyCastTiming(plan.SkillId, plan.Timing);
        RegisterCastEntityInWorld(remoteFixture.Caster);
        AnimChannel.Handle hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(remoteId, 1));
        Task run = new SkillAnimationRunner().Run(plan.WithCastHold(hold), remoteId, remoteFixture.Manager, (_, __) => { });
        yield return WaitForRun(run, remoteBody, "single CastEnd remote");

        Assert.AreEqual(1, remoteBody.EditModeCrossFadeInFixedTimeCount,
            "the only plan phase is final: remote stance crossfade runs once at run end");

        AnimationPacketServices.Bind(animations: _fixture.Manager);
        DomainPacketServices.Bind(_playerGo != null ? _playerGo.GetComponent<PlayerEntity>() : _previousPlayer);
    }

    static SkillBodyProfile FighterOneHandBody(SkillPlanRealTiming fixture, int objectId)
    {
        IAnimationManager manager = fixture.Manager;
        string race = manager.GetRegisteredController(objectId).GetAnimatorName();
        return new SkillBodyProfile(
            new EntityHandle(objectId, 1), race, "1HS",
            s => manager.GetRegisteredController(objectId).GetAnimator().HasState(0, Animator.StringToHash(s)),
            s => SkillAnimationDatabase.GetSpAtkCombatClip(s, race),
            new SkillAnimationMissLog(new UnityConsoleMissSink()));
    }

    /// <summary>CastMid hands off to SpAtk07 on the same cast graph; run ends with overlay cleared.</summary>
    [UnityTest]
    public IEnumerator Mixed_cast_mid_to_spatk07_spatk_takes_over_on_cast_graph()
    {
        const int fighterId = 9002743;
        using SkillPlanRealTiming fighterFixture = new SkillPlanRealTiming(fighterId, "MFighter", "dual", _clock);
        AnimationPacketServices.Bind(animations: fighterFixture.Manager);
        DomainPacketServices.Bind(fighterFixture.Caster);

        var body = (BaseAnimationController)fighterFixture.Manager.GetRegisteredController(fighterId);
        EnsureMotionPipelineRig(body);
        body.EditModeResetCrossFadeCount();

        MagicSkillUseDto use = fighterFixture.Use(5, HitMs, CastTimeMs, 0, 1);
        SkillExecutionPlan plan = fighterFixture.Build(
            use, SkillPlanKind.Physical, new[] { "CastMid", "SpAtk07" }, () => fighterFixture.Manager.BodyProfileOf(fighterId));
        Assert.AreEqual(2, plan.Phases.Count);
        fighterFixture.Caster.ApplyCastTiming(plan.SkillId, plan.Timing);
        AnimChannel.Handle hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(fighterId, 1));
        _phaseFinishCount = 0;
        Task run = new SkillAnimationRunner().Run(plan.WithCastHold(hold), fighterId, fighterFixture.Manager, (_, __) => { });

        bool spatkOwnsOverlay = false;
        float deadline = Time.realtimeSinceStartup + RunWaitSeconds;
        while (!run.IsCompleted && Time.realtimeSinceStartup < deadline)
        {
            if (_phaseFinishCount >= 1 && body.IsCastClipActive)
                spatkOwnsOverlay = true;

            Advance(body, 0.08f);
            yield return null;
        }

        Assert.IsTrue(run.IsCompleted, "mixed CastMid→SpAtk07 run must finish");
        Assert.IsTrue(spatkOwnsOverlay, "SpAtk07 must replace CastMid on the cast overlay graph");
        Assert.AreEqual(2, _phaseFinishCount, "CastMid and SpAtk07 each finish exactly once");
        yield return WaitUntilCastOverlayReleased(body);
        Assert.IsFalse(body.IsCastClipActive, "overlay inactive after the run completes");

        AnimationPacketServices.Bind(animations: _fixture.Manager);
        DomainPacketServices.Bind(_playerGo != null ? _playerGo.GetComponent<PlayerEntity>() : _previousPlayer);
    }

    /// <summary>Non-final CastMid with no cast-graph follow-up must release the overlay cleanly.</summary>
    [UnityTest]
    public IEnumerator Cast_mid_releases_overlay_when_next_phase_does_not_use_cast_graph()
    {
        const int fighterId = 9002744;
        using SkillPlanRealTiming fighterFixture = new SkillPlanRealTiming(fighterId, "MFighter", "1HS", _clock);
        AnimationPacketServices.Bind(animations: fighterFixture.Manager);
        DomainPacketServices.Bind(fighterFixture.Caster);

        var body = (BaseAnimationController)fighterFixture.Manager.GetRegisteredController(fighterId);
        EnsureMotionPipelineRig(body);
        MagicSkillUseDto use = fighterFixture.Use(5, HitMs, CastTimeMs, 0, 1);
        SkillExecutionPlan plan = fighterFixture.Build(
            use, SkillPlanKind.Physical, new[] { "CastMid", "SpAtk08" }, () => FighterOneHandBody(fighterFixture, fighterId));
        Assert.AreEqual(2, plan.Phases.Count);
        Assert.IsTrue(plan.Phases[1].Combat?.IsUnplayable == true, "SpAtk08_1HS is unplayable on MFighter");
        fighterFixture.Caster.ApplyCastTiming(plan.SkillId, plan.Timing);
        AnimChannel.Handle hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(fighterId, 1));
        _phaseFinishCount = 0;
        Task run = new SkillAnimationRunner().Run(plan.WithCastHold(hold), fighterId, fighterFixture.Manager, (_, __) => { });

        float deadline = Time.realtimeSinceStartup + RunWaitSeconds;
        while ((!run.IsCompleted || body.IsCastClipActive || body.CastOverlayMixerWeight > 0.01f)
               && Time.realtimeSinceStartup < deadline)
        {
            Advance(body, 0.08f);
            yield return null;
        }

        Assert.IsTrue(run.IsCompleted, "CastMid then unplayable follow-up must complete the run");
        Assert.IsTrue(_phaseFinishCount >= 1, "CastMid must notify phase finish once");
        Assert.AreEqual(1, _phaseFinishCount, "CastMid must not spam finishes while held");
        Assert.IsFalse(body.IsCastClipActive, "overlay must deactivate without a cast-graph follow-up TryPlay");
        Assert.LessOrEqual(body.CastOverlayMixerWeight, 0.01f, "overlay weight must fade to base layer");

        AnimationPacketServices.Bind(animations: _fixture.Manager);
        DomainPacketServices.Bind(_playerGo != null ? _playerGo.GetComponent<PlayerEntity>() : _previousPlayer);
    }

    static SkillExecutionPlan RebuildPlan(SkillExecutionPlan source, SkillPlanPhase[] phases)
    {
        var ctor = typeof(SkillExecutionPlan).GetConstructor(
            InstanceNonPublic,
            binder: null,
            new[]
            {
                typeof(int), typeof(int), typeof(SkillPlanKind), typeof(SkillPlanPhase[]), typeof(AnimChannel.Kind),
                typeof(SkillPlanTiming), typeof(SkillBodyProfile), typeof(AnimChannel.Handle), typeof(bool)
            },
            modifiers: null);
        Assert.IsNotNull(ctor, "SkillExecutionPlan internal ctor for broken-phase tests");
        return (SkillExecutionPlan)ctor.Invoke(new object[]
        {
            source.SkillId, source.Level, source.Kind, phases, source.Channel, source.Timing, source.Body,
            default(AnimChannel.Handle), false
        });
    }

    /// <summary>
    /// When the next cast-graph TryPlay never preempts (missing take), the held overlay still releases
    /// after <see cref="CastClipPlayable"/> handoff grace (#2739).
    /// </summary>
    [UnityTest]
    public IEnumerator Mid_chain_overlay_releases_after_handoff_grace_when_next_cast_try_play_fails()
    {
        MagicSkillUseDto use = _fixture.Use(WindStrike, HitMs, CastTimeMs, 0, 1);
        SkillExecutionPlan plan = _fixture.Build(use, SkillPlanKind.Magic, new[] { "CastMid", "CastEnd" }, null);
        var phases = new SkillPlanPhase[plan.Phases.Count];
        for (int i = 0; i < phases.Length; i++)
            phases[i] = plan.Phases[i];
        SkillPlanPhase second = phases[1];
        phases[1] = new SkillPlanPhase(
            second.Index, second.Playback, second.Trigger, "CastEndMissing_2739", second.FinishEvent,
            "CastEndMissing_2739", second.StateIndex, second.Speed);
        plan = RebuildPlan(plan, phases);

        LogAssert.Expect(
            LogType.Exception,
            new System.Text.RegularExpressions.Regex("\\[SkillAnimation\\] override clip missing.*CastEndMissing_2739"));
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("\\[SkillRun\\] run broken objectId=" + ObjectId));

        _phaseFinishCount = 0;
        _fixture.Caster.ApplyCastTiming(plan.SkillId, plan.Timing);
        AnimChannel.Handle hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        Task run = new SkillAnimationRunner().Run(plan.WithCastHold(hold), ObjectId, _fixture.Manager, (_, __) => { });

        float deadline = Time.realtimeSinceStartup + RunWaitSeconds;
        while (!run.IsCompleted && Time.realtimeSinceStartup < deadline)
        {
            Advance(Body, 0.05f);
            yield return null;
        }

        Assert.IsTrue(run.IsCompleted, "broken second phase must end the run, not hang");
        Assert.IsTrue(_phaseFinishCount >= 1, "CastMid must finish before the broken CastEnd phase");

        float advanced = 0f;
        const float graceReleaseBudget = 0.5f;
        while (Body.CastOverlayMixerWeight > 0.01f && advanced < graceReleaseBudget)
        {
            Advance(Body, 0.05f);
            advanced += 0.05f;
            yield return null;
        }

        Assert.LessOrEqual(Body.CastOverlayMixerWeight, 0.01f,
            "overlay must fade after handoff grace when TryPlay never preempts");
    }

    /// <summary>Local final SpAtk swing on the cast graph crossfades stance (not MagicShot / SwitchToIdle).</summary>
    [UnityTest]
    public IEnumerator Local_spatk_final_phase_on_cast_graph_crossfades_stance_once()
    {
        const int fighterId = 9002742;
        using SkillPlanRealTiming fighterFixture = new SkillPlanRealTiming(fighterId, "MFighter", "dual", _clock);
        AnimationPacketServices.Bind(animations: fighterFixture.Manager);
        DomainPacketServices.Bind(fighterFixture.Caster);

        var body = (BaseAnimationController)fighterFixture.Manager.GetRegisteredController(fighterId);
        EnsureMotionPipelineRig(body);
        body.EditModeResetCrossFadeCount();

        MagicSkillUseDto use = fighterFixture.Use(5, HitMs, CastTimeMs, 0, 1);
        SkillExecutionPlan plan = fighterFixture.Build(
            use, SkillPlanKind.Physical, new[] { "SpAtk07" }, () => fighterFixture.Manager.BodyProfileOf(fighterId));
        fighterFixture.Caster.ApplyCastTiming(plan.SkillId, plan.Timing);
        AnimChannel.Handle hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(fighterId, 1));
        Task run = new SkillAnimationRunner().Run(plan.WithCastHold(hold), fighterId, fighterFixture.Manager, (_, __) => { });

        yield return WaitForRun(run, body, "single SpAtk07 local");
        Assert.AreEqual(1, body.EditModeCrossFadeInFixedTimeCount,
            "local final SpAtkCombat phase on the cast graph crossfades stance once");

        AnimationPacketServices.Bind(animations: _fixture.Manager);
        DomainPacketServices.Bind(_playerGo != null ? _playerGo.GetComponent<PlayerEntity>() : _previousPlayer);
    }

    static object GetField(object target, string name) =>
        target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(target);
}