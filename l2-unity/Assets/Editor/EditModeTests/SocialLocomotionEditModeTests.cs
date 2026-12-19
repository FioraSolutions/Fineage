using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2501: full-body SocialAction / SpWait must never play over locomotion (no ground slide).
/// </summary>
public sealed class SocialLocomotionEditModeTests
{
    const int NpcObjectId = 2501001;
    const int ApplaudWireId = 11;

    sealed class RecordingMoves : IMoveAllCharacters
    {
        public readonly HashSet<int> MovingIds = new HashSet<int>();
        public void AddMoveData(int id, MovementData data) => MovingIds.Add(id);
        public void CancelMove(int objId) => MovingIds.Remove(objId);
        public MovementData GetMove(int objId) => null;
        public bool IsMoving(int objId) => MovingIds.Contains(objId);
        public void Forget(int objId) => MovingIds.Remove(objId);
        public void ReplayUserGait(int objId) { }
    }

    AnimationManager _animations;
    IAnimationManager _previousAnimations;
    IMoveAllCharacters _previousMoves;
    IMoveAllCharacters _previousMovePacketServices;
    readonly RecordingMoves _moves = new RecordingMoves();
    readonly List<GameObject> _roots = new List<GameObject>();
    readonly List<EntityHandle> _handles = new List<EntityHandle>();

    static readonly BindingFlags InstanceNonPublic =
        BindingFlags.Instance | BindingFlags.NonPublic;

    [SetUp]
    public void SetUp()
    {
        _animations = new AnimationManager();
        _previousAnimations = ControllerPacketServices.Animations;
        _previousMoves = ControllerPacketServices.Moves;
        _previousMovePacketServices = MoveAllCharactersPacketServices.BoundMoves as IMoveAllCharacters;
        ControllerPacketServices.Bind(animations: _animations, moves: _moves);
        MoveAllCharactersPacketServices.Bind(_moves);
    }

    [TearDown]
    public void TearDown()
    {
        for (int i = 0; i < _handles.Count; i++)
            _animations.UnregisterController(_handles[i]);
        _handles.Clear();
        ControllerPacketServices.Bind(animations: _previousAnimations, moves: _previousMoves);
        MoveAllCharactersPacketServices.Bind(_previousMovePacketServices);
        _previousAnimations = null;
        _previousMoves = null;
        _previousMovePacketServices = null;
        _animations = null;
        _moves.MovingIds.Clear();
        for (int i = 0; i < _roots.Count; i++)
            if (_roots[i] != null)
                Object.DestroyImmediate(_roots[i]);
        _roots.Clear();
    }

