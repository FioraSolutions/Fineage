using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>#2423 — Training Gloves (2368), MOrc ChairSit wall-clock, weapongrp dualfist semantics.</summary>
public sealed class MorcPlaytest2423EditModeTests
{
    const int TrainingGlovesId = 2368;
    const string ChairSitClip =
        "Assets/Resources/Data/Animations/Orc/MOrc/Clips/MOrc_m000_b.ao_ChairSit_MOrc.anim";

    [TearDown]
    public void TearDown() => WeapongrpTable.UnloadForEditModeTests();

    [Test]
    public void Weapongrp_2368_parses_as_dualfist_and_dual_layout()
    {
        Weapongrp grp = LoadWeaponGrp(TrainingGlovesId);
        Assert.AreEqual(7, grp.Handness);
        Assert.AreEqual(WeaponType.dualfist, grp.WeaponType);
        Assert.AreEqual(ItemSlot.lrhand, grp.BodyPart);

        WeaponAttachLayout layout = WeaponAttachLayoutResolver.Resolve(grp);
        Assert.IsTrue(layout.SyncAsDualSameId);
        Assert.IsTrue(layout.OccupiesBothHands);
        Assert.IsFalse(layout.EquipPrimaryOnLeft);
    }

    [Test]
    public void WeaponType_FromInterlude_handness7_weapon_type5_is_dualfist()
    {
        Assert.AreEqual(WeaponType.dualfist, WeaponTypeParser.FromInterlude(handness: 7, weaponType: 5));
        Assert.AreEqual(WeaponType.fist, WeaponTypeParser.FromInterlude(handness: 3, weaponType: 5));
    }

    [Test]
    public void MOrc_ChairSit_playback_rate_matches_ukx_wall_clock()
    {
        AnimNotifyTable.Load();
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ChairSitClip);
        Assert.IsNotNull(clip, ChairSitClip);

        Assert.IsTrue(
            AnimNotifySequenceResolver.TryResolve(
                clip.name,
                "MOrc_anim",
                out string animation,
                out string sequence,
                out string error),
            error);
        Assert.AreEqual("MOrc_anim", animation);
        Assert.AreEqual("ChairSit_MOrc", sequence);
        Assert.IsTrue(
            AnimNotifyTable.TryGetByMeshSequence(animation, sequence, out var bindings));
        Assert.IsNotEmpty(bindings);
        float officialSeconds = bindings[0].FrameCount / bindings[0].Rate;
        Assert.AreEqual(54f / 20f, officialSeconds, 0.001f);

        float rate = AnimPlayback.PostureAnimatorRate(clip.length, officialSeconds);
        Assert.Less(rate, 1f, "ChairSit Unity clip is shorter than retail; animator must slow down");
        Assert.AreEqual(clip.length / officialSeconds, rate, 0.02f);
        float unityToRetailSkew = officialSeconds / clip.length;
        Assert.LessOrEqual(
            unityToRetailSkew,
            AnimPlayback.AuthoredRate * 1.02f,
            "ChairSit notify wall-clock vs Unity clip must stay within 24fps-import skew (AuthoredRate)");
        Assert.GreaterOrEqual(unityToRetailSkew, AnimPlayback.AuthoredRate * 0.92f);
    }

    [Test]
    public void Training_gloves_weapon_prefab_exists_for_render_path()
    {
        Weapongrp grp = LoadWeaponGrp(TrainingGlovesId);
        Assert.IsTrue(
            grp.Model != null
            && grp.Model.IndexOf("training_gloves", StringComparison.OrdinalIgnoreCase) >= 0,
            "2368 model path must reference training_gloves");
        var prefab = Resources.Load<GameObject>("Data/Animations/LineageWeapons/training_gloves_m00_wp");
        Assert.IsNotNull(prefab, "training_gloves_m00_wp prefab missing under Resources");
    }

    static Weapongrp LoadWeaponGrp(int itemId)
    {
        WeapongrpTable table = WeapongrpTable.TryLoadForEditModeTests();
        Assert.IsNotNull(table);
        Assert.IsTrue(table.WeaponGrps.TryGetValue(itemId, out Weapongrp grp) && grp != null,
            "weapongrp row missing for item " + itemId);
        return grp;
    }
}