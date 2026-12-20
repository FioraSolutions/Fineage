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
        int objectId)
    {
        var root = new GameObject("pawn-" + profile);
        _roots.Add(root);
        root.SetActive(true);
        root.AddComponent<CharacterController>();

        var entity = root.AddComponent<UserEntity>();
        entity.Identity = new EntityIdentity { Id = objectId, EntityType = EntityType.User, Name = profile.ToString() };
        entity.RaceId = profile;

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
            var (entity, controller) = BuildRemotePawn(profile, objectId);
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
        var (entity, controller) = BuildRemotePawn(CharacterRaceAnimation.MOrc, objectId);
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

    static float officialClipSeconds(Animator animator, string state, float speed)
    {
        Assert.IsTrue(PostureClipTiming.TryFindStateClip(animator, state, out AnimationClip clip), state + " clip");
        return clip.length / speed;
    }
}