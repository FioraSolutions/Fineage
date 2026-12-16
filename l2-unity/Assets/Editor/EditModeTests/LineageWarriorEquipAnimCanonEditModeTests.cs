using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2289 / DeepSeek review: GetEquipAnimName must append canonical weapon tokens (1HS, not 1hs) from LineageWarrior.int WaitAnimName[handness].
/// </summary>
public sealed class LineageWarriorEquipAnimCanonEditModeTests
{
    const string RaceControllers = "Assets/Resources/Data/Animations/Animator/Player/";
    readonly List<GameObject> _objects = new List<GameObject>();

    [OneTimeSetUp]
    public void LoadCatalogs() => LineageWarriorAnimAlias.EnsureLoaded();

    [TearDown]
    public void DestroyObjects()
    {
        foreach (GameObject go in _objects)
            if (go != null)
                UnityEngine.Object.DestroyImmediate(go);
        _objects.Clear();
    }

    [Test]
    public void GetEquipAnimName_on_PlayerEntity_with_gear_returns_canonical_suffixes_for_all_stances()
    {
        int objectId = 901289;
        foreach ((int handness, string expected) in new (int, string)[]
        {
            (1, "1HS"), (2, "2HS"), (3, "dual"), (4, "pole"), (5, "bow"), (7, "hand"),
        })
        {
            int itemId = FirstPlayerWeaponWithHandness(handness);
            AnimationManager manager;
            int id = RegisterPlayer(objectId++, "MFighter", itemId, out manager);
            Assert.AreEqual(expected, manager.GetEquipAnimName(id),
                "handness " + handness + " item " + itemId + " on MFighter");
        }
    }

    static int FirstPlayerWeaponWithHandness(int handness)
    {
        WeapongrpTable table = WeapongrpTable.TryLoadForEditModeTests();
        if (table?.WeaponGrps == null)
            throw new InvalidOperationException("LineageWarriorEquipAnim test: Weapongrp_interlude.txt not loaded");
        foreach (var kv in table.WeaponGrps)
        {
            if (kv.Value != null && kv.Value.Handness == handness)
                return kv.Key;
        }
        throw new InvalidOperationException("LineageWarriorEquipAnim test: no weapongrp row with handness " + handness);
    }

    int RegisterPlayer(int objectId, string race, int weaponItemId, out AnimationManager manager)
    {
        Weapongrp grp = WeapongrpTable.TryLoadForEditModeTests().WeaponGrps[weaponItemId];
        WeaponType weaponType = grp.WeaponType;
        string weaponAnim = WeaponTypeParser.GetWeaponAnim(weaponType);
        RuntimeAnimatorController body = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(RaceControllers + race + ".overrideController");
        if (body == null)
            throw new InvalidOperationException("no controller at " + RaceControllers + race);

        var go = new GameObject("EquipCanon_" + race + "_" + weaponItemId);
        _objects.Add(go);
        go.SetActive(false);
        Animator animator = go.AddComponent<Animator>();
        animator.avatar = AvatarBuilder.BuildGenericAvatar(go, "");
        animator.runtimeAnimatorController = body;
        BaseAnimationController controller = go.AddComponent<BaseAnimationController>();
        PlayerEntity entity = go.AddComponent<PlayerEntity>();
        entity.Identity = new EntityIdentity { Id = objectId };
        PlayerGear gear = go.AddComponent<PlayerGear>();
        var so = new SerializedObject(gear);
        so.FindProperty("_rightHandType").intValue = (int)weaponType;
        so.FindProperty("_leftHandType").intValue = (int)WeaponType.none;
        so.FindProperty("_weaponAnim").stringValue = weaponAnim;
        so.ApplyModifiedPropertiesWithoutUndo();
        System.Reflection.FieldInfo gearField = typeof(Entity).GetField("_gear",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        gearField.SetValue(entity, gear);
        System.Reflection.FieldInfo rightField = typeof(Gear).GetField("_rightHandWeapon",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        rightField.SetValue(gear, new Weapon(weaponItemId, null, grp));
        go.SetActive(true);
        controller.SetInt(AnimatorUtils.OBJECT_ID, objectId);
        manager = new AnimationManager();
        manager.RegisterController(objectId, controller, entity);
        return objectId;
    }
}