    static RuntimeAnimatorController LoadNpcBasic() =>
        AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
            "Assets/Resources/Data/Animations/Animator/_Template/Npc_Basic.controller");

    static void WireNetworkAnimationController(Entity entity, NetworkAnimationController nac)
    {
        FieldInfo field = typeof(Entity).GetField(
            "_networkAnimationReceive", InstanceNonPublic);
        Assert.IsNotNull(field, "_networkAnimationReceive");
        field.SetValue(entity, nac);
    }

    static void StepAnimator(Animator animator)
    {
        if (animator != null)
            animator.Update(0f);
    }

    static void AssertInAnimatorState(Animator animator, string stateName, string message)
    {
        StepAnimator(animator);
        Assert.IsTrue(
            PlayerLocomotionCrossFade.IsAlreadyPlaying(animator, stateName),
            message);
    }

    static void AssertNotInAnimatorState(Animator animator, string stateName, string message)
    {
        StepAnimator(animator);
        Assert.IsFalse(
            PlayerLocomotionCrossFade.IsAlreadyPlaying(animator, stateName),
            message);
    }

    /// <summary>
    /// Npc spawner layout: Entity + Animator + <see cref="NetworkAnimationController"/> registered in the roster.
    /// </summary>
    (NpcEntity Npc, NetworkAnimationController Controller) BuildNpc(int objectId)
    {
        RuntimeAnimatorController rac = LoadNpcBasic();
        Assert.IsNotNull(rac, "Npc_Basic.controller");

        var root = new GameObject("Npc_" + objectId);
        root.SetActive(true);
        _roots.Add(root);
        var entity = root.AddComponent<NpcEntity>();
        entity.Identity = new EntityIdentity { Id = objectId };

        Transform bone = new GameObject("Bone").transform;
        bone.SetParent(root.transform, false);

        var animator = root.AddComponent<Animator>();
        Avatar avatar = AvatarBuilder.BuildGenericAvatar(root, string.Empty);
        Assert.IsNotNull(avatar, "generic avatar was not built");
        Assert.IsTrue(avatar.isValid, "generic avatar is invalid");
        animator.avatar = avatar;
        animator.runtimeAnimatorController = rac;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        var nac = root.AddComponent<NetworkAnimationController>();
        PooledNpcAnimatorLifecycle.ResetAnimators(root);
        nac.Initialize();
        AnimPlayback.RestoreAnimatorSpeed(nac);
        WireNetworkAnimationController(entity, nac);
        entity.Running = false;

        _handles.Add(_animations.RegisterController(objectId, nac, entity));
        return (entity, nac);
    }

    [Test]
    public void SocialAction_defers_until_locomotion_stops()
    {
        var (npc, nac) = BuildNpc(NpcObjectId);
        Animator animator = nac.GetAnimator();
        _moves.MovingIds.Add(NpcObjectId);

        EntityActionVisual.PlaySocial(npc, ApplaudWireId);

        AssertNotInAnimatorState(
            animator,
            InterludeSocialAnimationCatalog.SocialAnimatorStateName,
            "SocialAction must not CrossFade social01 while the move roster reports locomotion");

        _moves.MovingIds.Remove(NpcObjectId);
        EntityActionVisual.FlushDeferredSocialAction(npc);

        AssertInAnimatorState(
            animator,
            InterludeSocialAnimationCatalog.SocialAnimatorStateName,
            "Deferred SocialAction must play when locomotion ends");
    }

    [Test]
    public void StartMove_supersedes_active_social_gesture()
    {
        var (npc, nac) = BuildNpc(NpcObjectId);
        Animator animator = nac.GetAnimator();

        EntityActionVisual.PlaySocial(npc, ApplaudWireId);
        AssertInAnimatorState(
            animator,
            InterludeSocialAnimationCatalog.SocialAnimatorStateName,
            "PlaySocial must enter social01 before StartMove");

        _moves.MovingIds.Add(NpcObjectId);
        EntityActionVisual.StartMove(npc, walking: true, force: true);

        AssertInAnimatorState(
            animator,
            MonsterAnim.Walk,
            "Movement start must CrossFade walk/run over an active social01 gesture");
    }

    [Test]
    public void SyncUserGait_replays_walk_when_still_translating_in_social01()
    {
        var (npc, nac) = BuildNpc(NpcObjectId);
        Animator animator = nac.GetAnimator();
        _moves.MovingIds.Add(NpcObjectId);

        EntityActionVisual.PlaySocial(npc, ApplaudWireId);

        animator.Play(InterludeSocialAnimationCatalog.SocialAnimatorStateName, 0, 0f);
        StepAnimator(animator);
        Assert.IsTrue(AnimPlayback.IsAnimatorInFullBodySocial(animator));

        var movement = new MovementData(
            npc, new MovementTarget(npc.transform.position, 0.1f, isRunning: false), new L2PawnYaw());
        var gaitField = typeof(MovementData).GetField("_gaitAnim", InstanceNonPublic);
        Assert.IsNotNull(gaitField, "_gaitAnim field");
        gaitField.SetValue(movement, MonsterAnim.Walk);

        var forceAtField = typeof(MovementData).GetField("_lastForceGaitAt", InstanceNonPublic);
        Assert.IsNotNull(forceAtField, "_lastForceGaitAt field");
        forceAtField.SetValue(movement, 0f);

        movement.SyncUserGait();

        AssertInAnimatorState(
            animator,
            MonsterAnim.Walk,
            "OffGait reconcile must force walk while translating in social01");
    }
}