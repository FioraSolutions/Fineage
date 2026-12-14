using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// [agent 1] Playtest 2026-11-28 19:18-19:24 combat audit: rules that touch Unity types (tables, resolver, race map).
/// The pure rules are in CombatAuditPt1924PureEditModeTests.
/// </summary>
public sealed class CombatAuditPt1924EditModeTests
{
    const string Header = "package\tanimation\tsequence\ttime\tclass\tnotify\tfunction\tvolume\tradius\tsound\tsounds\tsurface_step\tframe_count\trate\trandom";
    const string Canonical =
        "Sound=Stone_Gritty_Walk_01;DefaultWalkSound=default_walk_01;DefaultWalkSound[1]=default_walk_02;"
        + "DefaultRunSound=default_run_01;DefaultRunSound[1]=default_run_02;GrassRunSound=grass_run_01";

    [TearDown]
    public void TearDown()
    {
        LoadProductionNotifyTable();
        AudioErrorThrottle.ClearForTests();
    }

    [Test]
    public void Player_race_animation_maps_to_its_chrsound_voice_bank()
    {
        Assert.IsTrue(CharacterRaceSoundParser.TryFromAnimation(CharacterRaceAnimation.MFighter, out CharacterRaceSound race));
        Assert.AreEqual(CharacterRaceSound.MHFighter, race);
        Assert.IsTrue(CharacterRaceSoundParser.TryFromAnimation(CharacterRaceAnimation.FFighter, out race));
        Assert.AreEqual(CharacterRaceSound.FHFighter, race);
        Assert.IsTrue(CharacterRaceSoundParser.TryFromAnimation(CharacterRaceAnimation.MDarkElf, out race));
        Assert.AreEqual(CharacterRaceSound.MDElf, race);
        Assert.IsTrue(CharacterRaceSoundParser.TryFromAnimation(CharacterRaceAnimation.FShaman, out race));
        Assert.AreEqual(CharacterRaceSound.FOMagician, race);
    }

    [Test]
    public void Every_player_body_race_animation_has_a_voice_bank()
    {
        foreach (CharacterRaceAnimation anim in Enum.GetValues(typeof(CharacterRaceAnimation)))
        {
            bool ok = CharacterRaceSoundParser.TryFromAnimation(anim, out CharacterRaceSound race);
            if (ok)
                Assert.AreNotEqual(CharacterRaceSound.Default, race, anim.ToString());
        }
    }


    static string Row(string seq, float time, string cls, string sound, string sounds, int surface) =>
        string.Join("\t", "Human", "MFighter_anim", seq, time.ToString("F4", System.Globalization.CultureInfo.InvariantCulture),
            cls, "n", "f", "100", "250", sound, sounds, surface.ToString(), "30", "30", "100");

    [Test]
    public void Empty_player_walk_run_footsteps_get_the_canonical_surface_arrays()
    {
        string table = Header + "\n"
            + Row("Run_1HS_MFighter", 0.19f, "AnimNotify_Sound", "", "", 0) + "\n"
            + Row("Walk_1HS_MFighter", 0.30f, "AnimNotify_Sound", "", "", 0) + "\n"
            + Row("Walk_Other_MFighter", 0.10f, "AnimNotify_Sound", "Stone_Gritty_Walk_01", Canonical, 1) + "\n"
            + Row("Walk_Other_MFighter", 0.50f, "AnimNotify_Sound", "Stone_Gritty_Walk_01", Canonical, 1) + "\n";
        AnimNotifyTable.LoadFrom(table, "test");

        Assert.IsTrue(AnimNotifyTable.TryGetByMeshSequence("MFighter_anim", "Run_1HS_MFighter", out var run));
        Assert.AreEqual(1, run.Count);
        Assert.IsTrue(run[0].SurfaceStep, "the empty run notify is a surface step (native GetSound(PMoveType))");
        string wave = AnimNotifySoundResolver.ResolveWave(run[0], "", running: true, out string error);
        Assert.IsNull(error);
        StringAssert.StartsWith("default_run_", wave);

        Assert.IsTrue(AnimNotifyTable.TryGetBySequence("Walk_1HS_MFighter", out var walk));
        Assert.IsTrue(walk[0].SurfaceStep);
        wave = AnimNotifySoundResolver.ResolveWave(walk[0], "", running: false, out error);
        StringAssert.StartsWith("default_walk_", wave);
    }

