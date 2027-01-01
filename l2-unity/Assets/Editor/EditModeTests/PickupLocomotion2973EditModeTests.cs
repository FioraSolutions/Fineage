using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2973: pickup (PicItem) must not be interrupted by gait reconcile or locomotion crossfade while translating.
/// </summary>
public sealed class PickupLocomotion2973EditModeTests
{
    const int UserObjectId = 2973001;

    static readonly BindingFlags InstanceNonPublic =
        BindingFlags.Instance | BindingFlags.NonPublic;

    sealed class CancelRecordingMoves : IMoveAllCharacters
    {
        public readonly List<int> CancelledIds = new List<int>();

        public void AddMoveData(int id, MovementData data) { }
        public MovementData GetMove(int objId) => null;
        public bool IsMoving(int objId) => false;
        public void Forget(int objId) { }
        public void ReplayUserGait(int objId) { }

        public void CancelMove(int objId) => CancelledIds.Add(objId);
    }

    AnimationManager _animations;
    IAnimationManager _previousAnimations;
    IMoveAllCharacters _previousMoves;
    readonly CancelRecordingMoves _moves = new CancelRecordingMoves();
    readonly List<GameObject> _roots = new List<GameObject>();
    readonly List<EntityHandle> _handles = new List<EntityHandle>();

    [SetUp]
    public void SetUp()
    {
        _animations = new AnimationManager();
        _previousAnimations = ControllerPacketServices.Animations;
        _previousMoves = ControllerPacketServices.Moves;
        ControllerPacketServices.Bind(animations: _animations, moves: _moves);
    }

    [TearDown]
    public void TearDown()
    {
        for (int i = 0; i < _handles.Count; i++)
            _animations.UnregisterController(_handles[i]);
        _handles.Clear();
        ControllerPacketServices.Bind(animations: _previousAnimations, moves: _previousMoves);
        _previousAnimations = null;
        _previousMoves = null;
        _animations = null;
        _moves.CancelledIds.Clear();
        for (int i = 0; i < _roots.Count; i++)
            if (_roots[i] != null)
                Object.DestroyImmediate(_roots[i]);
        _roots.Clear();
    }

    static AnimatorOverrideController LoadRaceOverride(string race) =>
        AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(
            "Assets/Resources/Data/Animations/Animator/Player/" + race + ".overrideController");

    static void EnsureGraph(BaseAnimationController body)
    {
        if (body.IsMotionGraphBound)
            return;
        body.OnSpawnActivated();
    }

    static void StepAnimator(Animator animator)
    {
        if (animator != null)
            animator.Update(0f);
    }

    static void WireNetworkAnimationController(Entity entity, NetworkAnimationController nac)
    {
        FieldInfo field = typeof(Entity).GetField(
            "_networkAnimationReceive", InstanceNonPublic);
        Assert.IsNotNull(field, "_networkAnimationReceive");
        field.SetValue(entity, nac);
    }

    (UserEntity User, NetworkAnimationController Body) BuildRemoteUser(int objectId)
    {
        AnimatorOverrideController oc = LoadRaceOverride("FElf");
        Assert.IsNotNull(oc, "FElf player override controller");

        var root = new GameObject("User_FElf_" + objectId);
        _roots.Add(root);
        var entity = root.AddComponent<UserEntity>();
        entity.Identity = new EntityIdentity { Id = objectId };
        entity.RaceId = CharacterRaceAnimation.FElf;
        entity.Running = true;

        var bone = new GameObject("Bone").transform;
        bone.SetParent(root.transform, false);

        var animator = root.AddComponent<Animator>();
        animator.runtimeAnimatorController = oc;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        MotionGraphAvatar.Ensure(animator);
        var body = root.AddComponent<NetworkAnimationController>();
        body.Initialize();
        EnsureGraph(body);
        AnimPlayback.RestoreAnimatorSpeed(body);
        WireNetworkAnimationController(entity, body);

        _handles.Add(_animations.RegisterController(objectId, body, entity));
        return (entity, body);
    }

    [Test]
    public void World_pickup_path_does_not_use_ResumeGaitAfterPickup_timer()
    {
        Assert.IsNull(
            typeof(World).GetMethod("ResumeGaitAfterPickup", InstanceNonPublic),
            "timer-based ResumeGaitAfterPickup must be removed (#2973)");
    }

