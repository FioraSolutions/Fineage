using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.TestTools;

/// <summary>
/// Weapon pose regressions after the social-gesture graph sync fix:
/// 1) first spawn frame of the local hero (PlayerEntity + PlayerAnimationController) must not commit the default
///    unarmed wait_hand pose of the freshly bound motion graph;
/// 2) a social gesture during an active walk -> wait transition must keep the transition on the rebuilt graph;
/// 3) a lobby pawn built while AnimTween is not loaded falls back to the hand clip, logs an error and is not cached,
///    so the next build after AnimTween loads gets the weapon wait clip.
/// Assertions read the motion graph (<see cref="AnimatorControllerPlayable"/>) or the rendered bones, not only the Animator.
/// </summary>
public sealed class WeaponPoseSpawnLobbyGraphEditModeTests
{
    const int HeroObjectId = 461101;
    const int GestureObjectId = 461102;
    const int RemoteObjectId = 461103;
    const int GreetingWireId = 2;

    static readonly BindingFlags InstanceNonPublic = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly BindingFlags StaticNonPublic = BindingFlags.Static | BindingFlags.NonPublic;

    AnimationManager _animations;
    IAnimationManager _previousAnimations;
    IAnimationManager _previousPacketAnimations;
    PlayerAnimationController _previousPlayerAnimation;
    AnimTweenTable _savedAnimTweens;
    ItemTable _savedItems;
    readonly List<GameObject> _roots = new List<GameObject>();
    readonly List<EntityHandle> _handles = new List<EntityHandle>();

    [SetUp]
    public void SetUp()
    {
        _animations = new AnimationManager();
        _previousAnimations = ControllerPacketServices.Animations;
        _previousPacketAnimations = AnimationPacketServices.Animations;
        _previousPlayerAnimation = AnimationPacketServices.PlayerAnimation;
        _savedAnimTweens = TablePacketServices.AnimTweens;
        _savedItems = TablePacketServices.Items;
        ControllerPacketServices.Bind(animations: _animations);
        AnimationPacketServices.Bind(animations: _animations);
    }

    [TearDown]
    public void TearDown()
    {
        for (int i = 0; i < _handles.Count; i++)
            _animations.UnregisterController(_handles[i]);
        _handles.Clear();
        ControllerPacketServices.Bind(animations: _previousAnimations);
        AnimationPacketServices.Bind(animations: _previousPacketAnimations, playerAnimation: _previousPlayerAnimation);
        TablePacketServices.Bind(items: _savedItems, animTweens: _savedAnimTweens);
        SocialActionLocomotionArbitration.Forget(HeroObjectId);
        SocialActionLocomotionArbitration.Forget(GestureObjectId);
        for (int i = 0; i < _roots.Count; i++)
        {
            if (_roots[i] != null)
                Object.DestroyImmediate(_roots[i]);
        }
        _roots.Clear();
    }

    static void EnsureGraph(BaseAnimationController body)
    {
        if (body.IsMotionGraphBound)
            return;
        body.OnSpawnActivated();
    }

    static AnimatorControllerPlayable GraphController(BaseAnimationController body)
    {
        CastClipPlayable graph = body.EditModeCastPlayable;
        Assert.IsNotNull(graph, "motion graph");
        return graph.EditModeControllerPlayable;
    }

    static string StateLabel(AnimatorStateInfo s) =>
        s.shortNameHash + "@" + s.normalizedTime.ToString("F2")
        + (s.IsName("wait_hand") ? " (wait_hand)" : string.Empty);

    static Transform FindRecursive(Transform t, string name)
    {
        if (t.name == name)
            return t;
        for (int i = 0; i < t.childCount; i++)
        {
            Transform found = FindRecursive(t.GetChild(i), name);
            if (found != null)
                return found;
        }
        return null;
    }

    // ---------- 1) first spawn frame ----------

    static void SetWeaponAnim(Gear gear, string weapon)
    {
        FieldInfo weaponAnim = typeof(Gear).GetField("_weaponAnim", InstanceNonPublic);
        Assert.IsNotNull(weaponAnim, "Gear._weaponAnim");
        weaponAnim.SetValue(gear, weapon);
    }

