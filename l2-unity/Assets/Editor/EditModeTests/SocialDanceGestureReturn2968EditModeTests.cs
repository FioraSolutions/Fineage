using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2968: dance (and every social) on <see cref="BaseAnimationController"/> must use
/// <see cref="BaseAnimationController.PlayGesture"/> so <see cref="BaseAnimationController"/> gesture return
/// requests wait when the clip finishes — a raw <c>CrossFadeInFixedTime</c> leaves the last frame frozen.
/// </summary>
public sealed class SocialDanceGestureReturn2968EditModeTests
{
    const int HeroObjectId = 2968001;
    const int DanceWireId = 12;

    static readonly BindingFlags InstanceNonPublic =
        BindingFlags.Instance | BindingFlags.NonPublic;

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
        AbnormalAnimFreezeGate.ClearAll();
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

    static void StepAnimator(Animator animator)
    {
        if (animator != null)
            animator.Update(0f);
    }

    (PlayerEntity Hero, BaseAnimationController Body) BuildHero(int objectId)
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
        Assert.IsTrue(body.IsMotionGraphBound);

        _handles.Add(_animations.RegisterController(objectId, body, entity));
        return (entity, body);
    }

    [Test]
    public void PlaySocial_routes_through_IAnimationManager_PlayGesture()
    {
        string path = Application.dataPath
            + "/Scripts/Controller/EntityAction/EntityActionVisual.Visual.Helpers.cs";
        string source = System.IO.File.ReadAllText(path);
        StringAssert.Contains("animations.PlayGesture(objectId, socialState)", source);
        StringAssert.DoesNotContain("motionBody.PlayGesture(socialState)", source);
    }

    [Test]
    public void PlaySocial_dance_registers_gesture_tracking()
    {
        var (hero, body) = BuildHero(HeroObjectId);
        string social = InterludeSocialAnimationCatalog.SocialAnimatorStateName;

        EntityActionVisual.PlaySocial(hero, DanceWireId);
        StepAnimator(body.GetAnimator());

        Assert.IsTrue(
            body.IsGestureActive(social),
            "dance social must register PlayGesture tracking on the hero body");
    }

    [Test]
    public void PlaySocial_dance_requests_wait_after_gesture_finishes()
    {
        var (hero, body) = BuildHero(HeroObjectId);
        Animator animator = body.GetAnimator();
        string social = InterludeSocialAnimationCatalog.SocialAnimatorStateName;

        EntityActionVisual.PlaySocial(hero, DanceWireId);
        StepAnimator(animator);

        animator.Play(social, 0, 0.96f);
        StepAnimator(animator);

        body.SendMessage("Update");
        StepAnimator(animator);

        Assert.IsFalse(
            body.IsGestureActive(social),
            "StepGestureReturn must clear tracking after requesting wait");
        Assert.AreEqual(
            AnimationNames.WAIT.ToString(),
            _animations.GetLastAnimationName(HeroObjectId),
            "finished dance must hand off to wait through the animation manager");
    }
}