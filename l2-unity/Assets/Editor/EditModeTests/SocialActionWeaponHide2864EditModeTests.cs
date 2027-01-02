using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2864: wire social gestures hide hand weapon meshes per Interlude <c>PcSocialHide*</c>.
/// </summary>
public sealed class SocialActionWeaponHide2864EditModeTests
{
    const int ApplaudWireId = 11;

    static readonly BindingFlags InstanceNonPublic =
        BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    [Test]
    public void Applaud_hides_both_hand_weapon_meshes_until_cleared()
    {
        var root = new GameObject("SocialWeaponHide2864");
        try
        {
            var gearGo = new GameObject("gear");
            gearGo.transform.SetParent(root.transform, false);
            var gear = gearGo.AddComponent<PlayerGear>();
            gear.Initialize(286401, CharacterRaceAnimation.MMagic);

            var rightBone = new GameObject("Weapon_R_Bone").transform;
            rightBone.SetParent(gearGo.transform, false);
            var leftBone = new GameObject("Weapon_L_Bone").transform;
            leftBone.SetParent(gearGo.transform, false);

            typeof(Gear).GetField("_rightHandBone", InstanceNonPublic)?.SetValue(gear, rightBone);
            typeof(Gear).GetField("_leftHandBone", InstanceNonPublic)?.SetValue(gear, leftBone);

            var rightWeapon = new GameObject(Gear.weaponName + "100");
            rightWeapon.transform.SetParent(rightBone, false);
            var leftWeapon = new GameObject(Gear.weaponName + "100");
            leftWeapon.transform.SetParent(leftBone, false);

            var entity = root.AddComponent<PlayerEntity>();
            typeof(Entity).GetField("_gear", InstanceNonPublic)?.SetValue(entity, gear);

            SocialActionWeaponPresentation.ApplyForWireAction(entity, ApplaudWireId);

            Assert.IsFalse(rightWeapon.activeSelf, "right weapon mesh must be hidden for Applaud");
            Assert.IsFalse(leftWeapon.activeSelf, "left weapon mesh must be hidden for Applaud");

            SocialActionWeaponPresentation.Clear(entity);

            Assert.IsTrue(rightWeapon.activeSelf, "right weapon mesh visible after social end");
            Assert.IsTrue(leftWeapon.activeSelf, "left weapon mesh visible after social end");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void Greeting_hides_right_weapon_only()
    {
        var root = new GameObject("SocialWeaponHideGreeting");
        try
        {
            var gearGo = new GameObject("gear");
            gearGo.transform.SetParent(root.transform, false);
            var gear = gearGo.AddComponent<PlayerGear>();
            gear.Initialize(286402, CharacterRaceAnimation.MMagic);

            var rightBone = new GameObject("Weapon_R_Bone").transform;
            rightBone.SetParent(gearGo.transform, false);
            var leftBone = new GameObject("Weapon_L_Bone").transform;
            leftBone.SetParent(gearGo.transform, false);

            typeof(Gear).GetField("_rightHandBone", InstanceNonPublic)?.SetValue(gear, rightBone);
            typeof(Gear).GetField("_leftHandBone", InstanceNonPublic)?.SetValue(gear, leftBone);

            var rightWeapon = new GameObject(Gear.weaponName + "200");
            rightWeapon.transform.SetParent(rightBone, false);
            var leftWeapon = new GameObject(Gear.weaponName + "201");
            leftWeapon.transform.SetParent(leftBone, false);

            var entity = root.AddComponent<PlayerEntity>();
            typeof(Entity).GetField("_gear", InstanceNonPublic)?.SetValue(entity, gear);

            SocialActionWeaponPresentation.ApplyForWireAction(entity, 2);

            Assert.IsFalse(rightWeapon.activeSelf);
            Assert.IsTrue(leftWeapon.activeSelf, "Greeting hides right hand only in LineageWarrior.int");

            SocialActionWeaponPresentation.Clear(entity);
            Assert.IsTrue(rightWeapon.activeSelf);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }
}