    /// <summary>
    /// Spawn bootstrap resolves wait/atkwait via <see cref="LineageWarriorBodyWeapon.Token"/>; prefab defaults
    /// may still carry starter weapons, which would ignore <see cref="Gear._weaponAnim"/>.
    /// </summary>
    static void ClearEquippedWeapons(Gear gear)
    {
        foreach (string fieldName in new[] { "_rightHandWeapon", "_leftHandWeapon", "_leftHandShield" })
        {
            FieldInfo field = typeof(Gear).GetField(fieldName, InstanceNonPublic);
            Assert.IsNotNull(field, "Gear." + fieldName);
            field.SetValue(gear, null);
        }
    }

    /// <summary>
    /// Spawn idle must put the rendered pose straight into <paramref name="expectedState"/> (no transition left from
    /// the default wait_hand), both right after the bootstrap and after a 0.02 s graph step.
    /// </summary>
    void AssertSpawnPose(BaseAnimationController body, Transform hand, string expectedState, string otherState, string label)
    {
        Animator animator = body.GetAnimator();
        CastClipPlayable gp = body.EditModeCastPlayable;
        Assert.IsNotNull(gp, label + ": motion graph");
        AnimatorControllerPlayable graph = gp.EditModeControllerPlayable;

        Quaternion spawnHand = hand.localRotation;
        bool spawnTransition = graph.IsInTransition(0);
        bool spawnCurrent = graph.GetCurrentAnimatorStateInfo(0).IsName(expectedState);

        gp.Evaluate(0.02f);
        Quaternion steppedHand = hand.localRotation;
        bool stepTransition = graph.IsInTransition(0);
        bool stepCurrent = graph.GetCurrentAnimatorStateInfo(0).IsName(expectedState);

        animator.Play(expectedState, 0, 0f);
        animator.Update(0f);
        Quaternion expectedPose = hand.localRotation;
        animator.Play(otherState, 0, 0f);
        animator.Update(0f);
        Quaternion otherPose = hand.localRotation;

        float spawnToExpected = Quaternion.Angle(spawnHand, expectedPose);
        float spawnToOther = Quaternion.Angle(spawnHand, otherPose);
        float stepToExpected = Quaternion.Angle(steppedHand, expectedPose);
        Debug.Log("[WeaponPoseSpawn] " + label + ": spawn angle to " + expectedState + "=" + spawnToExpected.ToString("F2")
            + " to " + otherState + "=" + spawnToOther.ToString("F2")
            + "; after Evaluate(0.02) angle to " + expectedState + "=" + stepToExpected.ToString("F2")
            + "; graph transition at spawn=" + spawnTransition + " after step=" + stepTransition);

        Assert.IsFalse(spawnTransition, label + ": graph must not be in a transition right after spawn");
        Assert.IsTrue(spawnCurrent, label + ": graph must be in " + expectedState + " right after spawn");
        Assert.Less(spawnToExpected, 1f, label + ": first spawn frame hand must be in " + expectedState
            + " (angle " + spawnToExpected.ToString("F2") + ")");
        Assert.IsFalse(stepTransition, label + ": graph must not be in a transition after Evaluate(0.02)");
        Assert.IsTrue(stepCurrent, label + ": graph must stay in " + expectedState + " after Evaluate(0.02)");
        Assert.Less(stepToExpected, 1f, label + ": hand after Evaluate(0.02) must be in " + expectedState
            + " (angle " + stepToExpected.ToString("F2") + ")");
    }

