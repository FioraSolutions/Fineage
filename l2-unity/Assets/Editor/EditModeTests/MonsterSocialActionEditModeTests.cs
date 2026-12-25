using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// #2212: Mobius random-idle SocialAction on attackables plays authored monster social01 when wired,
/// and skips quietly when the template placeholder is still bound (no animator missing-state spam).
/// </summary>
public sealed class MonsterSocialActionEditModeTests
{
    const int MonsterObjectId = 2212001;
    const int WiredMonsterObjectId = 2212002;
    const int ApplaudWireId = 11;

    const string MonsterBasicPath =
        "Assets/Resources/Data/Animations/Animator/_Template/Monster_Basic.controller";
    const string PlaceholderClipPath =
        "Assets/Resources/Data/Animations/Animator/_Template/Monster_Basic.ao_social01_placeholder.anim";
    const string KelMahumSocialClipPath =
        "Assets/Resources/Data/Animations/LineageMonsters/kel_mahum_m00/kel_mahum_m00.ao_Social01.anim";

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
        public void SnapToState(int stateHash, float normalizedTime = 0f) { }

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
    IAnimationManager _previousRelease;
    readonly List<GameObject> _roots = new List<GameObject>();
    readonly List<EntityHandle> _handles = new List<EntityHandle>();

    [SetUp]
    public void SetUp()
    {
        _animations = new AnimationManager();
        _previousRelease = ControllerPacketServices.Animations;
        ControllerPacketServices.Bind(animations: _animations);
    }

    [TearDown]
    public void TearDown()
    {
        for (int i = 0; i < _handles.Count; i++)
            _animations.UnregisterController(_handles[i]);
        _handles.Clear();

        ControllerPacketServices.Bind(animations: _previousRelease);
        _previousRelease = null;
        _animations = null;

        for (int i = 0; i < _roots.Count; i++)
            if (_roots[i] != null)
                Object.DestroyImmediate(_roots[i]);
        _roots.Clear();
    }

    (MonsterEntity Pawn, RecordingController Controller) BuildMonster(RuntimeAnimatorController runtimeController)
    {
        var root = new GameObject("MonsterEntity_test");
        _roots.Add(root);
        var entity = root.AddComponent<MonsterEntity>();

        var animator = root.AddComponent<Animator>();
        animator.runtimeAnimatorController = runtimeController;

        var controller = new RecordingController(animator);
        return (entity, controller);
    }

    EntityHandle Register(MonsterEntity entity, RecordingController controller, int objectId)
    {
        entity.Identity = new EntityIdentity { Id = objectId };
        var handle = _animations.RegisterController(objectId, controller, entity);
        _handles.Add(handle);
        return handle;
    }

    [Test]
    public void Monster_without_authored_social_skips_social_action_without_error()
    {
        RuntimeAnimatorController basic = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MonsterBasicPath);
        Assert.NotNull(basic, MonsterBasicPath);

        var (monster, recording) = BuildMonster(basic);
        Register(monster, recording, MonsterObjectId);

        EntityActionVisual.PlaySocial(monster, ApplaudWireId);

        Assert.IsEmpty(recording.CrossFadedStates,
            "bare Monster_Basic must not CrossFade social01 without an authored clip override");
        Assert.IsFalse(CreatureSocialAnimApply.HasAuthoredMonsterSocialClip(recording.GetAnimator()),
            "template placeholder is not authored social content");
    }

    [Test]
    public void Monster_with_authored_social_clip_crossfades_social01()
    {
        var basic = AssetDatabase.LoadAssetAtPath<AnimatorController>(MonsterBasicPath);
        var placeholder = AssetDatabase.LoadAssetAtPath<AnimationClip>(PlaceholderClipPath);
        var social = AssetDatabase.LoadAssetAtPath<AnimationClip>(KelMahumSocialClipPath);
        Assert.NotNull(basic, MonsterBasicPath);
        Assert.NotNull(placeholder, PlaceholderClipPath);
        Assert.NotNull(social, KelMahumSocialClipPath);

        var overrideController = new AnimatorOverrideController(basic);
        overrideController[placeholder] = social;

        var (monster, recording) = BuildMonster(overrideController);
        Register(monster, recording, WiredMonsterObjectId);

        Assert.IsTrue(CreatureSocialAnimApply.HasAuthoredMonsterSocialClip(recording.GetAnimator()),
            "kel_mahum social01 must register as authored content");

        EntityActionVisual.PlaySocial(monster, ApplaudWireId);

        Assert.Contains(InterludeSocialAnimationCatalog.SocialAnimatorStateName, recording.CrossFadedStates,
            "wired monster social must CrossFade social01; got ["
            + string.Join(", ", recording.CrossFadedStates) + "]");
    }
}