using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>#2809: locomotion must take the body from a live cast overlay without sliding in cast pose.</summary>
public sealed class MoveDuringCast2809EditModeTests
{
    const int ObjectId = 902809;
    const int RemoteObjectId = 902810;
    const int FighterObjectId = 902812;
    const int WindStrike = 1177;
    const int TripleSlash = 1;
    const int HitMs = 4000;
    const int TripleSlashHitMs = 1733;
    const int CastTimeMs = 60000;
    const float RunWaitSeconds = 8f;

    const BindingFlags InstanceNonPublic = BindingFlags.Instance | BindingFlags.NonPublic;

    static readonly string[] WindStrikeCycle = { "CastMid", "CastEnd", "MagicShot" };

    sealed class SteppedClock : IAnimationClock
    {
        public float Now { get; private set; }
        public void Advance(float seconds) => Now += seconds;
    }

    sealed class ActiveMoveStub : IMoveAllCharacters
    {
        readonly Dictionary<int, MovementData> _live = new Dictionary<int, MovementData>();

        public void Arm(Entity entity)
        {
            if (entity?.Identity == null)
                return;
            var target = new MovementTarget(entity.transform.position + Vector3.forward * 5f, 0.1f, true);
            _live[entity.Identity.Id] = new MovementData(entity, target, new L2PawnYaw());
        }

        public void AddMoveData(int id, MovementData data) => _live[id] = data;
        public void CancelMove(int objId) => _live.Remove(objId);
        public MovementData GetMove(int objId) => _live.TryGetValue(objId, out MovementData data) ? data : null;
        public bool IsMoving(int objId) => _live.ContainsKey(objId);
        public void Forget(int objId) => _live.Remove(objId);
        public void ReplayUserGait(int objId) { }
    }

    static readonly FieldInfo WorldEntitiesField = typeof(World).GetField(
        "_entities",
        BindingFlags.Instance | BindingFlags.NonPublic);

    GameObject _castWorldGo;
    World _castWorld;
    WorldEntityRegistry<Entity> _castEntityRegistry;
    World _previousControllerWorld;

    SteppedClock _clock;
    SkillPlanRealTiming _fixture;
    ActiveMoveStub _moves;
    IMoveAllCharacters _previousMoves;
    IAnimationManager _previousAnimations;
    PlayerEntity _previousPlayer;
    GameObject _playerGo;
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
        _fixture = new SkillPlanRealTiming(ObjectId, "MMagic", _clock);
        _moves = new ActiveMoveStub();
        _previousMoves = ControllerPacketServices.Moves;
        _previousAnimations = AnimationPacketServices.Animations;
        AnimationPacketServices.Bind(animations: _fixture.Manager);
        ControllerPacketServices.Bind(animations: _fixture.Manager, moves: _moves);

