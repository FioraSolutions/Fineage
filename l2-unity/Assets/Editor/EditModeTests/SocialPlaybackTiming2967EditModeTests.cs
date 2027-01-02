using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2967: wire social gestures on <c>social01</c> use AnimTween retail wall-clock via
/// <see cref="PostureClipTiming"/>, not fixed <see cref="AnimPlayback.GestureRate"/>.
/// </summary>
public sealed class SocialPlaybackTiming2967EditModeTests
{
    const int HeroObjectId = 2967001;
    const int HeadShakeWireId = 5; // Social_no (shake head)
    const int DanceWireId = 12;

    AnimationManager _animations;
    IAnimationManager _previousAnimations;
    readonly List<GameObject> _roots = new List<GameObject>();
    readonly List<EntityHandle> _handles = new List<EntityHandle>();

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
        SocialActionLocomotionArbitration.Forget(HeroObjectId);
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

    (PlayerEntity Hero, BaseAnimationController Body, Animator Animator) BuildHero(int objectId)
    {
        AnimatorOverrideController oc = LoadRaceOverride("FElf");
        Assert.IsNotNull(oc, "FElf player override controller");

        var root = new GameObject("Player_FElf_" + objectId);
        _roots.Add(root);
        var entity = root.AddComponent<PlayerEntity>();
        entity.Identity = new EntityIdentity { Id = objectId };
        entity.RaceId = CharacterRaceAnimation.FElf;

        var animGo = new GameObject("FElf_anim_player");
        animGo.transform.SetParent(root.transform, false);
        var bone = new GameObject("Bone").transform;
        bone.SetParent(animGo.transform, false);

        Animator animator = animGo.AddComponent<Animator>();
        animator.runtimeAnimatorController = oc;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        MotionGraphAvatar.Ensure(animator);
        var body = animGo.AddComponent<BaseAnimationController>();
        body.Initialize();
        EnsureGraph(body);

        _handles.Add(_animations.RegisterController(objectId, body, entity));
        return (entity, body, animator);
    }

    static void PrepareSocialClip(Entity entity, int wireId)
    {
        Assert.IsTrue(
            PlayerSocialAnimApply.TryPrepareSocialClip(
                entity, wireId, out string state),
            "TryPrepareSocialClip wireId=" + wireId);
        Assert.AreEqual(InterludeSocialAnimationCatalog.SocialAnimatorStateName, state);
    }

    [Test]
    public void Social01_bound_clip_matches_AnimTween_wall_clock_for_head_shake()
    {
        var (hero, _, animator) = BuildHero(HeroObjectId);
        PrepareSocialClip(hero, HeadShakeWireId);

        string social = InterludeSocialAnimationCatalog.SocialAnimatorStateName;
        Assert.IsTrue(PostureClipTiming.TryFindStateClip(animator, social, out AnimationClip clip));
        string seq = InterludeAnimClipNameParse.AnimTweenSequenceFromClipName(clip.name);
        Assert.AreEqual("Social_no_FElf", seq);

        Assert.IsTrue(
            AnimTweenTable.Instance.TryGetSequenceSeconds("FElf_anim", seq, out float official),
            "AnimTween row for FElf Social_no");
        Assert.AreEqual(32f / 30f, official, 0.0005f);

        Assert.IsTrue(PostureClipTiming.TryStateSpeed(animator, social, out float speed, out float seconds));
        Assert.AreEqual(official, seconds, 0.0005f);
        Assert.Greater(speed, AnimPlayback.GestureRate + 0.01f,
            "head shake must play slower than GestureRate=1 to match retail length");
        Assert.AreEqual(official, clip.length / speed, 0.02f);
    }

    [Test]
    public void PlaySocial_applies_retail_animator_speed_not_gesture_default()
    {
        var (hero, body, animator) = BuildHero(HeroObjectId);
        PrepareSocialClip(hero, DanceWireId);

        EntityActionVisual.PlaySocial(hero, DanceWireId);
        animator.Update(0f);

        Assert.IsTrue(
            PostureClipTiming.TryStateSpeed(
                animator, InterludeSocialAnimationCatalog.SocialAnimatorStateName, out float expectedRate, out _));
        Assert.AreEqual(expectedRate, animator.speed, 0.02f,
            "PlaySocial must set Animator.speed from PostureClipTiming before the gesture plays");
        Assert.IsTrue(body.IsGestureActive(InterludeSocialAnimationCatalog.SocialAnimatorStateName));
    }
}