using System.Collections.Generic;
using System;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2150, second half: a phase the original client never authored for that body/weapon
/// (Mix04/Mix05 without a Dual take) is an explicit failure, not a silent skip and not a hang.
/// The play side reports it on the same resolution object, one <c>LogError</c> names the skill,
/// phase, race and expected clip, and the await side does not wait at all — it returns at once and
/// releases the cast channel it had opened. No timeout is involved.
/// </summary>
public sealed class SkillAnimationUnplayablePhaseEditModeTests
{
    static SkillExecutionPlan MagicPlan(string[] cycle) =>
        SkillExecutionPlanResolver.Build(new SkillPlanRequest(1177, 1, SkillPlanKind.Magic, cycle, _ => new SkillPlanTiming(0, 0f, SkillPlanPhaseLength.Clips(System.Array.Empty<float>()), 0f, 1, false, 0, 60000)));

    const int ObjectId = 900001;

    [OneTimeSetUp]
    public void LoadAnimCatalog()
    {
        AnimTweenTable.Instance.Initialize();
        InterludeAnimResourceTakeTable.EnsureLoaded();
        LineageWarriorAnimAlias.EnsureLoaded();
    }

    [TearDown]
    public void ClearChannel()
    {
        AnimChannel.Clear();
        CastLease.Clear();
    }

    /// <summary>
    /// The resolver names the miss with full context and leaves the phase name untouched: the take
    /// is never renamed to a playable one and no clip is borrowed.
    /// </summary>
    [Test]
    public void LogMissingCombatClip_reports_npc_or_non_retail_empty_spatk_once()
    {
        var misses = new SkillAnimationMissLog(new UnityConsoleMissSink());
        LogAssert.Expect(LogType.Error, new Regex(@"\[SkillAnimation\] clip missing skillId=424241"));
        SkillAnimationResolver.LogMissingCombatClip(misses, 424241, "wolf_m00", "SpAtk03_1HS");
        SkillAnimationResolver.LogMissingCombatClip(misses, 424241, "wolf_m00", "SpAtk03_1HS");
    }

    [Test]
    public void Missing_mix_take_is_reported_with_skill_phase_race_and_expected_clip()
    {
        // Unique skill id keeps the one-shot miss log for this key independent of other tests.
        const int skillId = 424242;
        // LineageWarrior.int MFighter SpAtk08AnimName has only [3] (dual): [1] is NAME_None, retail plays nothing.

        // A fresh miss log is a fresh owner: the one-shot dedup cannot leak in from another test.
        var misses = new SkillAnimationMissLog(new UnityConsoleMissSink());
        CombatPhaseResolution phase = SkillAnimationResolver.ResolveCombatPhase(
            "SpAtk08_1HS", "MFighter", skillId, null, misses);

        Assert.AreEqual(CombatPhaseStatus.RetailEmptySlot, phase.Status);
        Assert.IsTrue(phase.IsUnplayable);
        Assert.IsFalse(phase.IsPlayable);
        Assert.AreEqual("SpAtk08_1HS", phase.StateName, "a missing take keeps its own name");
        Assert.IsNull(phase.Clip, "a missing take must not borrow a clip");
        Assert.AreEqual(skillId, phase.SkillId);
        Assert.AreEqual("MFighter", phase.RaceName);
        Assert.IsTrue(string.IsNullOrEmpty(phase.ExpectedClipPath), "a retail-empty slot names no expected clip");
    }

    /// <summary>
    /// The await side of an unplayable Mix phase does not wait: the returned task is already
    /// completed and nothing is played. It does not release the cast channel either — the channel is
    /// owned by the skill run, whose single exit releases exactly the hold it took (see
    /// <see cref="SkillRunLifecycleEditModeTests"/>). Releasing by kind here would close a newer
    /// cast's channel.
    /// </summary>
    [Test]
    public void Unplayable_mix_phase_returns_without_waiting_and_leaves_the_channel_to_the_run()
    {
        // SpAtk13 is the second phase of Mix05 and has no non-Dual take in this tree.
        // LineageWarrior.int MFighter SpAtk13AnimName[1] is not set: retail plays nothing for this phase.

        var manager = new AnimationManager();
        var controller = new FakeAnimationController("MFighter");
        var actor = new FakeLocomotionActor("1HS");
        EntityHandle pawn = manager.RegisterController(ObjectId, controller, actor);

        AnimChannel.Handle runHold = AnimChannel.Begin(AnimChannel.Kind.Cast, pawn);
        CastLease.Begin(ObjectId, 5000);
        Assert.IsTrue(AnimChannel.IsHeld(AnimChannel.Kind.Cast), "precondition: cast channel held");
        Assert.IsTrue(CastMoveLock.IsLockedFor(ObjectId), "precondition: cast move lock taken");

        // The plan resolves the swing from the pawn's body once (#2168); the runner plays the plan's phase.
        SkillExecutionPlan plan = SkillExecutionPlanResolver.Build(new SkillPlanRequest(
            1, 1, SkillPlanKind.Physical, new[] { "SpAtk13" },
            _ => new SkillPlanTiming(0, 0f, SkillPlanPhaseLength.Clips(System.Array.Empty<float>()), 0f, 1, false, 0, 60000),
            () => manager.BodyProfileOf(ObjectId)));
        Assert.AreEqual(CombatPhaseStatus.RetailEmptySlot, plan.Phases[0].Combat.Value.Status, "the retail-empty slot is on the plan's phase");
        Task<PhaseAwaitResult> task = manager.AsyncPlayPlannedPhase(manager.BeginRun(ObjectId, runId: 1), plan.Phases[0]);

        Assert.IsTrue(task.IsCompleted, "an unplayable phase must not await a finish event");
        Assert.AreEqual(
            PhaseAwaitResult.Completed,
            task.Result,
            "the phase is done (nothing to wait for): the runner must advance, not abort the chain");
        Assert.IsTrue(AnimChannel.IsHeld(AnimChannel.Kind.Cast),
            "the await side must not release a channel the run still owns");
        Assert.IsTrue(AnimChannel.IsCurrent(runHold), "the run keeps its own hold");

        Assert.IsTrue(AnimChannel.End(runHold), "the run's own exit releases the channel");
        Assert.IsFalse(AnimChannel.IsHeld(AnimChannel.Kind.Cast), "the cast channel is released");

        manager.UnregisterController(pawn);
    }

