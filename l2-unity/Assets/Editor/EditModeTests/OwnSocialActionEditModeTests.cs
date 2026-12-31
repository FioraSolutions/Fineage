using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2190: the local hero's own social gestures must play on the hero, exactly like a remote
/// player's gestures play on that player. The zone broadcasts SocialAction to the actor
/// himself (Mobius Player.broadcastPacket sends to self first; RequestActionUse.java:808),
/// so the client must drive the hero's Animator from the same packet — one handler for every
/// pawn, no local special case.
///
/// The hero pawn differs from a remote pawn in one structural way: the race prefab
/// (Player_&lt;Race&gt;) carries PlayerAnimationController + Animator on a CHILD object, while
/// User_&lt;Race&gt; carries NetworkAnimationController on the ROOT. The shared social path must
/// therefore resolve the pawn's registered IAnimationController (the AnimationManager roster,
/// where both spawners register via World.RegisterSpawnAnimation) instead of assuming a root
/// NetworkAnimationController or a cached Entity.Animator.
///
/// Player pawns use real <see cref="BaseAnimationController"/> / <see cref="NetworkAnimationController"/>
/// bodies (see <see cref="SocialGraphOverrideEditModeTests"/>) so
/// <see cref="PlayerSocialAnimApply.TryPrepareSocialClip"/> can swap the social override.
///
/// Creatures are the same shared path: Mobius sends SocialAction to NPCs and monsters too
/// (Npc.onRandomAnimation Npc.java:241 -> Creature.broadcastSocialAction Creature.java:626;
/// RandomAnimationTaskManager schedules monsters as well, Attackable.hasRandomAnimation
/// Attackable.java:1644), and before the #2200 unification a creature pawn reached its
/// registered controller via the root NAC or TryPlayExactAnimatorState/TryPlayCreatureAnim
/// — the same roster controller. Npc_Basic carries a social01 state, so an NPC gesture
/// plays; Monster_Basic carries social01 with a template placeholder, and pawns without an
/// authored monster social clip skip quietly (#2212) instead of missing-state LogErrors.
/// </summary>
public sealed class OwnSocialActionEditModeTests
{
    const int HeroObjectId = 219001;
    const int RemoteObjectId = 219002;
    const int NpcObjectId = 219003;
    const int MonsterObjectId = 219004;
    const int ApplaudWireId = 11; // Mobius SocialAction gesture ids: 2..15, 11 = APPLAUSE.

    /// <summary>Creature tests only: records CrossFades without a BaseAnimationController body.</summary>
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

