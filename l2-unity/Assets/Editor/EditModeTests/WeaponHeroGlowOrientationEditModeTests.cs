using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Hero weapon glow must use the same UE weapon-axis frame as enchant glow (junk1A/B vs junk2A/B).
/// </summary>
public sealed class WeaponHeroGlowOrientationEditModeTests
{
    static readonly (int itemId, string prefabPath)[] HeroWeaponPrefabs =
    {
        (6611, "Data/Animations/LineageWeapons/the_sword_of_hero_m00_wp"),
        (6612, "Data/Animations/LineageWeapons/the_two_handed_sword_of_hero_m00_wp"),
        (6613, "Data/Animations/LineageWeapons/the_axe_of_hero_m00_wp"),
        (6614, "Data/Animations/LineageWeapons/the_mace_of_hero_m00_wp"),
        (6615, "Data/Animations/LineageWeapons/the_hammer_of_hero_m00_wp"),
        (6616, "Data/Animations/LineageWeapons/the_staff_of_hero_m00_wp"),
        (6617, "Data/Animations/LineageWeapons/the_dagger_of_hero_m00_wp"),
        (6618, "Data/Animations/LineageWeapons/the_fist_of_hero_m00_wp"),
        (6619, "Data/Animations/LineageWeapons/the_bow_of_hero_m00_wp"),
        (6620, "Data/Animations/LineageWeapons/the_dualsword_of_hero_m00_wp"),
        (6621, "Data/Animations/LineageWeapons/the_pole_of_hero_m00_wp"),
    };

