using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.TestTools;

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
/// Creatures are the same shared path: Mobius sends SocialAction to NPCs and monsters too
/// (Npc.onRandomAnimation Npc.java:241 -> Creature.broadcastSocialAction Creature.java:626;
/// RandomAnimationTaskManager schedules monsters as well, Attackable.hasRandomAnimation
/// Attackable.java:1644), and before the #2200 unification a creature pawn reached its
/// registered controller via the root NAC or TryPlayExactAnimatorState/TryPlayCreatureAnim
/// — the same roster controller. Npc_Basic carries a social01 state, so an NPC gesture
/// plays; Monster_Basic has NO social01 state (its states are wait/walk/run/atk01/death/...),
/// so on dev a monster gesture hit the same HasState gate in PlaySocial and died with the
/// loud "animator state missing" LogError — the unified path preserves exactly that. The
/// creature tests below pin both pre-PR results on the unified path.
/// </summary>
public sealed class OwnSocialActionEditModeTests
{
    const int HeroObjectId = 219001;
    const int RemoteObjectId = 219002;
    const int NpcObjectId = 219003;
    const int MonsterObjectId = 219004;
    const int ApplaudWireId = 11; // Mobius SocialAction gesture ids: 2..15, 11 = APPLAUSE.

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
        public void ReplaceAnimClip(string animName, string overrideAnimName) { }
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
                UnityEngine.Object.DestroyImmediate(_roots[i]);
        _roots.Clear();
    }

    static AnimatorOverrideController LoadRaceOverride(string race) =>
        AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(
            "Assets/Resources/Data/Animations/Animator/Player/" + race + ".overrideController");

    static RuntimeAnimatorController LoadCreatureController(string templateName) =>
        AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
            "Assets/Resources/Data/Animations/Animator/_Template/" + templateName + ".controller");

    /// <summary>
    /// Builds a pawn shaped like the real spawn: Entity on the root, Animator on a child for
    /// the hero (race prefab layout) or on the root for the remote (User prefab layout), with
    /// a recording IAnimationController registered in the roster under the pawn's objectId —
    /// the same registration PlayerSpawner / UserSpawner perform.
    /// </summary>
    (Entity Pawn, RecordingController Controller) BuildPawn<T>(int objectId, bool animatorOnRoot)
        where T : Entity
    {
        var overrideController = LoadRaceOverride("FElf");
        Assert.IsNotNull(overrideController, "missing FElf player override controller");

        var root = new GameObject(typeof(T).Name + "_" + objectId);
        _roots.Add(root);
        var entity = root.AddComponent<T>();
        entity.Identity = new EntityIdentity { Id = objectId };
        entity.RaceId = CharacterRaceAnimation.FElf;

        var animGo = animatorOnRoot ? root : new GameObject("FElf_anim_user");
        if (!animatorOnRoot)
            animGo.transform.SetParent(root.transform, false);

        var animator = animGo.AddComponent<Animator>();
        animator.runtimeAnimatorController = overrideController;

        var controller = new RecordingController(animator);
        _handles.Add(_animations.RegisterController(objectId, controller, entity));
        return (entity, controller);
    }

    /// <summary>
    /// Builds a creature pawn (NPC/monster) shaped like the real spawn: Entity on the root,
    /// NetworkAnimationController + Animator on the root over Npc_Basic / Monster_Basic,
    /// registered in the roster — NpcSpawner / MonsterSpawner register exactly this way.
    /// </summary>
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
        var (hero, controller) = BuildPawn<PlayerEntity>(HeroObjectId, animatorOnRoot: false);

        EntityActionVisual.PlaySocial(hero, ApplaudWireId);

        Assert.Contains("social01", controller.CrossFadedStates,
            "SocialAction 11 (Applaud) on the local hero must CrossFade social01 on the hero's "
            + "registered controller; got [" + string.Join(", ", controller.CrossFadedStates) + "]");
    }

    [Test]
    public void Remote_social_action_crossfades_social01_on_the_remote_player()
    {
        var (remote, controller) = BuildPawn<UserEntity>(RemoteObjectId, animatorOnRoot: true);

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
    public void Monster_social_action_hits_the_same_missing_state_gate_as_dev()
    {
        // Monster_Basic has no social01 state. On dev the same HasState gate in PlaySocial
        // rejected the gesture with a loud LogError and no CrossFade — pin that result.
        var (monster, controller) = BuildCreature<MonsterEntity>(MonsterObjectId, "Monster_Basic");

        LogAssert.Expect(LogType.Error, new Regex(".*animator state missing name=social01 controller=Monster_Basic.*"));
        EntityActionVisual.PlaySocial(monster, ApplaudWireId);

        Assert.IsEmpty(controller.CrossFadedStates,
            "SocialAction 11 (Applaud) on a monster must not CrossFade: Monster_Basic has no "
            + "social01 state, exactly as on dev before the unification; got ["
            + string.Join(", ", controller.CrossFadedStates) + "]");
    }
}
