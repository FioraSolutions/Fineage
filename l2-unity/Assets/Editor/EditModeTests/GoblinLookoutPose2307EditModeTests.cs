using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2307 — Goblin Lookout (npc 20328, LineageMonster.goblin / goblin_m00) rendered crumpled and spammed
/// "The TransformStreamHandle cannot be resolved" every frame. goblin_m00 is shared by the goblin family
/// through the monster pool: a pooled goblin is re-bound by BaseAnimationController.Initialize while the
/// weapon of its previous life is still attached to "Sword Bone", and the next EquipAllWeapons can destroy
/// that weapon. The bone scale lock must keep animating the real goblin rig without touching attachments.
/// </summary>
public sealed class GoblinLookoutPose2307EditModeTests
{
    const string PrefabPath = "Assets/Resources/Data/Animations/LineageMonsters/goblin_m00/goblin_m00.prefab";
    const string SwordBone = "goblin_m00.ao/Bip01/Bip01 Pelvis/Bip01 Spine/Bip01 Spine1/bip01 spine2/Bip01 Neck/Bip01 R Clavicle/Bip01 R UpperArm/Bip01 R Forearm/Bip01 R Hand/Sword Bone";
    const string RightHand = "goblin_m00.ao/Bip01/Bip01 Pelvis/Bip01 Spine/Bip01 Spine1/bip01 spine2/Bip01 Neck/Bip01 R Clavicle/Bip01 R UpperArm/Bip01 R Forearm/Bip01 R Hand";
    const string LeftThigh = "goblin_m00.ao/Bip01/Bip01 Pelvis/Bip01 Spine/Bip01 L Thigh";

    readonly List<string> _resolveErrors = new List<string>();
    GameObject _goblin;
    Application.LogCallback _callback;

    [SetUp]
    public void SetUp()
    {
        _resolveErrors.Clear();
        _callback = (condition, stack, type) =>
        {
            if (condition != null && condition.Contains("TransformStreamHandle cannot be resolved"))
                _resolveErrors.Add(condition);
        };
        Application.logMessageReceived += _callback;
    }

    [TearDown]
    public void TearDown()
    {
        Application.logMessageReceived -= _callback;
        if (_goblin != null)
            Object.DestroyImmediate(_goblin);
    }

    [Test]
    public void Fresh_goblin_rig_plays_its_pose_without_resolve_errors()
    {
        BaseAnimationController bac = SpawnGoblin(out Animator animator);
        BeginGoblinLife(bac, animator);
        AssertPoseAnimates(bac, animator, "fresh goblin");
    }

    [Test]
    public void Pooled_goblin_rebound_with_previous_weapon_still_attached_keeps_its_pose()
    {
        BaseAnimationController bac = SpawnGoblin(out Animator animator);
        BeginGoblinLife(bac, animator); // first life: rig recorded and graph bound before any weapon is equipped

        // Gear attaches the weapon to "Sword Bone" after the first bind.
        Transform sword = animator.transform.Find(SwordBone);
        Assert.IsNotNull(sword, "goblin_m00 rig has no Sword Bone (Interlude goblin skeleton)");
        var weapon = new GameObject("weapon12");
        weapon.transform.SetParent(sword, false);
        var weaponPart = new GameObject("weapon12_part");
        weaponPart.transform.SetParent(weapon.transform, false);

        // Pool reuse: re-Initialize while the previous weapon is still on the bone, then spawn-activate (#2599).
        BeginGoblinLife(bac, animator);
        AssertPoseAnimates(bac, animator, "pooled goblin with attached weapon");

        // EquipAllWeapons of the new life replaces the previous weapon.
        Object.DestroyImmediate(weapon);
        AssertPoseAnimates(bac, animator, "pooled goblin after previous weapon was destroyed");
    }

    [Test]
    public void Lost_rig_bone_throws_once_naming_npc_mesh_and_bone_path()
    {
        BaseAnimationController bac = SpawnGoblin(out Animator animator);
        BeginGoblinLife(bac, animator);

        Transform thigh = animator.transform.Find(LeftThigh);
        Assert.IsNotNull(thigh);
        Object.DestroyImmediate(thigh.gameObject);

        var ex = Assert.Throws<System.InvalidOperationException>(() => BeginGoblinLife(bac, animator));
        StringAssert.Contains("npcId=", ex.Message);
        StringAssert.Contains("mesh='goblin_m00", ex.Message);
        StringAssert.Contains(LeftThigh, ex.Message);
    }

    BaseAnimationController SpawnGoblin(out Animator animator)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Assert.IsNotNull(prefab, "goblin_m00 prefab missing: " + PrefabPath);
        _goblin = Object.Instantiate(prefab);
        animator = _goblin.GetComponentInChildren<Animator>(true);
        Assert.IsNotNull(animator, "goblin_m00 prefab has no Animator");
        var bac = _goblin.GetComponentInChildren<BaseAnimationController>(true);
        Assert.IsNotNull(bac, "goblin_m00 prefab has no animation controller");
        // Same order as AbstractPoolManager.CopyObject: record rig before gear and before graph bind.
        MotionGraphAvatar.EnsureForBarePawn(_goblin);
        return bac;
    }

    /// <summary>
    /// Mirrors monster/NPC spawn: <see cref="EntitySpawnShared.InitializeNpcAnimation"/> while inactive,
    /// then <c>SetActive(true)</c>, <see cref="NpcIdleAnimationBootstrap"/> wait commit, and
    /// <see cref="BaseAnimationController.OnSpawnActivated"/> (#2599, #3095).
    /// </summary>
    void BeginGoblinLife(BaseAnimationController bac, Animator animator)
    {
        Assert.IsNotNull(bac);
        Assert.IsNotNull(animator);
        if (animator != null)
            animator.enabled = true;
        bac.Initialize();
        _goblin.SetActive(true);
        if (animator.isActiveAndEnabled)
            animator.Update(0f);
        if (bac is NetworkAnimationController networkAnimation)
            NpcIdleAnimationBootstrap.Apply(networkAnimation, _goblin.GetComponentInChildren<Entity>(true));
        bac.OnSpawnActivated();
        Assert.IsTrue(bac.IsMotionGraphBound, "spawn activate must bind the motion graph on an active Animator");
    }

    void AssertPoseAnimates(BaseAnimationController bac, Animator animator, string what)
    {
        Transform hand = animator.transform.Find(RightHand);
        Assert.IsNotNull(hand, "goblin_m00 rig has no right hand");

        animator.Rebind();
        Quaternion bindHand = hand.localRotation;
        _resolveErrors.Clear();
        for (int i = 0; i < 5; i++)
            bac.EvaluateMotionGraph(0.1f);

        Assert.IsEmpty(_resolveErrors, what + ": bone scale lock failed to resolve a TransformStreamHandle");
        Assert.Greater(
            Quaternion.Angle(bindHand, hand.localRotation), 1f,
            what + ": right hand stayed in the bind pose — the motion graph did not write the goblin pose");
    }
}
