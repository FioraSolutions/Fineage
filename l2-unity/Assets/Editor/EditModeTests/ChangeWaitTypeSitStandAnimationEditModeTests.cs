using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2493: ChangeWaitType sit/stand must drive posture animator states at retail AnimTween length for every race.
/// </summary>
public sealed class ChangeWaitTypeSitStandAnimationEditModeTests
{
    const int ObjectIdBase = 9902493;

    AnimationManager _animations;
    IAnimationManager _previousAnimations;
    EntityActionMachine _machine;
    GameObject _floor;
    readonly List<GameObject> _roots = new List<GameObject>();
    readonly List<EntityHandle> _handles = new List<EntityHandle>();
    int _nextObjectId = ObjectIdBase;

    static readonly CharacterRaceAnimation[] PostureRaces =
    {
        CharacterRaceAnimation.MOrc,
        CharacterRaceAnimation.MDarkElf,
        CharacterRaceAnimation.FElf,
        CharacterRaceAnimation.MFighter,
    };

    [SetUp]
    public void SetUp()
    {
        PostureTracker.ClearAll();
        _animations = new AnimationManager();
        _previousAnimations = ControllerPacketServices.Animations;
        ControllerPacketServices.Bind(animations: _animations);
        _machine = new EntityActionMachine(null, null, null, null, null);

        _floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        _floor.name = "posture_anim_floor";
        _floor.transform.position = new Vector3(0f, -0.5f, 0f);
        _floor.transform.localScale = new Vector3(40f, 1f, 40f);
        Physics.SyncTransforms();
    }

    [TearDown]
    public void TearDown()
    {
        for (int i = 0; i < _handles.Count; i++)
            _animations.UnregisterController(_handles[i]);
        _handles.Clear();
        ControllerPacketServices.Bind(animations: _previousAnimations);
        _previousAnimations = null;
        _animations = null;
        PostureTracker.ClearAll();
        for (int i = 0; i < _roots.Count; i++)
            if (_roots[i] != null)
                Object.DestroyImmediate(_roots[i]);
        _roots.Clear();
        if (_floor != null)
            Object.DestroyImmediate(_floor);
        PawnFeetProfile.ResetForTests();
    }

    static AnimatorOverrideController LoadOverride(CharacterRaceAnimation profile)
    {
        string path = "Assets/Resources/Data/Animations/Animator/Player/" + profile + ".overrideController";
        var oc = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
        Assert.IsNotNull(oc, path);
        return oc;
    }

    (UserEntity Entity, NetworkAnimationController Controller) BuildRemotePawn(
        CharacterRaceAnimation profile,
        int objectId,
        float offsetX)
    {
        var root = new GameObject("pawn-" + profile);
        _roots.Add(root);
        root.SetActive(true);
        root.AddComponent<CharacterController>();

        var entity = root.AddComponent<UserEntity>();
        entity.Identity = new EntityIdentity { Id = objectId, EntityType = EntityType.User, Name = profile.ToString() };
        entity.RaceId = profile;

        Vector3 spawn = new Vector3(offsetX, 0.5f, 0f);
        Assert.IsTrue(
            EntitySpawnShared.PlaceUserPawnAtServer(root, entity.Identity, profile, spawn, Quaternion.identity),
            profile + " spawn on walk floor");

        var gear = root.AddComponent<UserGear>();
        gear.Initialize(objectId, profile);

        var animator = root.AddComponent<Animator>();
        animator.runtimeAnimatorController = LoadOverride(profile);
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        var controller = root.AddComponent<NetworkAnimationController>();
        _handles.Add(_animations.RegisterController(objectId, controller, entity));
        EntitySpawnShared.InitializePlayerAnimation(controller, entity);
        return (entity, controller);
    }

