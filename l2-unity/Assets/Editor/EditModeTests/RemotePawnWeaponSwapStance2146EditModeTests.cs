using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2146: remote <c>User_*</c> pawns standing idle must re-pose to <c>wait_&lt;weapon&gt;</c> when paperdoll
/// weapons change at runtime (<c>UserEntity.RefreshVisuals</c> → <c>EquipAllWeapons</c> →
/// <c>PlayerLocomotionPoseSync.SyncFromPlayingClip</c>), without requiring movement.
/// </summary>
public sealed class RemotePawnWeaponSwapStance2146EditModeTests
{
    const int ObjectIdBase = 2146000;
    const int ImperialCrusaderShield = 6377;
    const int StarterDualFist = 244;

    AnimationManager _animations;
    IAnimationManager _previousAnimations;
    ItemTable _items;
    WeapongrpTable _weaponGrps;
    ItemTable _savedItems;
    AnimTweenTable _savedAnimTweens;
    WeapongrpTable _savedWeaponGrps;
    ItemNameTable _savedItemNames;

    readonly List<GameObject> _roots = new List<GameObject>();
    readonly List<EntityHandle> _handles = new List<EntityHandle>();
    int _nextObjectId = ObjectIdBase;

    int _weapon1Hs;
    int _weapon2Hs;
    int _weaponBow;
    int _weaponDual;

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        _savedItems = TablePacketServices.Items;
        _savedAnimTweens = TablePacketServices.AnimTweens;
        _savedWeaponGrps = TablePacketServices.WeaponGrps;
        _savedItemNames = TablePacketServices.ItemNames;

        AnimTweenTable animTweens = AnimTweenTable.Instance;
        animTweens.Initialize();
        var itemNames = new ItemNameTable();
        itemNames.Initialize();
        _weaponGrps = WeapongrpTable.TryLoadForEditModeTests();
        Assert.IsNotNull(_weaponGrps, "Weapongrp_interlude.txt required");

        _items = new ItemTable();
        _items.Initialize();
        TablePacketServices.Bind(
            items: _items,
            animTweens: animTweens,
            itemNames: itemNames,
            weaponGrps: _weaponGrps);
        _items.CacheItems();

        LineageWarriorAnimAlias.EnsureLoaded();