    [Test]
    public void Authored_wave_and_non_locomotion_rows_are_left_alone()
    {
        string table = Header + "\n"
            + Row("Walk_Other_MFighter", 0.10f, "AnimNotify_Sound", "Stone_Gritty_Walk_01", Canonical, 1) + "\n"
            + Row("Atk01_1HS_MFighter", 0.20f, "AnimNotify_Sound", "", "", 0) + "\n";
        AnimNotifyTable.LoadFrom(table, "test");

        Assert.IsTrue(AnimNotifyTable.TryGetBySequence("Atk01_1HS_MFighter", out var atk));
        Assert.IsFalse(atk[0].SurfaceStep, "only walk/run empties are footsteps");
    }

    [Test]
    public void Empty_footsteps_with_no_canonical_arrays_log_an_error()
    {
        string logged = null;
        AnimNotifyTable.ErrorLogged = message => logged = message;
        LogAssert.ignoreFailingMessages = true;
        try
        {
            AnimNotifyTable.LoadFrom(Header + "\n" + Row("Run_1HS_MFighter", 0.19f, "AnimNotify_Sound", "", "", 0) + "\n", "p.tsv");
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
        }

        StringAssert.Contains("footstep", logged);
        StringAssert.Contains("p.tsv", logged);
    }

    [Test]
    public void Crit_hit_sound_is_the_skillsound_critical_hit()
    {
        Assert.AreEqual(
            AudioPathResolver.FmodSkillSound("critical_hit"),
            CombatHitSoundResolver.ResolveFmodEventPathFromData(true, null, new[] { "MonSound.Hit_Wet_4" }, "id=1", 0, (lo, hi) => lo));
    }

    [Test]
    public void Impact_is_the_defenders_defense_sound_not_the_weapons_item_sound()
    {
        var weapon = new Weapongrp { ItemSounds = new[] { "ItemSound.mace_1", "ItemSound.mace_2", "ItemSound.axe_6", "ItemSound.sword_great_2" } };
        string path = CombatHitSoundResolver.ResolveFmodEventPathFromData(
            false, weapon, new[] { "MonSound.Hit_Wet_4", "MonSound.Hit_normal_3" }, "id=1", 2369, (lo, hi) => 1);
        Assert.AreEqual("event:/MonSound/Hit_normal_3", path);
    }

    [Test]
    public void Defense_pick_skips_empty_entries_and_is_empty_for_no_list()
    {
        Assert.IsNull(CombatHitSoundResolver.PickDefenseToken(null, null));
        Assert.IsNull(CombatHitSoundResolver.PickDefenseToken(new[] { "", " " }, null));
        Assert.AreEqual("B", CombatHitSoundResolver.PickDefenseToken(new[] { "", "B" }, (lo, hi) => 0));
        Assert.AreEqual("C", CombatHitSoundResolver.PickDefenseToken(new[] { "A", "", "C" }, (lo, hi) => 1));
    }

    [Test]
    public void Target_with_no_defense_list_is_an_error_and_never_a_substitute_wave()
    {
        LogAssert.ignoreFailingMessages = true;
        try
        {
            string none = CombatHitSoundResolver.ResolveFmodEventPathFromData(false, null, null, "id=7 chest=0", 0, (lo, hi) => lo);
            Assert.IsNull(none);

            // The attacker's weapon list is its swing (AnimNotify_AttackItem), never a stand-in for the defender's list.
            var weapon = new Weapongrp { ItemSounds = new[] { "ItemSound.a", "ItemSound.b", "ItemSound.axe_6", "ItemSound.sword_great_2" } };
            string withWeapon = CombatHitSoundResolver.ResolveFmodEventPathFromData(false, weapon, null, "id=7 chest=0", 2369, (lo, hi) => lo);
            Assert.IsNull(withWeapon);
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
        }
    }

    static void LoadProductionNotifyTable()
    {
        // The production load path: the shipped notify table from StreamingAssets, through LoadFrom (which replaces the table).
        string path = Path.Combine(Application.streamingAssetsPath, AnimNotifyTable.RelativePath);
        AnimNotifyTable.TextOverride = null;
        AnimNotifyTable.ErrorLogged = null;
        AnimNotifyTable.LoadFrom(File.ReadAllText(path), path);
        Assert.IsTrue(AnimNotifyTable.IsLoaded, AnimNotifyTable.LoadError);
    }
}
