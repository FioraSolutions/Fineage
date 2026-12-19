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

    sealed class RecordingController : IAnimationController
    {
        readonly Animator _animator;

        public RecordingController(Animator animator) => _animator = animator;

        public List<string> CrossFadedStates { get; } = new List<string>();

        public Animator GetAnimator() => _animator;

        public void CrossFadeInFixedTime(string stateName, float fixedDuration, int layer = 0) =>
            CrossFadedStates.Add(stateName);

        public void CrossFadeRestartInFixedTime(string stateName, float fixedDuration, int layer = 0) =>
            CrossFadedStates.Add(stateName);

        public void ToggleAnimationCrossFade(string name, float duration = 0.3f) { }
        public void SetBool(string name, bool value, string entityName = "") { }
        public void SetInt(string name, int value) { }
        public void ToggleAnimationTrigger(string name) { }
        public void ResetAnimationTrigger(string name) { }
        public string GetAnimatorName() =>
            _animator != null && _animator.runtimeAnimatorController != null
                ? _animator.runtimeAnimatorController.name
                : null;
        public float GetEventTimeByName(AnimationClip clip, string eventName) => 0f;
        public bool GetBool(string name) => false;
        public int GetInt(string name) => 0;
        public void SetAnimatorSpeed(float value) { }
        public void SetEnabled(bool value) { }
        public void SetPAtkSpeed(float newAtkSpd) { }
        public event System.Action<string> OnAnimationFinished { add { } remove { } }
        public event System.Action<string> OnAnimationStartShoot { add { } remove { } }
        public event System.Action<string> OnAnimationStartHit { add { } remove { } }
        public event System.Action<string> OnAnimationFinishedHit { add { } remove { } }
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

    (NpcEntity Npc, RecordingController Controller) BuildNpc(int objectId)
    {
        RuntimeAnimatorController rac = LoadNpcBasic();
        Assert.IsNotNull(rac, "Npc_Basic.controller");

        var root = new GameObject("Npc_" + objectId);
        _roots.Add(root);
        var entity = root.AddComponent<NpcEntity>();
        entity.Identity = new EntityIdentity { Id = objectId };

        var nac = root.AddComponent<NetworkAnimationController>();
        var animator = root.AddComponent<Animator>();
        animator.runtimeAnimatorController = rac;
        WireNetworkAnimationController(entity, nac);
        entity.Running = false;

        var controller = new RecordingController(animator);
        _handles.Add(_animations.RegisterController(objectId, controller, entity));
        return (entity, controller);
    }

    [Test]
    public void SocialAction_defers_until_locomotion_stops()
    {
        var (npc, controller) = BuildNpc(NpcObjectId);
        _moves.MovingIds.Add(NpcObjectId);

        EntityActionVisual.PlaySocial(npc, ApplaudWireId);

        Assert.IsEmpty(controller.CrossFadedStates,
            "SocialAction must not CrossFade social01 while the move roster reports locomotion");

        _moves.MovingIds.Remove(NpcObjectId);
        EntityActionVisual.FlushDeferredSocialAction(npc);

        Assert.Contains(InterludeSocialAnimationCatalog.SocialAnimatorStateName, controller.CrossFadedStates,
            "Deferred SocialAction must play when locomotion ends");
    }

    [Test]
    public void StartMove_supersedes_active_social_gesture()
    {
        var (npc, controller) = BuildNpc(NpcObjectId);

        EntityActionVisual.PlaySocial(npc, ApplaudWireId);
        Assert.Contains(InterludeSocialAnimationCatalog.SocialAnimatorStateName, controller.CrossFadedStates);

        controller.CrossFadedStates.Clear();
        _moves.MovingIds.Add(NpcObjectId);
        EntityActionVisual.StartMove(npc, walking: true, force: true);

        Assert.Contains(MonsterAnim.Walk, controller.CrossFadedStates,
            "Movement start must CrossFade walk/run over an active social01 gesture");
    }

    [Test]
    public void SyncUserGait_replays_walk_when_still_translating_in_social01()
    {
        var (npc, controller) = BuildNpc(NpcObjectId);
        _moves.MovingIds.Add(NpcObjectId);

        EntityActionVisual.PlaySocial(npc, ApplaudWireId);
        controller.CrossFadedStates.Clear();

        Animator liveAnimator = npc.GetAnimatorController().GetAnimator();
        liveAnimator.Play(InterludeSocialAnimationCatalog.SocialAnimatorStateName, 0, 0f);
        liveAnimator.Update(0f);
        Assert.IsTrue(AnimPlayback.IsAnimatorInFullBodySocial(liveAnimator));

        var movement = new MovementData(
            npc, new MovementTarget(npc.transform.position, 0.1f, isRunning: false), new L2PawnYaw());
        var gaitField = typeof(MovementData).GetField("_gaitAnim", InstanceNonPublic);
        Assert.IsNotNull(gaitField, "_gaitAnim field");
        gaitField.SetValue(movement, MonsterAnim.Walk);

        var forceAtField = typeof(MovementData).GetField("_lastForceGaitAt", InstanceNonPublic);
        Assert.IsNotNull(forceAtField, "_lastForceGaitAt field");
        forceAtField.SetValue(movement, 0f);

        movement.SyncUserGait();

        Assert.Contains(MonsterAnim.Walk, controller.CrossFadedStates,
            "OffGait reconcile must force walk while translating in social01");
    }
}