        _weapon1Hs = FirstWeaponWithHandness(1);
        _weapon2Hs = FirstWeaponWithHandness(2);
        _weaponDual = FirstWeaponWithHandness(3);
        _weaponBow = FirstWeaponWithHandness(5);
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        WeapongrpTable.UnloadForEditModeTests();
        TablePacketServices.Bind(
            items: _savedItems,
            animTweens: _savedAnimTweens,
            weaponGrps: _savedWeaponGrps,
            itemNames: _savedItemNames);
    }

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
        string path = "Assets/Resources/Data/Animations/Animator/Player/" + profile + ".overrideController";
        var oc = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
        Assert.IsNotNull(oc, path);
        return oc;
    }

    (UserEntity Entity, NetworkAnimationController Controller, int ObjectId) BuildRemotePawn()
    {
        int objectId = _nextObjectId++;
        var root = new GameObject("User_MFighter_" + objectId);
        _roots.Add(root);
        root.SetActive(true);

        var entity = root.AddComponent<UserEntity>();
        entity.Identity = new EntityIdentity { Id = objectId, EntityType = EntityType.User };
        entity.RaceId = CharacterRaceAnimation.MFighter;
        entity.Appearance = new PlayerAppearance();

        var gear = root.AddComponent<UserGear>();
        gear.Initialize(objectId, CharacterRaceAnimation.MFighter);

        var animator = root.AddComponent<Animator>();
        animator.runtimeAnimatorController = LoadOverride(CharacterRaceAnimation.MFighter);
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        var controller = root.AddComponent<NetworkAnimationController>();
        _handles.Add(_animations.RegisterController(objectId, controller, entity));

        entity.Initialize();
        EntitySpawnShared.InitializePlayerAnimation(controller, entity);
        return (entity, controller, objectId);
    }

    static void SetPaperdoll(UserEntity user, int rHand, int lHand)
    {
        var appearance = user.Appearance as PlayerAppearance;
        Assert.IsNotNull(appearance, "PlayerAppearance required");
        appearance.RHand = rHand;
        appearance.LHand = lHand;
    }

    static void StandIdleWait(AnimationManager animations, int objectId, NetworkAnimationController controller)
    {
        animations.PlayAnimation(objectId, AnimationNames.WAIT.ToString(), true);
        Animator animator = controller.GetAnimator();
        for (int i = 0; i < 12; i++)
            animator.Update(0.02f);
        Assert.IsFalse(animator.IsInTransition(0), "standing idle must settle before weapon swap");
    }

    static void StepAnimator(NetworkAnimationController controller, int steps = 10)
    {
        Animator animator = controller.GetAnimator();
        for (int i = 0; i < steps; i++)
            animator.Update(0.02f);
    }

    void AssertStandingWaitForWeapon(
        UserEntity user,
        NetworkAnimationController controller,
        int objectId,
        string expectToken,
        string label)
    {
        Assert.IsNotNull(user);
        Assert.IsNotNull(controller);
        string stateName = PlayerLocomotionPose.Resolve(expectToken, PlayerLocomotionPose.WaitFamily);
        Assert.IsNotNull(stateName, label + ": wait state for token " + expectToken);

        Animator animator = controller.GetAnimator();
        Assert.IsTrue(
            animator.GetCurrentAnimatorStateInfo(0).IsName(stateName),
            label + ": animator must settle in " + stateName + ", current="
            + animator.GetCurrentAnimatorStateInfo(0).fullPathHash);

        string clipName = PlayerLocomotionPoseSync.ClipNameFromAnimator(animator, 0);
        Assert.IsNotNull(clipName, label + ": layer 0 must play a clip");
        string playingSuffix = PlayerLocomotionPose.PlayingWeaponSuffix(clipName, PlayerLocomotionPose.WaitFamily);
        Assert.IsNotNull(playingSuffix, label + ": clip must be a wait locomotion clip: " + clipName);
        Assert.IsTrue(
            string.Equals(playingSuffix, expectToken, System.StringComparison.OrdinalIgnoreCase),
            label + ": playing clip suffix must match final gear (clip=" + clipName + ")");

        string equipSuffix = _animations.GetEquipAnimName(objectId);
        Assert.IsTrue(
            string.Equals(equipSuffix, expectToken, System.StringComparison.OrdinalIgnoreCase),
            label + ": roster equip suffix must match gear");
        Assert.IsTrue(
            string.Equals(user.WeaponAnim, expectToken, System.StringComparison.OrdinalIgnoreCase),
            label + ": UserGear weapon anim suffix");

        AnimationClip expectedWait = LobbyPlayerWaitClipResolver.Load(CharacterRaceAnimation.MFighter, expectToken);
        Assert.IsNotNull(expectedWait, label + ": wait clip for token " + expectToken);
        var ovr = animator.runtimeAnimatorController as AnimatorOverrideController;
        Assert.IsNotNull(ovr, label + ": player override controller");
        AssertOverrideClip(ovr, stateName, expectedWait, label);
    }

    static void AssertOverrideClip(
        AnimatorOverrideController ovr,
        string templateStateName,
        AnimationClip expected,
        string label)
    {
        var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>(ovr.overridesCount);
        ovr.GetOverrides(pairs);
        for (int i = 0; i < pairs.Count; i++)
        {
            if (pairs[i].Key != null
                && string.Equals(pairs[i].Key.name, templateStateName, System.StringComparison.OrdinalIgnoreCase))
            {
                Assert.AreSame(expected, pairs[i].Value, label + ": override slot " + templateStateName);
                return;
            }
        }

        Assert.Fail(label + ": override missing slot " + templateStateName);
    }

    static void BindOverrideClip(AnimatorOverrideController ovr, string templateStateName, AnimationClip clip)
    {
        var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>(ovr.overridesCount);
        ovr.GetOverrides(pairs);
        bool found = false;
        for (int i = 0; i < pairs.Count; i++)
        {
            if (pairs[i].Key != null
                && string.Equals(pairs[i].Key.name, templateStateName, System.StringComparison.OrdinalIgnoreCase))
            {
                pairs[i] = new KeyValuePair<AnimationClip, AnimationClip>(pairs[i].Key, clip);
                found = true;
                break;
            }
        }

        Assert.IsTrue(found, "template state " + templateStateName + " missing from override");
        ovr.ApplyOverrides(pairs);
    }

    [Test]
    public void IsAlreadyPlaying_wait1HS_with_Hand_clip_is_not_treated_as_settled()
    {
        var (user, controller, _) = BuildRemotePawn();
        SetPaperdoll(user, 0, 0);
        StandIdleWait(_animations, user.Identity.Id, controller);

        Animator animator = controller.GetAnimator();
        var ovr = (AnimatorOverrideController)animator.runtimeAnimatorController;
        AnimationClip handWait = LobbyPlayerWaitClipResolver.Load(CharacterRaceAnimation.MFighter, "hand");
        Assert.IsNotNull(handWait);
        BindOverrideClip(ovr, "wait_1HS", handWait);

        animator.Play("wait_1HS", 0, 0f);
        animator.Update(0f);
        Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("wait_1HS"));
        Assert.AreEqual(
            "Hand",
            PlayerLocomotionPose.PlayingWeaponSuffix(
                PlayerLocomotionPoseSync.ClipNameFromAnimator(animator, 0),
                PlayerLocomotionPose.WaitFamily));

        Assert.IsFalse(
            PlayerLocomotionCrossFade.IsAlreadyPlaying(controller, "wait_1HS"),
            "#2146: stale wait_1HS state with Hand clip must not skip the correcting crossfade");
    }

    [Test]
    public void Remote_standing_idle_swap_from_hand_to_each_weapon_type_reposes_wait_stance()
    {
        var scenarios = new (string label, int rHand, int lHand, string token)[]
        {
            ("hand_to_1HS", _weapon1Hs, 0, "1HS"),
            ("hand_to_2HS", _weapon2Hs, 0, "2HS"),
            ("hand_to_bow", _weaponBow, 0, "bow"),
            ("hand_to_dual", _weaponDual, 0, "dual"),
            ("hand_to_fist_dual_take", StarterDualFist, 0, "dual"),
            ("shield_only", 0, ImperialCrusaderShield, "1HS"),
        };

        foreach ((string label, int rHand, int lHand, string token) in scenarios)
        {
            var (user, controller, objectId) = BuildRemotePawn();
            SetPaperdoll(user, 0, 0);
            StandIdleWait(_animations, objectId, controller);

            SetPaperdoll(user, rHand, lHand);
            user.RefreshVisuals();
            StepAnimator(controller);

            AssertStandingWaitForWeapon(user, controller, objectId, token, label);
        }
    }

    [Test]
    public void Remote_standing_idle_unequip_from_1HS_reposes_wait_hand()
    {
        var (user, controller, objectId) = BuildRemotePawn();
        SetPaperdoll(user, _weapon1Hs, 0);
        user.RefreshVisuals();
        StepAnimator(controller);
        AssertStandingWaitForWeapon(user, controller, objectId, "1HS", "equipped_1HS");

        SetPaperdoll(user, 0, 0);
        user.RefreshVisuals();
        StepAnimator(controller);
        AssertStandingWaitForWeapon(user, controller, objectId, "hand", "unequip_to_hand");
    }

    [Test]
    public void Remote_standing_idle_live_weapon_chain_does_not_stick_on_intermediate_hand()
    {
        var (user, controller, objectId) = BuildRemotePawn();
        var chain = new (int rHand, int lHand, string token)[]
        {
            (0, 0, "hand"),
            (_weapon1Hs, 0, "1HS"),
            (_weapon2Hs, 0, "2HS"),
            (_weaponBow, 0, "bow"),
            (_weaponDual, 0, "dual"),
            (0, 0, "hand"),
        };

        for (int i = 0; i < chain.Length; i++)
        {
            (int rHand, int lHand, string token) = chain[i];
            if (i == 0)
            {
                SetPaperdoll(user, rHand, lHand);
                user.RefreshVisuals();
            }
            else
            {
                SetPaperdoll(user, rHand, lHand);
                user.RefreshVisuals();
            }

            StepAnimator(controller);
            AssertStandingWaitForWeapon(user, controller, objectId, token, "chain_step_" + i + "_" + token);
        }
    }

    [Test]
    public void Remote_stale_wait1HS_hand_clip_refresh_visuals_syncs_final_1HS_clip()
    {
        var (user, controller, objectId) = BuildRemotePawn();
        SetPaperdoll(user, 0, 0);
        StandIdleWait(_animations, objectId, controller);

        Animator animator = controller.GetAnimator();
        var ovr = (AnimatorOverrideController)animator.runtimeAnimatorController;
        AnimationClip handWait = LobbyPlayerWaitClipResolver.Load(CharacterRaceAnimation.MFighter, "hand");
        BindOverrideClip(ovr, "wait_1HS", handWait);
        animator.Play("wait_1HS", 0, 0f);
        animator.Update(0f);

        SetPaperdoll(user, _weapon1Hs, 0);
        user.RefreshVisuals();
        StepAnimator(controller, 16);

        AssertStandingWaitForWeapon(user, controller, objectId, "1HS", "stale_wait1HS_hand_clip");
    }

    [Test]
    public void UserEntity_RefreshVisuals_calls_pose_sync_after_gear_apply()
    {
        string path = System.IO.Path.Combine(
            Application.dataPath,
            "Scripts/Game/Entity/UserEntity.Lifecycle.Core.cs");
        string source = System.IO.File.ReadAllText(path);
        int syncIndex = source.IndexOf("PlayerLocomotionPoseSync.SyncFromPlayingClip", System.StringComparison.Ordinal);
        int equipIndex = source.IndexOf("EquipAllWeapons();", System.StringComparison.Ordinal);
        Assert.Greater(syncIndex, 0);
        Assert.Greater(equipIndex, 0);
        Assert.Greater(syncIndex, equipIndex, "pose sync must run after weapons are applied");
    }

    static int FirstWeaponWithHandness(int handness)
    {
        WeapongrpTable table = WeapongrpTable.TryLoadForEditModeTests();
        foreach (var kv in table.WeaponGrps)
        {
            if (kv.Value != null && kv.Value.Handness == handness)
                return kv.Key;
        }

        Assert.Fail("no weapon with handness " + handness);
        return 0;
    }
}