    [Test]
    public void PickupGroundItem_cancels_picker_translation()
    {
        var worldGo = new GameObject("World2973");
        var world = worldGo.AddComponent<World>();
        var registry = new WorldEntityRegistry<Entity>();
        try
        {
            var (user, _) = BuildRemoteUser(UserObjectId);
            registry.RegisterPlayer(user.Identity.Id, user);
            FieldInfo entitiesField = typeof(World).GetField("_entities", InstanceNonPublic);
            Assert.IsNotNull(entitiesField);
            entitiesField.SetValue(world, registry);

            ControllerPacketServices.Bind(animations: _animations, moves: _moves);
            world.PickupGroundItem(itemObjectId: 999, pickerCharObjId: UserObjectId, unityPos: Vector3.zero);

            Assert.Contains(UserObjectId, _moves.CancelledIds,
                "PickupGroundItem must cancel client translation on the picker via EntityActionVisual.CancelMove");
        }
        finally
        {
            ControllerPacketServices.Bind(animations: _animations, moves: _moves);
            Object.DestroyImmediate(worldGo);
        }
    }

    [Test]
    public void SyncUserGait_does_not_force_run_while_pickup_gesture_active()
    {
        var (user, body) = BuildRemoteUser(UserObjectId);
        Animator animator = body.GetAnimator();
        Assert.IsNotNull(animator);

        _animations.PlayGesture(UserObjectId, ItemDropPresentationIds.PickupAnimationState);
        StepAnimator(animator);
        Assert.IsTrue(body.IsGestureActive(ItemDropPresentationIds.PickupAnimationState));
        Assert.IsTrue(AnimPlayback.IsAnimatorInPickupGesture(animator));

        var movement = new MovementData(
            user,
            new MovementTarget(user.transform.position, 0.1f, isRunning: true),
            new L2PawnYaw());

        FieldInfo gaitField = typeof(MovementData).GetField("_gaitAnim", InstanceNonPublic);
        Assert.IsNotNull(gaitField);
        gaitField.SetValue(movement, "run");

        FieldInfo forceAtField = typeof(MovementData).GetField("_lastForceGaitAt", InstanceNonPublic);
        Assert.IsNotNull(forceAtField);
        forceAtField.SetValue(movement, 0f);

        movement.SyncUserGait();
        StepAnimator(animator);

        Assert.IsTrue(
            AnimPlayback.IsAnimatorInPickupGesture(animator),
            "SyncUserGait must not force-replay run over an active pickup gesture");
        Assert.IsFalse(
            PlayerLocomotionCrossFade.IsAlreadyPlaying(animator, "run_hand"),
            "run locomotion must not preempt pickup");
    }

    [Test]
    public void StartMove_does_not_crossfade_run_over_active_pickup()
    {
        var (user, body) = BuildRemoteUser(UserObjectId);
        Animator animator = body.GetAnimator();

        _animations.PlayGesture(UserObjectId, ItemDropPresentationIds.PickupAnimationState);
        StepAnimator(animator);
        int crossFadesBefore = body.EditModeCrossFadeInFixedTimeCount;

        EntityActionVisual.StartMove(user, walking: false, force: true);
        StepAnimator(animator);

        Assert.IsTrue(AnimPlayback.IsAnimatorInPickupGesture(animator),
            "StartMove(force) must not crossfade run while pickup is active");
        Assert.AreEqual(crossFadesBefore, body.EditModeCrossFadeInFixedTimeCount,
            "no locomotion crossfade should run during pickup");
    }

    [Test]
    public void Locomotion_resumes_after_pickup_gesture_clears()
    {
        var (user, body) = BuildRemoteUser(UserObjectId);
        Animator animator = body.GetAnimator();

        _animations.PlayGesture(UserObjectId, ItemDropPresentationIds.PickupAnimationState);
        StepAnimator(animator);

        MethodInfo clearGesture = typeof(BaseAnimationController).GetMethod(
            "ClearGestureTracking", InstanceNonPublic);
        Assert.IsNotNull(clearGesture);
        clearGesture.Invoke(body, null);
        animator.Play("run_hand", 0, 0f);
        StepAnimator(animator);

        var movement = new MovementData(
            user,
            new MovementTarget(user.transform.position, 0.1f, isRunning: true),
            new L2PawnYaw());
        movement.SyncUserGait();
        StepAnimator(animator);

        Assert.IsTrue(
            PlayerLocomotionCrossFade.IsAlreadyPlaying(animator, "run_hand")
            || animator.GetCurrentAnimatorStateInfo(0).IsName("run_hand"),
            "gait sync must resume run locomotion once pickup is no longer blocking");
    }
}