        public event Action<string> OnAnimationFinished { add { } remove { } }
        public event Action<string> OnAnimationStartShoot { add { } remove { } }
        public event Action<string> OnAnimationStartHit { add { } remove { } }
        public event Action<string> OnAnimationFinishedHit { add { } remove { } }
    }

    /// <summary>Reads <see cref="BaseAnimationController.EditModeCrossFadeInFixedTimeCount"/> after PlaySocial.</summary>
    sealed class CrossFadeRecorder
    {
        readonly BaseAnimationController _body;

        public CrossFadeRecorder(BaseAnimationController body)
        {
            _body = body;
            _body.EditModeResetCrossFadeCount();
        }

        public BaseAnimationController Body => _body;

        public List<string> CrossFadedStates
        {
            get
            {
                var list = new List<string>();
                if (_body.EditModeCrossFadeInFixedTimeCount > 0)
                    list.Add(InterludeSocialAnimationCatalog.SocialAnimatorStateName);
                return list;
            }
        }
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

        AbnormalAnimFreezeGate.ClearAll();
        SocialActionLocomotionArbitration.Forget(HeroObjectId);
        SocialActionLocomotionArbitration.Forget(RemoteObjectId);
        SocialActionLocomotionArbitration.Forget(NpcObjectId);
        SocialActionLocomotionArbitration.Forget(MonsterObjectId);

        for (int i = 0; i < _roots.Count; i++)
        {
            if (_roots[i] == null)
                continue;
            foreach (Animator a in _roots[i].GetComponentsInChildren<Animator>(true))
                SocialActionLocomotionArbitration.Forget(0);
            UnityEngine.Object.DestroyImmediate(_roots[i]);
        }
        _roots.Clear();
    }

    static AnimatorOverrideController LoadRaceOverride(string race) =>
        AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(
            "Assets/Resources/Data/Animations/Animator/Player/" + race + ".overrideController");

    static RuntimeAnimatorController LoadCreatureController(string templateName) =>
        AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
            "Assets/Resources/Data/Animations/Animator/_Template/" + templateName + ".controller");

    static void EnsureGraph(BaseAnimationController body)
    {
        if (body.IsMotionGraphBound)
            return;
        body.OnSpawnActivated();
    }

    (PlayerEntity Pawn, CrossFadeRecorder Controller) BuildHero(int objectId)
    {
        AnimatorOverrideController oc = LoadRaceOverride("FElf");
        Assert.IsNotNull(oc, "missing FElf player override controller");

        var root = new GameObject("Player_FElf_" + objectId);
        _roots.Add(root);
        var entity = root.AddComponent<PlayerEntity>();
        entity.Identity = new EntityIdentity { Id = objectId };
        entity.RaceId = CharacterRaceAnimation.FElf;

        var animGo = new GameObject("FElf_anim_player");
        animGo.transform.SetParent(root.transform, false);
        Transform bone = new GameObject("Bone").transform;
        bone.SetParent(animGo.transform, false);

        Animator animator = animGo.AddComponent<Animator>();
        animator.runtimeAnimatorController = oc;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        MotionGraphAvatar.Ensure(animator);
        var body = animGo.AddComponent<BaseAnimationController>();
        body.Initialize();
        EnsureGraph(body);
        Assert.IsTrue(body.IsMotionGraphBound, "hero motion graph must be bound for this test");

        _handles.Add(_animations.RegisterController(objectId, body, entity));
        return (entity, new CrossFadeRecorder(body));
    }

    (UserEntity Pawn, CrossFadeRecorder Controller) BuildRemote(int objectId)
    {
        AnimatorOverrideController oc = LoadRaceOverride("FElf");
        Assert.IsNotNull(oc, "missing FElf player override controller");

        var root = new GameObject("User_FElf_" + objectId);
        _roots.Add(root);
        var entity = root.AddComponent<UserEntity>();
        entity.Identity = new EntityIdentity { Id = objectId };
        entity.RaceId = CharacterRaceAnimation.FElf;

        Transform bone = new GameObject("Bone").transform;
        bone.SetParent(root.transform, false);

        Animator animator = root.AddComponent<Animator>();
        animator.runtimeAnimatorController = oc;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        MotionGraphAvatar.Ensure(animator);
        var body = root.AddComponent<NetworkAnimationController>();
        body.Initialize();
        EnsureGraph(body);
        Assert.IsTrue(body.IsMotionGraphBound, "remote motion graph must be bound for this test");

        _handles.Add(_animations.RegisterController(objectId, body, entity));
        return (entity, new CrossFadeRecorder(body));
    }

    (Entity Pawn, RecordingController Controller) BuildCreature<T>(int objectId, string templateName)
        where T : Entity
    {
        RuntimeAnimatorController creatureController = LoadCreatureController(templateName);
        Assert.IsNotNull(creatureController, "missing template animator controller " + templateName);

        var root = new GameObject(typeof(T).Name + "_" + objectId);
        _roots.Add(root);
        var entity = root.AddComponent<T>();
        entity.Identity = new EntityIdentity { Id = objectId };

        var animator = root.AddComponent<Animator>();
        animator.runtimeAnimatorController = creatureController;

        var controller = new RecordingController(animator);
        _handles.Add(_animations.RegisterController(objectId, controller, entity));
        return (entity, controller);
    }

    [Test]
    public void Own_social_action_crossfades_social01_on_the_local_hero()
    {
        var (hero, controller) = BuildHero(HeroObjectId);

        EntityActionVisual.PlaySocial(hero, ApplaudWireId);

        Assert.Contains("social01", controller.CrossFadedStates,
            "SocialAction 11 (Applaud) on the local hero must CrossFade social01 on the hero's "
            + "registered controller; got [" + string.Join(", ", controller.CrossFadedStates) + "]");
    }

    [Test]
    public void Remote_social_action_crossfades_social01_on_the_remote_player()
    {
        var (remote, controller) = BuildRemote(RemoteObjectId);

        EntityActionVisual.PlaySocial(remote, ApplaudWireId);

        Assert.Contains("social01", controller.CrossFadedStates,
            "SocialAction 11 (Applaud) on a remote player must CrossFade social01 on that "
            + "player's registered controller; got [" + string.Join(", ", controller.CrossFadedStates) + "]");
    }

    [Test]
    public void Npc_social_action_crossfades_social01_like_dev_before_the_unification()
    {
        var (npc, controller) = BuildCreature<NpcEntity>(NpcObjectId, "Npc_Basic");

        EntityActionVisual.PlaySocial(npc, ApplaudWireId);

        Assert.Contains("social01", controller.CrossFadedStates,
            "SocialAction 11 (Applaud) on an NPC must CrossFade social01 on the NPC's "
            + "registered controller (pre-PR: root NAC / TryPlayExactAnimatorState reached "
            + "the same controller); got [" + string.Join(", ", controller.CrossFadedStates) + "]");
    }

    [Test]
    public void Monster_social_action_skips_when_only_template_placeholder_is_bound()
    {
        var (monster, controller) = BuildCreature<MonsterEntity>(MonsterObjectId, "Monster_Basic");

        EntityActionVisual.PlaySocial(monster, ApplaudWireId);

        Assert.IsEmpty(controller.CrossFadedStates,
            "SocialAction 11 on a monster with no authored social clip must not CrossFade; got ["
            + string.Join(", ", controller.CrossFadedStates) + "]");
    }
}