    (GameObject Root, PlayerEntity Hero, PlayerAnimationController Body, PlayerGear Gear) SpawnHeroPrefab(int objectId)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Resources/Data/Animations/Elf/FElf/Player_FElf.prefab");
        Assert.IsNotNull(prefab, "Player_FElf prefab");
        GameObject root = Object.Instantiate(prefab);
        MotionGraphAvatar.EnsureForBarePawn(root);
        _roots.Add(root);
        root.SetActive(true);
        PlayerEntity hero = root.GetComponent<PlayerEntity>();
        Assert.IsNotNull(hero, "hero layout: PlayerEntity on the root");
        PlayerAnimationController body = root.GetComponentInChildren<PlayerAnimationController>(true);
        Assert.IsNotNull(body, "hero layout: PlayerAnimationController");
        PlayerGear gear = root.GetComponent<PlayerGear>();
        Assert.IsNotNull(gear, "hero PlayerGear");
        hero.Identity = new EntityIdentity { Id = objectId, EntityType = EntityType.Player };
        // Entity.Initialize binds _gear (PlayerEntity singleton side effects are not needed here).
        typeof(Entity).GetField("_gear", InstanceNonPublic).SetValue(hero, gear);
        gear.Initialize(objectId, CharacterRaceAnimation.FElf);
        ClearEquippedWeapons(gear);
        return (root, hero, body, gear);
    }

    [Test]
    public void Hero_spawn_first_frame_1HS_is_weapon_wait_without_transition()
    {
        var (root, hero, body, gear) = SpawnHeroPrefab(HeroObjectId);
        SetWeaponAnim(gear, "1HS");
        Transform hand = FindRecursive(root.transform, "Bip01_R_Hand");
        Assert.IsNotNull(hand, "Bip01_R_Hand");
        _handles.Add(_animations.RegisterController(HeroObjectId, body, hero));

        EntitySpawnShared.InitializePlayerAnimation(body, hero);
        Assert.IsTrue(body.IsMotionGraphBound, "hero motion graph bound at spawn");
        AssertSpawnPose(body, hand, "wait_1HS", "wait_hand", "hero 1HS");
    }

    [Test]
    public void Hero_spawn_first_frame_unarmed_is_wait_hand_without_transition()
    {
        var (root, hero, body, gear) = SpawnHeroPrefab(HeroObjectId);
        SetWeaponAnim(gear, "hand");
        Transform hand = FindRecursive(root.transform, "Bip01_R_Hand");
        Assert.IsNotNull(hand, "Bip01_R_Hand");
        _handles.Add(_animations.RegisterController(HeroObjectId, body, hero));

        EntitySpawnShared.InitializePlayerAnimation(body, hero);
        AssertSpawnPose(body, hand, "wait_hand", "wait_1HS", "hero unarmed");
    }

    [Test]
    public void Hero_spawn_first_frame_auto_attack_1HS_is_atkwait_without_transition()
    {
        var (root, hero, body, gear) = SpawnHeroPrefab(HeroObjectId);
        SetWeaponAnim(gear, "1HS");
        hero.isAutoAttack = true;
        Transform hand = FindRecursive(root.transform, "Bip01_R_Hand");
        Assert.IsNotNull(hand, "Bip01_R_Hand");
        _handles.Add(_animations.RegisterController(HeroObjectId, body, hero));

        EntitySpawnShared.InitializePlayerAnimation(body, hero);
        AssertSpawnPose(body, hand, "atkwait_1HS", "wait_hand", "hero 1HS auto-attack");
    }

    [Test]
    public void Remote_player_spawn_pose_is_weapon_wait_after_first_graph_bind()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Resources/Data/Animations/Elf/FElf/User_FElf.prefab");
        Assert.IsNotNull(prefab, "User_FElf prefab");
        GameObject root = Object.Instantiate(prefab);
        MotionGraphAvatar.EnsureForBarePawn(root);
        _roots.Add(root);
        root.SetActive(true);
        UserEntity user = root.GetComponent<UserEntity>();
        Assert.IsNotNull(user, "remote layout: UserEntity on the root");
        NetworkAnimationController body = root.GetComponentInChildren<NetworkAnimationController>(true);
        Assert.IsNotNull(body, "remote layout: NetworkAnimationController");
        user.Identity = new EntityIdentity { Id = RemoteObjectId, EntityType = EntityType.User };
        user.RaceId = CharacterRaceAnimation.FElf;
        UserGear gear = root.GetComponent<UserGear>();
        Assert.IsNotNull(gear, "remote UserGear");
        gear.Initialize(RemoteObjectId, CharacterRaceAnimation.FElf);
        ClearEquippedWeapons(gear);
        SetWeaponAnim(gear, "1HS");
        typeof(Entity).GetField("_gear", InstanceNonPublic).SetValue(user, gear);
        Transform hand = FindRecursive(root.transform, "Bip01_R_Hand");
        Assert.IsNotNull(hand, "Bip01_R_Hand");

        _handles.Add(_animations.RegisterController(RemoteObjectId, body, user));
        EntitySpawnShared.InitializePlayerAnimation(body, user);
        Animator animator = body.GetAnimator();
        Assert.IsFalse(animator.IsInTransition(0), "remote animator must not be in a transition after spawn idle");
        Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("wait_1HS"), "remote animator is in wait_1HS after spawn idle");

        EnsureGraph(body);
        Assert.IsTrue(body.IsMotionGraphBound, "remote motion graph bound");
        AssertSpawnPose(body, hand, "wait_1HS", "wait_hand", "remote 1HS after first graph bind");
    }

    // ---------- 2) gesture during walk -> wait ----------

    [Test]
    public void Gesture_during_walk_to_wait_transition_keeps_the_transition_on_the_graph()
    {
        AnimatorOverrideController oc = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(
            "Assets/Resources/Data/Animations/Animator/Player/FElf.overrideController");
        Assert.IsNotNull(oc, "FElf override");

        var root = new GameObject("Player_FElf_" + GestureObjectId);
        _roots.Add(root);
        var hero = root.AddComponent<PlayerEntity>();
        hero.Identity = new EntityIdentity { Id = GestureObjectId };
        hero.RaceId = CharacterRaceAnimation.FElf;
        var animGo = new GameObject("FElf_anim_player");
        animGo.transform.SetParent(root.transform, false);
        new GameObject("Bone").transform.SetParent(animGo.transform, false);
        Animator animator = animGo.AddComponent<Animator>();
        animator.runtimeAnimatorController = oc;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        MotionGraphAvatar.Ensure(animator);
        var body = animGo.AddComponent<BaseAnimationController>();
        body.Initialize();
        EnsureGraph(body);
        _handles.Add(_animations.RegisterController(GestureObjectId, body, hero));

        Assert.IsTrue(animator.HasState(0, Animator.StringToHash("walk_1HS")), "walk_1HS state");
        Assert.IsTrue(animator.HasState(0, Animator.StringToHash("wait_1HS")), "wait_1HS state");
        animator.Play("walk_1HS", 0, 0f);
        animator.Update(0f);
        animator.CrossFadeInFixedTime("wait_1HS", 0.3f, 0);
        animator.Update(0.05f);
        Assert.IsTrue(animator.IsInTransition(0), "animator is in walk_1HS -> wait_1HS transition");
        Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("walk_1HS"), "transition source is walk_1HS");

        EntityActionVisual.PlaySocial(hero, GreetingWireId);
        animator.Update(0.02f);
        body.EvaluateMotionGraph(0.02f);

        AnimatorControllerPlayable graph = GraphController(body);
        Assert.IsTrue(graph.IsInTransition(0),
            "graph must blend into social01, current=" + StateLabel(graph.GetCurrentAnimatorStateInfo(0)));
        Assert.IsTrue(graph.GetNextAnimatorStateInfo(0).IsName("social01"),
            "graph next state is social01, next=" + StateLabel(graph.GetNextAnimatorStateInfo(0)));
        Assert.IsFalse(graph.GetCurrentAnimatorStateInfo(0).IsName("wait_hand"),
            "graph must not fall back to default wait_hand during the gesture");
        Assert.IsTrue(graph.GetCurrentAnimatorStateInfo(0).IsName("wait_1HS"),
            "the running walk_1HS -> wait_1HS transition is finished on wait_1HS before the swap, so the gesture"
            + " blends wait_1HS -> social01, current=" + StateLabel(graph.GetCurrentAnimatorStateInfo(0)));
    }

    // ---------- 3) lobby AnimTween miss ----------

    static IDictionary SharedOverrides()
    {
        FieldInfo f = typeof(LobbyPawnAnimatorSetup).GetField("s_sharedOverrides", StaticNonPublic);
        Assert.IsNotNull(f, "LobbyPawnAnimatorSetup.s_sharedOverrides");
        return (IDictionary)f.GetValue(null);
    }

    static bool CacheHolds(IDictionary cache, RuntimeAnimatorController value)
    {
        foreach (DictionaryEntry e in cache)
        {
            if (ReferenceEquals(e.Value, value))
                return true;
        }
        return false;
    }

    GameObject CreateLobbyPawn()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Resources/Data/Animations/Human/MFighter/Pawn_MFighter.prefab");
        Assert.IsNotNull(prefab, "Pawn_MFighter prefab");
        GameObject instance = Object.Instantiate(prefab);
        MotionGraphAvatar.EnsureForBarePawn(instance);
        _roots.Add(instance);
        instance.SetActive(false);
        instance.AddComponent<SelectableCharacterEntity>();
        UserGear gear = instance.GetComponent<UserGear>();
        Assert.IsNotNull(gear, "UserGear");
        gear.Initialize(0, CharacterRaceAnimation.MFighter);
        return instance;
    }

    static AnimationClip OverrideClip(RuntimeAnimatorController controller, string slot)
    {
        var ovr = controller as AnimatorOverrideController;
        Assert.IsNotNull(ovr, "lobby controller is an override");
        var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>(ovr.overridesCount);
        ovr.GetOverrides(pairs);
        foreach (var pair in pairs)
        {
            if (pair.Key != null && string.Equals(pair.Key.name, slot, System.StringComparison.OrdinalIgnoreCase))
                return pair.Value;
        }
        return null;
    }

    [Test]
    public void Lobby_armed_pawn_built_before_AnimTween_loads_is_not_cached_and_rebuild_gets_weapon_wait()
    {
        var items = new ItemTable();
        items.Initialize();
        var loaded = new AnimTweenTable();
        loaded.Initialize();
        Assert.Greater(loaded.Count, 0, "AnimTween table loaded");
        LineageWarriorAnimAlias.EnsureLoaded();

        IDictionary cache = SharedOverrides();
        var savedCache = new List<DictionaryEntry>();
        foreach (DictionaryEntry e in cache)
            savedCache.Add(e);
        cache.Clear();
        try
        {
            TablePacketServices.Bind(items: items, animTweens: loaded);
            AnimationClip weaponWait = LobbyPlayerWaitClipResolver.Load(CharacterRaceAnimation.MFighter, "1HS");
            AnimationClip handWait = LobbyPlayerWaitClipResolver.Load(CharacterRaceAnimation.MFighter, "hand");
            Assert.IsNotNull(weaponWait, "1HS wait clip");
            Assert.IsNotNull(handWait, "hand wait clip");
            Assert.AreNotSame(handWait, weaponWait, "armed wait clip differs from hand wait clip");

            // AnimTween bound but not loaded yet (lobby shown before the table phase finished).
            TablePacketServices.Bind(items: items, animTweens: new AnimTweenTable());
            GameObject first = CreateLobbyPawn();
            LogAssert.Expect(LogType.Warning, new Regex(@"\[LobbyWaitClip\] AnimTween miss"));
            LogAssert.Expect(LogType.Warning, new Regex(@"\[LobbyWaitClip\] AnimTween miss"));
            LogAssert.Expect(LogType.Error, new Regex(@"\[LobbyWaitClip\].*AnimTween miss.*race=MFighter.*weapon=1HS"));
            LobbyPawnAnimatorSetup.PrepareInactivePawn(first, CharacterRaceAnimation.MFighter, "1HS");
            RuntimeAnimatorController fallback = first.GetComponentInChildren<Animator>(true).runtimeAnimatorController;
            Assert.IsNotNull(fallback, "fallback override assigned");
            Assert.IsFalse(CacheHolds(cache, fallback), "hand fallback override must not be cached");

            // Table loaded: rebuilding must resolve the weapon wait clip, not reuse the fallback.
            TablePacketServices.Bind(items: items, animTweens: loaded);
            GameObject second = CreateLobbyPawn();
            LobbyPawnAnimatorSetup.PrepareInactivePawn(second, CharacterRaceAnimation.MFighter, "1HS");
            RuntimeAnimatorController rebuilt = second.GetComponentInChildren<Animator>(true).runtimeAnimatorController;
            Assert.AreNotSame(fallback, rebuilt, "rebuild after AnimTween load must not reuse the fallback override");
            Assert.AreSame(weaponWait, OverrideClip(rebuilt, "wait_hand"), "default wait_hand slot plays the 1HS wait clip");
            Assert.AreSame(weaponWait, OverrideClip(rebuilt, "wait_1HS"), "wait_1HS slot plays the 1HS wait clip");
            Assert.IsTrue(CacheHolds(cache, rebuilt), "correct weapon override is cached");
        }
        finally
        {
            cache.Clear();
            foreach (DictionaryEntry e in savedCache)
                cache[e.Key] = e.Value;
        }
    }
}