    static ChangeWaitTypeDto SitDto(Vector3 unityPos, int objectId)
    {
        Vector3 l2 = VectorUtils.ConvertPosUnityToL2j(unityPos);
        return ChangeWaitTypeDto.FromNet(objectId, (int)WaitType.WT_SITTING,
            Mathf.RoundToInt(l2.x), Mathf.RoundToInt(l2.y), Mathf.RoundToInt(l2.z));
    }

    static void StepAnimatorUntil(Animator animator, string stateName, int maxSteps = 300)
    {
        for (int i = 0; i < maxSteps; i++)
        {
            animator.Update(0.02f);
            if (animator.GetCurrentAnimatorStateInfo(0).IsName(stateName) && !animator.IsInTransition(0))
                return;
        }

        Assert.Fail("animator did not reach state " + stateName + " within " + maxSteps + " steps");
    }

    [Test]
    public void ChangeWaitType_sit_plays_retail_wall_clock_for_each_race_body()
    {
        foreach (CharacterRaceAnimation profile in PostureRaces)
        {
            int objectId = _nextObjectId++;
            var (entity, controller) = BuildRemotePawn(profile, objectId, objectId - ObjectIdBase);
            Animator animator = controller.GetAnimator();
            Assert.IsNotNull(animator);

            _machine.ChangeWaitType(entity, SitDto(entity.transform.position, objectId));
            StepAnimatorUntil(animator, "sit");

            Assert.IsTrue(PostureClipTiming.TryStateSpeed(animator, "sit", out float expectedRate, out float official),
                profile + " sit timing");
            Assert.AreEqual(official, officialClipSeconds(animator, "sit", animator.speed), 0.06f,
                profile + " sit wall clock speed=" + animator.speed);

            Assert.IsTrue(entity.Identity != null && PostureTracker.LogicalOf(objectId) == PostureLogical.Sitting);
            Assert.Less(Mathf.Abs(animator.speed - expectedRate), 0.05f, profile + " animator.speed");
        }
    }

    [Test]
    public void ChangeWaitType_stand_plays_retail_wall_clock_for_MOrc()
    {
        int objectId = _nextObjectId++;
        var (entity, controller) = BuildRemotePawn(CharacterRaceAnimation.MOrc, objectId, 0f);
        Animator animator = controller.GetAnimator();

        _machine.ChangeWaitType(entity, SitDto(entity.transform.position, objectId));
        StepAnimatorUntil(animator, "sit");
        for (int i = 0; i < 400; i++)
        {
            animator.Update(0.02f);
            if (animator.GetCurrentAnimatorStateInfo(0).IsName("sit_wait"))
                break;
        }

        Vector3 l2 = VectorUtils.ConvertPosUnityToL2j(entity.transform.position);
        var stand = ChangeWaitTypeDto.FromNet(objectId, (int)WaitType.WT_STANDING,
            Mathf.RoundToInt(l2.x), Mathf.RoundToInt(l2.y), Mathf.RoundToInt(l2.z));
        _machine.ChangeWaitType(entity, stand);
        StepAnimatorUntil(animator, "stand");

        Assert.IsTrue(PostureClipTiming.TryStateSpeed(animator, "stand", out float expectedRate, out float official));
        Assert.AreEqual(official, officialClipSeconds(animator, "stand", animator.speed), 0.06f);
        Assert.Less(Mathf.Abs(animator.speed - expectedRate), 0.05f);
        Assert.AreEqual(PostureTransition.StandingUp, PostureTracker.TransitionOf(objectId));
    }

    static readonly CharacterRaceAnimation[] AllPlayerRaces =
    {
        CharacterRaceAnimation.MFighter,
        CharacterRaceAnimation.FFighter,
        CharacterRaceAnimation.MMagic,
        CharacterRaceAnimation.FMagic,
        CharacterRaceAnimation.MElf,
        CharacterRaceAnimation.FElf,
        CharacterRaceAnimation.MDarkElf,
        CharacterRaceAnimation.FDarkElf,
        CharacterRaceAnimation.MOrc,
        CharacterRaceAnimation.FOrc,
        CharacterRaceAnimation.MShaman,
        CharacterRaceAnimation.FShaman,
        CharacterRaceAnimation.MDwarf,
        CharacterRaceAnimation.FDwarf,
    };

