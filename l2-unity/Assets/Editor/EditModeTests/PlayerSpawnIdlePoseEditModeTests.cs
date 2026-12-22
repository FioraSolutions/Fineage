using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2403: spawn-time idle must match the wait pose after movement stops (NewIdleState ARRIVED / ENTER_WORLD).
/// </summary>
public sealed class PlayerSpawnIdlePoseEditModeTests
{
    const int ObjectIdBase = 2403000;

    AnimationManager _animations;
    IAnimationManager _previousAnimations;
    readonly List<GameObject> _roots = new List<GameObject>();
    readonly List<EntityHandle> _handles = new List<EntityHandle>();
    int _nextObjectId = ObjectIdBase;

    [SetUp]
    public void SetUp()
    {
        _animations = new AnimationManager();
        _previousAnimations = ControllerPacketServices.Animations;
        ControllerPacketServices.Bind(animations: _animations);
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

        for (int i = 0; i < _roots.Count; i++)
        {
            if (_roots[i] != null)
                Object.DestroyImmediate(_roots[i]);
        }
        _roots.Clear();
    }

    static AnimatorOverrideController LoadOverride(CharacterRaceAnimation profile)
    {
        string profileName = profile.ToString();
        return AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(
            "Assets/Resources/Data/Animations/Animator/Player/" + profileName + ".overrideController");
    }

    static string LocomotionClipName(BaseAnimationController controller)
    {
        Animator animator = controller.GetAnimator();
        Assert.IsNotNull(animator, "animator required");
        AnimatorClipInfo[] clips = animator.GetCurrentAnimatorClipInfo(0);
        Assert.IsNotNull(clips);
        Assert.Greater(clips.Length, 0, "animator must be playing a clip");
        Assert.IsNotNull(clips[0].clip, "clip info must reference a clip");
        return clips[0].clip.name;
    }

    (UserEntity Entity, NetworkAnimationController Controller) BuildRemoteUser(
        CharacterRaceAnimation profile,
        int objectId)
    {
        AnimatorOverrideController overrideController = LoadOverride(profile);
        Assert.IsNotNull(overrideController, "missing override for " + profile);

        var root = new GameObject("User_" + profile + "_" + objectId);
        _roots.Add(root);
        root.SetActive(true);

        var entity = root.AddComponent<UserEntity>();
        entity.Identity = new EntityIdentity { Id = objectId, EntityType = EntityType.User };
        entity.RaceId = profile;

        var gear = root.AddComponent<UserGear>();
        gear.Initialize(objectId, profile);

        var animator = root.AddComponent<Animator>();
        animator.runtimeAnimatorController = overrideController;
        var controller = root.AddComponent<NetworkAnimationController>();

        _handles.Add(_animations.RegisterController(objectId, controller, entity));
        return (entity, controller);
    }

    [Test]
    public void Every_body_profile_spawn_idle_matches_post_arrival_wait()
    {
        foreach (PlayerLocomotionBodyCatalog.Row row in PlayerLocomotionBodyCatalog.AllRows())
        {
            int objectId = _nextObjectId++;
            var (entity, controller) = BuildRemoteUser(row.Profile, objectId);

            EntitySpawnShared.InitializePlayerAnimation(controller, entity);
            string afterSpawnClip = LocomotionClipName(controller);

            _animations.PlayAnimation(objectId, AnimationNames.WAIT.ToString(), true);
            controller.GetAnimator().Update(0f);
            string afterArrivalClip = LocomotionClipName(controller);

            Assert.AreEqual(
                afterArrivalClip,
                afterSpawnClip,
                row.Profile + ": spawn idle clip must match post-arrival wait");
            StringAssert.Contains(
                "wait",
                afterSpawnClip.ToLowerInvariant(),
                row.Profile + ": spawn pose must be a wait family clip");
        }
    }

    [Test]
    public void Spawn_bootstrap_restores_objectId_after_Rebind_for_skill_casts()
    {
        foreach (PlayerLocomotionBodyCatalog.Row row in PlayerLocomotionBodyCatalog.AllRows())
        {
            int objectId = _nextObjectId++;
            var (entity, controller) = BuildRemoteUser(row.Profile, objectId);

            EntitySpawnShared.InitializePlayerAnimation(controller, entity);

            Assert.AreEqual(
                objectId,
                controller.GetAnimator().GetInteger(AnimatorUtils.OBJECT_ID),
                row.Profile + ": spawn idle bootstrap must restore objectId after Animator.Rebind so skill casts bind to the pawn");
        }
    }

    [Test]
    public void Spawn_bootstrap_is_idempotent_for_dark_elf_wait_clip()
    {
        int objectId = _nextObjectId++;
        var (entity, controller) = BuildRemoteUser(CharacterRaceAnimation.MDarkElf, objectId);

        EntitySpawnShared.InitializePlayerAnimation(controller, entity);
        string firstClip = LocomotionClipName(controller);

        EntitySpawnShared.InitializePlayerAnimation(controller, entity);
        string secondClip = LocomotionClipName(controller);

        _animations.PlayAnimation(objectId, AnimationNames.WAIT.ToString(), true);
        controller.GetAnimator().Update(0f);
        string afterArrivalClip = LocomotionClipName(controller);

        Assert.AreEqual(afterArrivalClip, firstClip);
        Assert.AreEqual(afterArrivalClip, secondClip);
    }
}