    [TearDown]
    public void TearDown()
    {
        foreach (var view in Object.FindObjectsByType<ItemWeaponHeroGlowView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Object.DestroyImmediate(view.gameObject);
    }

    [Test]
    public void All_catalogued_hero_weapons_anchor_blade_x_to_mesh_length_axis()
    {
        var failures = new List<string>();
        foreach ((int itemId, string prefabPath) in HeroWeaponPrefabs)
        {
            if (!TryLoadHeroHandEffect(itemId, out WeaponHeroHandEffect handEffect))
            {
                failures.Add("itemId=" + itemId + " missing weapongrp row");
                continue;
            }

            GameObject prefab = Resources.Load<GameObject>(prefabPath);
            if (prefab == null)
            {
                failures.Add("itemId=" + itemId + " missing prefab " + prefabPath);
                continue;
            }

            GameObject weapon = Object.Instantiate(prefab);
            try
            {
                // PR1 prefabs still carry micro-span markers until Mac rebake (Refs #3021).
                LogAssert.Expect(LogType.Error, StaleMarkerLogPattern);

                var view = weapon.AddComponent<ItemWeaponHeroGlowView>();
                view.Apply(handEffect, itemId);

                Transform anchor = weapon.transform.Find(ItemWeaponHeroGlowView.AnchorName);
                if (anchor == null)
                {
                    failures.Add("itemId=" + itemId + " hero anchor missing");
                    continue;
                }

                if (!WeaponHeroEffect.TryGetWeaponBladeAxes(weapon.transform, out Vector3 lengthAxis, out Vector3 widthAxis, out Vector3 thicknessAxis))
                {
                    failures.Add("itemId=" + itemId + " blade axes unavailable");
                    continue;
                }

                Vector3 anchorBladeX = anchor.rotation * Vector3.right;
                Vector3 expected = (weapon.transform.rotation * lengthAxis).normalized;
                float axisDot = Vector3.Dot(anchorBladeX.normalized, expected);
                if (axisDot < 0.98f)
                    failures.Add("itemId=" + itemId + " anchor +X not aligned to blade (dot=" + axisDot.ToString("F3") + ")");

                WeaponHeroEffect.TryComputeAnchorLocalPose(
                    handEffect.Attach,
                    weapon.transform,
                    out Vector3 expectedPos,
                    out Quaternion expectedRot,
                    out Vector3 expectedScale);

                Assert.Less(
                    Quaternion.Angle(expectedRot, anchor.localRotation),
                    2f,
                    "itemId=" + itemId + " local rotation");
                AssertVectorsApproximatelyEqual(expectedPos, anchor.localPosition, 1e-3f, "itemId=" + itemId + " local position");
                AssertVectorsApproximatelyEqual(expectedScale, anchor.localScale, 1e-3f, "itemId=" + itemId + " local scale");

                Vector3 mappedOffset = WeaponHeroEffect.MapUeWeaponOffsetToLocal(
                    handEffect.Attach.OffsetX,
                    handEffect.Attach.OffsetY,
                    handEffect.Attach.OffsetZ,
                    lengthAxis,
                    widthAxis,
                    thicknessAxis);
                float alongBlade = Vector3.Dot(anchor.localPosition, lengthAxis);
                float alongWidth = Vector3.Dot(anchor.localPosition, widthAxis);
                float alongThickness = Vector3.Dot(anchor.localPosition, thicknessAxis);
                Assert.AreEqual(
                    handEffect.Attach.OffsetX * WeaponHeroEffect.UuToMeters,
                    alongBlade,
                    1e-3f,
                    "itemId=" + itemId + " offset along blade");
                Assert.AreEqual(
                    handEffect.Attach.OffsetY * WeaponHeroEffect.UuToMeters,
                    alongWidth,
                    1e-3f,
                    "itemId=" + itemId + " offset along width");
                Assert.AreEqual(
                    handEffect.Attach.OffsetZ * WeaponHeroEffect.UuToMeters,
                    alongThickness,
                    1e-3f,
                    "itemId=" + itemId + " offset along thickness");
                AssertVectorsApproximatelyEqual(mappedOffset, anchor.localPosition, 1e-3f, "itemId=" + itemId + " mapped offset");
            }
            finally
            {
                Object.DestroyImmediate(weapon);
            }
        }

        Assert.IsEmpty(failures, string.Join("; ", failures));
    }

    [Test]
    public void Bow_hero_glow_effect_plus_x_follows_blade_when_weapon_root_yaws()
    {
        const int itemId = 6619;
        Assert.True(TryLoadHeroHandEffect(itemId, out WeaponHeroHandEffect handEffect));

        GameObject prefab = Resources.Load<GameObject>("Data/Animations/LineageWeapons/the_bow_of_hero_m00_wp");
        Assert.IsNotNull(prefab);

        GameObject weapon = Object.Instantiate(prefab);
        weapon.transform.rotation = Quaternion.Euler(0f, 45f, 0f);

        LogAssert.Expect(LogType.Error, StaleMarkerLogPattern);

        var view = weapon.AddComponent<ItemWeaponHeroGlowView>();
        view.Apply(handEffect, itemId);
        Transform anchor = weapon.transform.Find(ItemWeaponHeroGlowView.AnchorName);
        Assert.IsNotNull(anchor);
        Assert.True(
            WeaponHeroEffect.TryGetWeaponBladeAxes(weapon.transform, out Vector3 lengthAxis, out _, out _),
            "bow blade axes");

        Vector3 anchorBladeXWorld = anchor.rotation * Vector3.right;
        Vector3 expectedWorld = (weapon.transform.rotation * lengthAxis).normalized;
        float axisDot = Vector3.Dot(anchorBladeXWorld.normalized, expectedWorld);
        Assert.Greater(
            axisDot,
            0.98f,
            "Effect +X must track bow length in world space when the weapon root yaws");

        Object.DestroyImmediate(weapon);
    }

    static readonly Regex StaleMarkerLogPattern = new Regex(
        "\\[WeaponHeroEffect\\].*Sword_Base/Sword_Tip.*using mesh geometry for hero glow axis");

    static void AssertVectorsApproximatelyEqual(Vector3 expected, Vector3 actual, float tolerance, string message)
    {
        Assert.AreEqual(expected.x, actual.x, tolerance, message + " (x)");
        Assert.AreEqual(expected.y, actual.y, tolerance, message + " (y)");
        Assert.AreEqual(expected.z, actual.z, tolerance, message + " (z)");
    }

    static bool TryLoadHeroHandEffect(int itemId, out WeaponHeroHandEffect handEffect)
    {
        handEffect = WeaponHeroHandEffect.None;
        string path = Path.Combine(Application.streamingAssetsPath, "Data/Meta/Weapongrp_interlude.txt");
        if (!File.Exists(path))
            return false;

        foreach (string line in File.ReadLines(path))
        {
            if (line.StartsWith("tag\t"))
                continue;
            string[] cols = line.Split('\t');
            if (cols.Length > 1 && cols[1] == itemId.ToString() &&
                WeaponHeroEffect.TryParseInterludeRow(cols, out _, out handEffect, out _))
                return handEffect.Present;
        }

        return false;
    }
}