    [Test]
    public void All_14_player_races_bind_sit_sitwait_stand_with_retail_timing_and_looping_sitwait()
    {
        foreach (CharacterRaceAnimation profile in AllPlayerRaces)
        {
            var go = new GameObject("race-check-" + profile);
            _roots.Add(go);
            var animator = go.AddComponent<Animator>();
            animator.runtimeAnimatorController = LoadOverride(profile);

            foreach (string state in new[] { "sit", "sit_wait", "stand" })
            {
                Assert.IsTrue(
                    PostureClipTiming.TryFindStateClip(animator, state, out AnimationClip clip),
                    profile + " missing bound clip for state " + state);
                Assert.IsTrue(
                    PostureClipTiming.TryStateSpeed(animator, state, out float speed, out float officialSeconds),
                    profile + " missing AnimTween posture timing for state " + state);
                Assert.GreaterOrEqual(officialSeconds, 1.3f, profile + " " + state + " retail wall-clock too short");
                Assert.Greater(speed, 0.05f, profile + " " + state + " speed");

                if (state == "sit_wait")
                    Assert.IsTrue(clip.isLooping, profile + " SitWait clip must have m_LoopTime=1");
            }
        }
    }

    [Test]
    public void Locomotion_interrupting_stand_immediately_restores_animator_speed_to_one()
    {
        int objectId = _nextObjectId++;
        var (entity, controller) = BuildRemotePawn(CharacterRaceAnimation.MOrc, objectId, 0f);
        Animator animator = controller.GetAnimator();

        Vector3 l2 = VectorUtils.ConvertPosUnityToL2j(entity.transform.position);
        var stand = ChangeWaitTypeDto.FromNet(objectId, (int)WaitType.WT_STANDING,
            Mathf.RoundToInt(l2.x), Mathf.RoundToInt(l2.y), Mathf.RoundToInt(l2.z));
        _machine.ChangeWaitType(entity, stand);
        StepAnimatorUntil(animator, "stand");
        Assert.Less(animator.speed, 0.9f, "MOrc stand must run below 1.0 to match retail 3.0s length");

        EntityActionVisual.ClearSitPose(entity);
        _animations.PlayAnimation(objectId, AnimationNames.WALK.ToString(), true);

        Assert.AreEqual(AnimPlayback.GestureRate, animator.speed, 1e-4f,
            "starting locomotion out of stand must restore Animator.speed=1 immediately on frame 0");
    }

    [Test]
    public void OnMoveToPawn_clears_held_seat_pose()
    {
        int objectId = _nextObjectId++;
        var root = new GameObject("hero-move-to-pawn");
        _roots.Add(root);
        var hero = root.AddComponent<PlayerEntity>();
        hero.Identity = new EntityIdentity { Id = objectId, EntityType = EntityType.Player, Name = "Hero" };
        hero.RaceId = CharacterRaceAnimation.MOrc;

        PostureTracker.ApplyServer(objectId, sitting: false);
        Assert.IsTrue(PostureTracker.HoldsSeatPose(objectId), "StandingUp must hold seat pose before move");

        var apply = new PlayerWorldApply();
        apply.OnMoveToPawn(hero, default);

        Assert.IsFalse(PostureTracker.HoldsSeatPose(objectId),
            "OnMoveToPawn must interrupt held sit/stand posture just like OnMoveTo");
    }

    static float officialClipSeconds(Animator animator, string state, float speed)
    {
        Assert.IsTrue(PostureClipTiming.TryFindStateClip(animator, state, out AnimationClip clip), state + " clip");
        return clip.length / speed;
    }
}