    /// <summary>
    /// #2156 review P1.5 + step 7 PR B: an override phase on a body that has no cast graph cannot be played, and nothing else is
    /// played in its place (the old root-animator FDarkElf clip swap is gone). The phase throws after it took its lease,
    /// naming the skill slot, the body and the expected clip path; the lease must not outlive the phase and the run ends
    /// Broken exactly once.
    /// </summary>
    [Test]
    public void Override_phase_without_a_cast_graph_throws_after_acquire_leaves_no_live_lease_and_the_run_is_broken_once()
    {
        LogAssert.Expect(LogType.Exception, new Regex(@"override phase cannot be played.*slot=CastStart.*body=MFighter.*expected=Resources/"));
        LogAssert.Expect(LogType.Error, new Regex(@"\[SkillRun\] run broken"));

        var manager = new AnimationManager();
        var controller = new FakeAnimationController("MFighter");
        EntityHandle pawn = manager.RegisterController(ObjectId, controller, new FakeLocomotionActor("1HS"));
        try
        {
            var ends = new List<SkillRunEnd>();
            Task run = new SkillAnimationRunner().Run(MagicPlan(new[] { "CastStart" }).WithCastHold(default(AnimChannel.Handle)), ObjectId, manager, (end, _) => ends.Add(end));

            Assert.IsTrue(run.IsCompleted, "the run exits on the throw");
            CollectionAssert.AreEqual(new[] { SkillRunEnd.Broken }, ends, "Broken, exactly once");
            Assert.IsFalse(manager.CapturePlaybackToken(ObjectId).IsValid, "no live lease is left on the track");
        }
        finally
        {
            manager.UnregisterController(pawn);
        }
    }

    /// <summary>Minimal controller: no animator state, no clips, race token only.</summary>
    internal sealed class FakeAnimationController : IAnimationController
    {
        readonly string _animatorName;

        public FakeAnimationController(string animatorName)
        {
            _animatorName = animatorName;
        }

        public string GetAnimatorName() => _animatorName;
        public Animator GetAnimator() => null;
        public void SetBool(string name, bool value, string entityName = "") { }
        public void SetInt(string name, int value) { }
        public void ToggleAnimationTrigger(string name) { }
        public void ResetAnimationTrigger(string name) { }
        public void ToggleAnimationCrossFade(string name, float duration = 0.3f) { }
        public void CrossFadeInFixedTime(string stateName, float fixedDuration, int layer = 0) { }
        public void CrossFadeRestartInFixedTime(string stateName, float fixedDuration, int layer = 0) { }
        public void SnapToState(int stateHash, float normalizedTime = 0f) { }
        public float GetEventTimeByName(AnimationClip clip, string eventName) => 0f;
        public bool GetBool(string name) => false;
        public int GetInt(string name) => 0;
        public void SetAnimatorSpeed(float value) { }
        public void SetEnabled(bool value) { }
        public void SetPAtkSpeed(float newAtkSpd) { }

        public event Action<string> OnAnimationFinished { add { } remove { } }
        public event Action<string> OnAnimationStartShoot { add { } remove { } }
        public event Action<string> OnAnimationStartHit { add { } remove { } }
        public event Action<string> OnAnimationFinishedHit { add { } remove { } }
    }

    /// <summary>Minimal actor: carries the weapon token the final name is built from.</summary>
    internal sealed class FakeLocomotionActor : ILocomotionActor
    {
        readonly string _weaponToken;

        public FakeLocomotionActor(string weaponToken)
        {
            _weaponToken = weaponToken;
        }

        public int LocomotionObjectId => ObjectId;
        public PlayerLocomotionPlayback.Subject LocomotionSubject => default;
        public IAnimationController LocomotionController => null;
        public string LocomotionWeaponToken => _weaponToken;
        public bool UsesNpcLocomotionClipNames => false;

        public bool TryResolveSpeeds(
            bool walk,
            Animator animator,
            string clipName,
            out float currentMetersPerSecond,
            out float authoredMetersPerSecond)
        {
            currentMetersPerSecond = 0f;
            authoredMetersPerSecond = 0f;
            return false;
        }
    }
}