        _previousPlayer = DomainPacketServices.LocalPlayer;
        _playerGo = new GameObject("Cast2809Local");
        PlayerEntity local = _playerGo.AddComponent<PlayerEntity>();
        local.Identity = new EntityIdentity { Id = ObjectId };
        DomainPacketServices.Bind(local);
        EnsureMotionPipelineRig(Body);
        Body.EditModeResetCrossFadeCount();
        AnimChannel.Clear();
        CastLease.Clear();
    }

    [TearDown]
    public void TearDown()
    {
#if UNITY_INCLUDE_TESTS
        AnimationManager.EditModeMagicPhaseFinished = null;
#endif
        AnimationPacketServices.Bind(animations: _previousAnimations);
        ControllerPacketServices.Bind(animations: null, moves: _previousMoves);
        DomainPacketServices.Bind(_previousPlayer);
        if (_playerGo != null)
            UnityEngine.Object.DestroyImmediate(_playerGo);
        _fixture?.Dispose();
        _clock = null;
        _fixture = null;
        AnimChannel.Clear();
        CastLease.Clear();

        if (_castWorldGo != null)
        {
            if (_previousControllerWorld != null)
                ControllerPacketServices.Bind(gameWorld: _previousControllerWorld);
            else
                ControllerPacketServices.Bind(gameWorld: null);
            UnityEngine.Object.DestroyImmediate(_castWorldGo);
            _castWorldGo = null;
            _castWorld = null;
            _castEntityRegistry = null;
        }
    }

    /// <summary>
    /// <see cref="EntityActionSkill.RequireCastData"/> resolves the pawn through
    /// <see cref="ControllerPacketServices.GameWorld"/>, not the animation manager.
    /// </summary>
    void RegisterCastEntityInWorld(Entity entity)
    {
        if (entity?.Identity == null)
            return;
        if (_castWorld == null)
        {
            _previousControllerWorld = ControllerPacketServices.GameWorld;
            _castEntityRegistry = new WorldEntityRegistry<Entity>();
            _castWorldGo = new GameObject("Cast2809EditModeWorld");
            _castWorld = _castWorldGo.AddComponent<World>();
            WorldEntitiesField.SetValue(_castWorld, _castEntityRegistry);
            ControllerPacketServices.Bind(gameWorld: _castWorld);
        }

        _castEntityRegistry.TryRegisterUser(entity.Identity.Id, entity);
    }

    BaseAnimationController Body =>
        (BaseAnimationController)_fixture.Manager.GetRegisteredController(ObjectId);

    SkillExecutionPlan WindStrikePlan()
    {
        MagicSkillUseDto use = _fixture.Use(WindStrike, HitMs, CastTimeMs, 0, 1);
        return _fixture.Build(use, SkillPlanKind.Magic, WindStrikeCycle, null);
    }

    static void EnsureMotionPipelineRig(BaseAnimationController body) =>
        EditModeMotionPipelineHarness.EnsureBarePawnRig(body);

    void Advance(BaseAnimationController body, float seconds)
    {
        _clock.Advance(seconds);
        body.EvaluateMotionGraph(seconds);
    }

    static IEnumerator Settle(Task task)
    {
        float deadline = Time.realtimeSinceStartup + RunWaitSeconds;
        while (!task.IsCompleted && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.IsTrue(task.IsCompleted, "skill run must exit");
    }

    void ArmMove(Entity entity) => _moves.Arm(entity);

    /// <summary>Move during the final cast phase: overlay fades out and locomotion owns the base layer.</summary>
    [UnityTest]
    public IEnumerator Move_during_final_phase_releases_overlay_and_plays_locomotion()
    {
        SkillExecutionPlan plan = WindStrikePlan();
        _fixture.Caster.ApplyCastTiming(plan.SkillId, plan.Timing);
        AnimChannel.Handle hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        var ends = new List<SkillRunEnd>();
        Task run = new SkillAnimationRunner().Run(plan.WithCastHold(hold), ObjectId, _fixture.Manager,
            (end, _) => ends.Add(end));

        Advance(Body, 6f);
        yield return null;
        Assert.IsFalse(run.IsCompleted, "precondition: still in cast chain before move");

        ArmMove(_fixture.Caster);
        _fixture.Manager.PlayAnimation(ObjectId, AnimationNames.RUN.ToString(), true);
        Body.GetAnimator().Update(0.05f);

        float fadeBudget = RunWaitSeconds;
        while ((Body.CastOverlayMixerWeight > 0.01f || Body.IsCastClipActive) && fadeBudget > 0f)
        {
            Advance(Body, 0.05f);
            fadeBudget -= 0.05f;
            yield return null;
        }

        yield return Settle(run);
        CollectionAssert.AreEqual(new[] { SkillRunEnd.Moved }, ends);
        Assert.LessOrEqual(Body.CastOverlayMixerWeight, 0.01f);
        Assert.IsTrue(PlayerLocomotionCrossFade.IsAlreadyPlaying(Body, "run_Magic"));
    }

    /// <summary>Move between phases: CastEnd must never start after CastMid when body is released mid-chain.</summary>
    [UnityTest]
    public IEnumerator Move_between_phases_prevents_the_next_phase_from_starting()
    {
        SkillExecutionPlan plan = WindStrikePlan();
        _fixture.Caster.ApplyCastTiming(plan.SkillId, plan.Timing);
        AnimChannel.Handle hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        var finishedPhases = new List<string>();
#if UNITY_INCLUDE_TESTS
        AnimationManager.EditModeMagicPhaseFinished = (_, name) => finishedPhases.Add(name);
#endif
        Task run = new SkillAnimationRunner().Run(plan.WithCastHold(hold), ObjectId, _fixture.Manager, (_, __) => { });

        Advance(Body, 2.2f);
        yield return null;
        Assert.AreEqual(1, finishedPhases.Count, "CastMid finished once");
        StringAssert.Contains("CastMid", finishedPhases[0]);

        ArmMove(_fixture.Caster);
        _fixture.Manager.PlayAnimation(ObjectId, AnimationNames.WALK.ToString(), true);

        yield return Settle(run);
        Assert.AreEqual(1, finishedPhases.Count, "CastEnd must not start after Moved");
        foreach (string name in finishedPhases)
            Assert.IsFalse(name.IndexOf("CastEnd", StringComparison.Ordinal) >= 0, "CastEnd must not finish if it never started");
    }

    /// <summary>CombatTrigger (no cast overlay) still ends the run as Moved when locomotion starts.</summary>
    [UnityTest]
    public IEnumerator Combat_trigger_plan_ends_as_moved_when_locomotion_starts()
    {
        using SkillPlanRealTiming fighterFixture = new SkillPlanRealTiming(FighterObjectId, "MFighter", _clock);
        IAnimationManager previous = AnimationPacketServices.Animations;
        AnimationPacketServices.Bind(animations: fighterFixture.Manager);
        DomainPacketServices.Bind(fighterFixture.Caster);

        var body = (BaseAnimationController)fighterFixture.Manager.GetRegisteredController(FighterObjectId);
        EnsureMotionPipelineRig(body);

        MagicSkillUseDto use = fighterFixture.Use(TripleSlash, TripleSlashHitMs, CastTimeMs, 0, 1);
        SkillExecutionPlan plan = fighterFixture.Build(
            use, SkillPlanKind.Physical, new[] { "SpAtk08" }, () => fighterFixture.Manager.BodyProfileOf(FighterObjectId));
        Assert.AreEqual(SkillPlanPlayback.CombatTrigger, plan.Phases[0].Playback);

        AnimChannel.Handle hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(FighterObjectId, 1));
        var ends = new List<SkillRunEnd>();
        Task run = new SkillAnimationRunner().Run(plan.WithCastHold(hold), FighterObjectId, fighterFixture.Manager,
            (end, _) => ends.Add(end));
        yield return null;
        Assert.IsFalse(body.IsMotionGraphBound, "combat trigger plays on the base animator, not the cast overlay");

        ArmMove(fighterFixture.Caster);
        fighterFixture.Manager.PlayAnimation(FighterObjectId, AnimationNames.RUN.ToString(), true);
        yield return Settle(run);

        CollectionAssert.AreEqual(new[] { SkillRunEnd.Moved }, ends);

        AnimationPacketServices.Bind(animations: previous);
        DomainPacketServices.Bind(_playerGo != null ? _playerGo.GetComponent<PlayerEntity>() : _previousPlayer);
    }

    /// <summary>Base layer already on run: ShouldSkip would skip crossfade but overlay must still release.</summary>
    [UnityTest]
    public IEnumerator Base_layer_already_on_run_still_releases_cast_overlay()
    {
        ArmMove(_fixture.Caster);
        string runState = _fixture.Manager.GetFinalNameAnim(ObjectId, AnimationNames.RUN.ToString());
        _fixture.Manager.PlayAnimation(ObjectId, AnimationNames.RUN.ToString(), true);
        Body.GetAnimator().Update(0.1f);

        SkillExecutionPlan plan = WindStrikePlan();
        _fixture.Caster.ApplyCastTiming(plan.SkillId, plan.Timing);
        AnimChannel.Handle hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        Task run = new SkillAnimationRunner().Run(plan.WithCastHold(hold), ObjectId, _fixture.Manager, (_, __) => { });
        yield return null;
        Assert.IsTrue(Body.IsCastClipActive);

        _fixture.Manager.PlayAnimation(ObjectId, AnimationNames.RUN.ToString(), true);

        float budget = 3f;
        while (Body.CastOverlayMixerWeight > 0.01f && budget > 0f)
        {
            Advance(Body, 0.05f);
            budget -= 0.05f;
            yield return null;
        }

        yield return Settle(run);
        Assert.LessOrEqual(Body.CastOverlayMixerWeight, 0.01f);
        Assert.IsTrue(PlayerLocomotionCrossFade.IsAlreadyPlaying(Body, runState));
    }

    /// <summary>Remote caster ends as Moved without CompleteSkillRunPresentation wait crossfade.</summary>
    [UnityTest]
    public IEnumerator Remote_caster_moved_does_not_crossfade_to_wait()
    {
        CombatFacingService previousFacing = CombatPacketServices.Facing;
        var facingGo = new GameObject("remote2809-facing");
        CombatFacingService facing = facingGo.AddComponent<CombatFacingService>();
        typeof(CombatFacingService).GetField("_pawnYaw", InstanceNonPublic)
            ?.SetValue(facing, new L2PawnYaw());
        CombatPacketServices.Bind(facing: facing);

        using SkillPlanRealTiming remoteFixture = new SkillPlanRealTiming(RemoteObjectId, "MMagic", _clock);
        IAnimationManager animationsBeforeRemote = AnimationPacketServices.Animations;
        AnimationPacketServices.Bind(animations: remoteFixture.Manager);
        ControllerPacketServices.Bind(animations: remoteFixture.Manager, moves: _moves);
        DomainPacketServices.Bind(null);

        var remoteBody = (BaseAnimationController)remoteFixture.Manager.GetRegisteredController(RemoteObjectId);
        EnsureMotionPipelineRig(remoteBody);
        remoteBody.EditModeResetCrossFadeCount();

        var remoteUserGo = new GameObject("remote2809");
        var remoteUser = remoteUserGo.AddComponent<UserEntity>();
        remoteUser.Identity = new EntityIdentity { Id = RemoteObjectId };
        remoteUser.RaceId = CharacterRaceAnimation.MMagic;
        remoteUser.Appearance = new PlayerAppearance();
        remoteUserGo.AddComponent<UserGear>().Initialize(RemoteObjectId, CharacterRaceAnimation.MMagic);
        var nac = remoteUserGo.AddComponent<NetworkAnimationController>();
        typeof(Entity).GetField("_networkAnimationReceive", InstanceNonPublic)
            ?.SetValue(remoteUser, nac);
        var targetGo = new GameObject("remote2809-target");
        targetGo.transform.position = remoteUserGo.transform.position + Vector3.forward * 8f;
        facing.BeginFollow(RemoteObjectId, remoteUserGo.transform, targetGo.transform);
        Assert.AreEqual(1, facing.ActiveCount, "precondition: facing follow is active");
        remoteUser.BeginAttackVisual(5f);
        Assert.IsTrue(remoteUser.IsAttackVisualPlaying());
        remoteUserGo.SetActive(true);

        MagicSkillUseDto use = remoteFixture.Use(WindStrike, HitMs, CastTimeMs, 0, 1);
        SkillExecutionPlan plan = remoteFixture.Build(use, SkillPlanKind.Magic, WindStrikeCycle, null);
        remoteUser.ApplyCastTiming(plan.SkillId, plan.Timing);
        RegisterCastEntityInWorld(remoteUser);
        AnimChannel.Handle hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(RemoteObjectId, 1));
        var ends = new List<SkillRunEnd>();
        Task run = new SkillAnimationRunner().Run(plan.WithCastHold(hold), RemoteObjectId, remoteFixture.Manager,
            (end, _) => ends.Add(end));
        yield return null;

        ArmMove(remoteUser);
        EntityActionVisual.StartMove(remoteUser, walking: false);
        yield return Settle(run);

        CollectionAssert.AreEqual(new[] { SkillRunEnd.Moved }, ends);
        Assert.AreEqual(0, remoteBody.EditModeCrossFadeInFixedTimeCount,
            "Moved must not crossfade remote caster to wait");
        Assert.AreEqual(0, facing.ActiveCount, "Moved must end remote facing follow");
        Assert.IsFalse(remoteUser.IsAttackVisualPlaying(), "Moved must clear remote attack visual");

        UnityEngine.Object.DestroyImmediate(targetGo);
        UnityEngine.Object.DestroyImmediate(remoteUserGo);
        UnityEngine.Object.DestroyImmediate(facingGo);
        CombatPacketServices.Bind(facing: previousFacing);
        AnimationPacketServices.Bind(animations: animationsBeforeRemote);
        ControllerPacketServices.Bind(animations: _fixture.Manager, moves: _moves);
    }

    /// <summary>Skill run exit on Moved restores animator speed (unlike Preempted leave-as-is on speed).</summary>
    [UnityTest]
    public IEnumerator Moved_restores_animator_speed_when_run_exits()
    {
        SkillExecutionPlan plan = WindStrikePlan();
        _fixture.Caster.ApplyCastTiming(plan.SkillId, plan.Timing);
        AnimChannel.Handle hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        Task run = new SkillAnimationRunner().Run(plan.WithCastHold(hold), ObjectId, _fixture.Manager, (_, __) => { });
        yield return null;

        Body.GetAnimator().speed = 0.35f;
        ArmMove(_fixture.Caster);
        _fixture.Manager.PlayAnimation(ObjectId, AnimationNames.RUN.ToString(), true);
        yield return Settle(run);
        Assert.AreEqual(1f, Body.GetAnimator().speed, 1e-3f);
    }

    /// <summary>OnCastRunEnded(Moved) preempts the session so animation-contact delivery still fires once.</summary>
    [Test]
    public void Pipeline_moved_preempt_delivers_damage_exactly_once()
    {
        const int targetId = 902811;
        SkillCastPipeline pipeline = new SkillCastPipeline(new SkillCastResourceRegistry());
        int deliverCount = 0;
        SkillCastPipeline.TestDeliverSink = (_, __, ___, ____) => deliverCount++;
        try
        {
            using SkillPlanRealTiming fighterFixture = new SkillPlanRealTiming(FighterObjectId, "MFighter");
            MagicSkillUseDto use = fighterFixture.Use(TripleSlash, TripleSlashHitMs, CastTimeMs, targetId, 1);
            SkillExecutionPlan plan = fighterFixture.Build(
                use, SkillPlanKind.Physical, new[] { "SpAtk08" }, () => fighterFixture.Manager.BodyProfileOf(FighterObjectId));
            Assert.AreEqual(SkillPlanPlayback.CombatTrigger, plan.Phases[0].Playback);

            SkillCastSnapshot snap = SkillCastSnapshot.Capture(
                new SkillCastId(FighterObjectId, 1),
                use,
                new SkillActorProfile(new EntityHandle(FighterObjectId, 1), "MFighter", "dual", false),
                () => SkillCastTargetCapture.FromMagic(use, FighterObjectId));
            SkillTimelinePlan timeline = SkillTimelinePlanResolver.Build(snap, plan);
            SkillCastSession session = pipeline.TestStartSession(
                snap, timeline, new PipelineTestFacing(), new PipelineTestVisual(), use, Environment.TickCount);
            Assert.IsTrue(session.Timeline.Delivery.UsesAnimationContact);

            pipeline.OnSkillHitRows(fighterFixture.Caster, TripleSlash, 1, StubRows());
            pipeline.OnCastRunEnded(FighterObjectId, TripleSlash, SkillRunEnd.Moved);
            Assert.AreEqual(1, deliverCount, "Moved must synthesize animation release for UsesAnimationContact");
            pipeline.TryNotifyAnimationRelease(fighterFixture.Caster, 900);
            Assert.AreEqual(1, deliverCount);
        }
        finally
        {
            SkillCastPipeline.TestDeliverSink = null;
            pipeline.Clear();
        }
    }

    /// <summary>Authoritative cancel and death still end as Cancelled/Dead, not Moved.</summary>
    [UnityTest]
    public IEnumerator Cancel_and_death_unchanged_by_moved_release_path()
    {
        SkillExecutionPlan plan = WindStrikePlan();
        _fixture.Caster.ApplyCastTiming(plan.SkillId, plan.Timing);
        AnimChannel.Handle hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));

        var cancelEnds = new List<SkillRunEnd>();
        Task cancelRun = new SkillAnimationRunner().Run(plan.WithCastHold(hold), ObjectId, _fixture.Manager,
            (end, _) => cancelEnds.Add(end));
        yield return null;
        MagicSkillPresentation.CancelCastChannel(ObjectId, "test");
        yield return Settle(cancelRun);
        CollectionAssert.AreEqual(new[] { SkillRunEnd.Cancelled }, cancelEnds);
        Assert.IsFalse(Body.IsCastClipActive, "cancel still tears down overlay immediately");

        hold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        var deadEnds = new List<SkillRunEnd>();
        Task deadRun = new SkillAnimationRunner().Run(plan.WithCastHold(hold), ObjectId, _fixture.Manager,
            (end, _) => deadEnds.Add(end));
        yield return null;
        _fixture.Manager.TryGetEntityHandle(ObjectId, out EntityHandle handle);
        _fixture.Manager.CancelAnimationTrack(handle, PhaseAwaitResult.Dead, "die");
        yield return Settle(deadRun);
        CollectionAssert.AreEqual(new[] { SkillRunEnd.Dead }, deadEnds);
    }

    static Hit[] StubRows() => new[] { new Hit(902811, 10, 0) };

    sealed class PipelineTestFacing : ISkillFacingDriver
    {
        public void BeginCast(in SkillCastSnapshot snapshot) { }
        public void EndCast(in SkillCastId castId) { }
    }

    sealed class PipelineTestVisual : ISkillVisualDirector
    {
        public void BeginCast(SkillCastSession session) { }
        public void DetachAnimation(in SkillCastId castId) { }
        public void EndCast(in SkillCastId castId, SkillCastEndReason reason) { }
    }
}