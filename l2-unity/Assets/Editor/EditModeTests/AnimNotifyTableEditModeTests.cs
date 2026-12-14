using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class AnimNotifyTableEditModeTests
{
    [TearDown]
    public void TearDown()
    {
        LoadProductionNotifyTable();
        AudioClipCache.ClearForTests();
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

    const string SampleTable =
        "package\tanimation\tsequence\ttime\tclass\tnotify\tfunction\tvolume\tradius\tsound\tsounds\tsurface_step\tframe_count\trate\trandom\n"
        + "DarkElf\tFDarkElf_anim\tWalk_1HS_FDarkElf\t0.0684210509\tAnimNotify_Sound\tAnimNotify_Sound23\t\t250.0\t30\timport:Engine:Sound:default_walk_01\tSound=default_walk_01;DefaultWalkSound=default_walk_01;DefaultWalkSound[1]=default_walk_02;DefaultWalkSound[2]=Default_Walk_03;DefaultRunSound=default_run_01;GrassWalkSound=grass_walk_01;WaterWalkSound=water_shalow_01;DefaultActorWalkSound=Stone_Hard_Walk_01\t1\t19\t24.0\t100\n"
        + "DarkElf\tFDarkElf_anim\tWalk_1HS_FDarkElf\t0.542105258\tAnimNotify_Sound\tAnimNotify_Sound24\t\t250.0\t30\timport:Engine:Sound:default_walk_02\tSound=default_walk_02;DefaultWalkSound=default_walk_01;DefaultRunSound=default_run_01;GrassWalkSound=grass_walk_01;WaterWalkSound=water_shalow_01;DefaultActorWalkSound=Stone_Hard_Walk_01\t1\t19\t24.0\t100\n"
        + "DarkElf\tFDarkElf_anim\tRun_1HS_FDarkElf\t0.193749994\tAnimNotify_Sound\tAnimNotify_Sound5\t\t250.0\t30\timport:Engine:Sound:FDElf_Breath_2\tSound=FDElf_Breath_2;DefaultWalkSound=default_walk_01\t0\t16\t24.0\t100\n"
        + "DarkElf\tFDarkElf_anim\tAtk01_1HS_FDarkElf\t0.528260827\tAnimNotify_Sound\tAnimNotify_Sound160\t\t250.0\t30\timport:Engine:Sound:sword_great_7\tSound=sword_great_7;DefaultWalkSound=default_walk_01\t0\t46\t30.0\t100\n";

    [SetUp]
    public void SetUp()
    {
        AnimNotifyTable.LoadFrom(SampleTable, "test://anim-sequence-notifies.tsv");
    }

    [Test]
    public void Table_loads_official_times_for_walk_sequence()
    {
        Assert.IsTrue(AnimNotifyTable.TryGetBySequence("Walk_1HS_FDarkElf", out var bindings));
        Assert.AreEqual(2, bindings.Count);
        Assert.AreEqual(0.0684210509f, bindings[0].Time, 0.0000001f);
        Assert.AreEqual(0.542105258f, bindings[1].Time, 0.0000001f);
        Assert.IsTrue(bindings[0].SurfaceStep);
        Assert.AreEqual("default_walk_01", bindings[0].Sound);
    }

    [Test]
    public void Resolver_maps_clip_name_to_official_sequence()
    {
        Assert.IsTrue(AnimNotifySequenceResolver.TryResolve("Walk_1HS_FDarkElf", "FDarkElf_anim", out string seq, out string error));
        Assert.IsNull(error);
        Assert.AreEqual("Walk_1HS_FDarkElf", seq);

        Assert.IsTrue(AnimNotifySequenceResolver.TryResolve("Walk_1HS", "FDarkElf_anim", out seq, out error));
        Assert.IsNull(error);
        Assert.AreEqual("Walk_1HS_FDarkElf", seq);
    }

    [Test]
    public void Shared_sequence_name_does_not_play_another_mesh()
    {
        AnimNotifyTable.LoadFrom(
            "package\tanimation\tsequence\ttime\tclass\tnotify\tfunction\tvolume\tradius\tsound\tsounds\tsurface_step\tframe_count\trate\trandom\n"
            + "LineageMonsters\torc_fighter_anim\tWait\t0.02\tAnimNotify_Sound\tAnimNotify_Sound1\t\t250\t50\timport:Engine:Sound:orc_fighter_Wait\t\t0\t71\t30\t100\n"
            + "LineageMonsters2\tvalakas_anim\tWait\t0.01\tAnimNotify_Sound\tAnimNotify_Sound2\t\t250\t800\timport:Engine:Sound:antaras_breath\t\t0\t101\t30\t100\n",
            "test://shared-wait.tsv");

        Assert.IsFalse(AnimNotifySequenceResolver.TryResolve("Wait", null, out _, out string error));
        StringAssert.Contains("shared", error);
        StringAssert.Contains("orc_fighter_anim", error);
        StringAssert.Contains("valakas_anim", error);
        StringAssert.Contains("owner MeshAnimation is missing", error);

        Assert.IsTrue(AnimNotifySequenceResolver.TryResolve(
            "Wait", "orc_fighter_anim", out string animation, out string sequence, out error));
        Assert.IsNull(error);
        Assert.AreEqual("orc_fighter_anim", animation);
        Assert.AreEqual("Wait", sequence);
        Assert.IsTrue(AnimNotifyTable.TryGetByMeshSequence("orc_fighter_anim", "Wait", out var rows));
        Assert.AreEqual(1, rows.Count);
        Assert.AreEqual("orc_fighter_Wait", rows[0].Sound);
        Assert.IsFalse(AnimNotifyTable.TryGetByMeshSequence("missing_anim", "Wait", out _));
    }

    [Test]
    public void Resolver_logs_when_clip_has_no_official_sequence()
    {
        Assert.IsFalse(AnimNotifySequenceResolver.TryResolve("TotallyUnknownClip", "FDarkElf_anim", out _, out string error));
        StringAssert.Contains("TotallyUnknownClip", error);
        StringAssert.Contains("no official sequence", error);
    }

    [Test]
    public void Resolver_maps_remapped_creature_clip_to_official_mesh_animation()
    {
        // Bearded Keltir: npcgrp mesh invents keltir_anim, baked take is young_fox_*, ukx package is Fox_anim.
        AnimNotifyTable.LoadFrom(
            "package\tanimation\tsequence\ttime\tclass\tnotify\tfunction\tvolume\tradius\tsound\tsounds\tsurface_step\tframe_count\trate\trandom\n"
            + "LineageMonsters\tFox_anim\tWalk\t0.0032258064\tAnimNotify_Sound\tAnimNotify_Sound1032\t\t250.0\t50\timport:Engine:Sound:fox_step_2\t\t0\t31\t30.0\t100\n"
            + "LineageMonsters\tFox_anim\trun\t0.328571439\tAnimNotify_Sound\tAnimNotify_Sound1033\t\t250.0\t50\timport:Engine:Sound:fox_step_2\t\t0\t21\t30.0\t100\n"
            + "LineageMonsters\twolf_anim\tWalk\t0.419354826\tAnimNotify_Sound\tAnimNotify_Sound1692\t\t200.0\t50\timport:Engine:Sound:fox_step_1\t\t0\t31\t30.0\t100\n",
            "test://fox-keltir.tsv");

        Assert.AreEqual(
            "Fox_anim",
            AnimNotifySequenceResolver.ResolveExistingOwner("keltir_anim", "young_fox_m00.ao_Walk"));

        Assert.IsTrue(AnimNotifySequenceResolver.TryResolve(
            "young_fox_m00.ao_Walk",
            "keltir_anim",
            out string animation,
            out string sequence,
            out string error));
        Assert.IsNull(error);
        Assert.AreEqual("Fox_anim", animation);
        Assert.AreEqual("Walk", sequence);

        Assert.IsTrue(AnimNotifySequenceResolver.TryResolve(
            "young_fox_m00.ao_run",
            "keltir_anim",
            out animation,
            out sequence,
            out error));
        Assert.IsNull(error);
        Assert.AreEqual("Fox_anim", animation);
        Assert.AreEqual("run", sequence);
    }

    [Test]
    public void Surface_step_uses_official_array_not_invented_interval()
    {
        AnimNotifyTable.TryGetBySequence("Walk_1HS_FDarkElf", out var bindings);
        string grass = AnimNotifySoundResolver.ResolveWave(bindings[0], "grass", running: false, out string log);
        Assert.IsNull(log);
        Assert.AreEqual("grass_walk_01", grass);

        string water = AnimNotifySoundResolver.ResolveWave(bindings[0], "water", running: false, out log);
        Assert.AreEqual("water_shalow_01", water);

        string stone = AnimNotifySoundResolver.ResolveWave(bindings[0], "stone", running: false, out log);
        Assert.AreEqual("Stone_Hard_Walk_01", stone);
    }

    [Test]
    public void Non_step_notify_plays_authored_sound_not_surface_array()
    {
        AnimNotifyTable.TryGetBySequence("Run_1HS_FDarkElf", out var bindings);
        Assert.AreEqual(1, bindings.Count);
        Assert.IsFalse(bindings[0].SurfaceStep);
        string wave = AnimNotifySoundResolver.ResolveWave(bindings[0], "grass", running: true, out string log);
        Assert.IsNull(log);
        Assert.AreEqual("FDElf_Breath_2", wave);

        AnimNotifyTable.TryGetBySequence("Atk01_1HS_FDarkElf", out bindings);
        wave = AnimNotifySoundResolver.ResolveWave(bindings[0], "grass", running: false, out log);
        Assert.AreEqual("sword_great_7", wave);
    }

    [Test]
    public void Unknown_surface_tag_uses_default_array_and_names_the_notify()
    {
        AnimNotifyTable.TryGetBySequence("Walk_1HS_FDarkElf", out var bindings);
        string wave = AnimNotifySoundResolver.ResolveWave(bindings[0], "carpet", running: false, out string log);
        Assert.AreEqual("default_walk_01", wave);
        StringAssert.Contains("carpet", log);
        StringAssert.Contains("AnimNotify_Sound23", log);
    }

    [Test]
    public void Run_sequence_detection_is_token_based()
    {
        Assert.IsTrue(AnimNotifySoundResolver.IsRunSequence("Run_1HS_FDarkElf"));
        Assert.IsFalse(AnimNotifySoundResolver.IsRunSequence("Walk_1HS_FDarkElf"));
        Assert.IsFalse(AnimNotifySoundResolver.IsRunSequence("RunicAttack"));
    }

    [Test]
    public void Volume_scale_uses_authored_250_as_unity()
    {
        Assert.AreEqual(1f, AnimNotifySoundResolver.VolumeScale(250f), 0.0001f);
        Assert.AreEqual(0.5f, AnimNotifySoundResolver.VolumeScale(125f), 0.0001f);
        Assert.AreEqual(0f, AnimNotifySoundResolver.VolumeScale(0f), 0.0001f);
        Assert.IsFalse(AnimNotifySoundResolver.TryVolumeScale(float.NaN, out _));
    }

    [Test]
    public void Empty_radius_and_volume_are_not_replaced_with_defaults()
    {
        AnimNotifyTable.LoadFrom(
            "package\tanimation\tsequence\ttime\tclass\tnotify\tfunction\tvolume\tradius\tsound\tsounds\tsurface_step\tframe_count\trate\trandom\n"
            + "DarkElf\tFDarkElf_anim\tWalk_Missing\t0.1\tAnimNotify_Sound\tAnimNotify_Sound9\t\t\t\timport:Engine:Sound:default_walk_01\t\t0\t19\t24.0\t100\n",
            "test://missing-radius.tsv");
        Assert.IsTrue(AnimNotifyTable.TryGetBySequence("Walk_Missing", out var bindings));
        Assert.IsTrue(float.IsNaN(bindings[0].Volume));
        Assert.IsTrue(float.IsNaN(bindings[0].Radius));
    }

    const string RandomHeader = "package\tanimation\tsequence\ttime\tclass\tnotify\tfunction\tvolume\tradius\tsound\tsounds\tsurface_step\tframe_count\trate\trandom\n";

    [Test]
    public void Random_column_is_parsed_for_sound_and_attack_voice_and_absent_for_other_classes()
    {
        AnimNotifyTable.LoadFrom(
            RandomHeader
            + "LineageMonsters\tgremlin_anim\tWait\t0.0787\tAnimNotify_Sound\tAnimNotify_Sound50\t\t250.0\t50\timport:Engine:Sound:gremlin_wait\t\t0\t61\t30.0\t30\n"
            + "Human\tFFighter_anim\tAtk01\t0.4\tAnimNotify_AttackVoice\tAnimNotify_AttackVoice15\t\t250.0\t30.0\t\t\t0\t46\t30.0\t50\n"
            + "LineageMonsters\tgremlin_anim\tAtk01\t0.3618\tAnimNotify_AttackShot\tAnimNotify_AttackShot9\t\t\t\t\t\t0\t46\t30.0\t\n",
            "test://random.tsv");
        Assert.IsTrue(AnimNotifyTable.TryGetBySequence("Wait", out var wait));
        Assert.AreEqual(30, wait[0].Random);
        Assert.IsTrue(AnimNotifyTable.TryGetBySequence("Atk01", out var atk));
        Assert.AreEqual(2, atk.Count);
        Assert.AreEqual(50, atk[0].Random);
        Assert.AreEqual(AnimNotifyBinding.NoRandom, atk[1].Random);
    }

    [Test]
    public void Sound_row_without_random_is_an_error_naming_notify_and_path()
    {
        string logged = null;
        AnimNotifyTable.ErrorLogged = m => logged = m;
        LogAssert.ignoreFailingMessages = true;
        try
        {
            AnimNotifyTable.LoadFrom(
                "package\tanimation\tsequence\ttime\tclass\tnotify\tfunction\tvolume\tradius\tsound\tsounds\tsurface_step\tframe_count\trate\n"
                + "LineageMonsters\tgremlin_anim\tWait\t0.0787\tAnimNotify_Sound\tAnimNotify_Sound50\t\t250.0\t50\timport:Engine:Sound:gremlin_wait\t\t0\t61\t30.0\n",
                "test://stale.tsv");
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
        }

        Assert.IsNotNull(logged);
        StringAssert.Contains("AnimNotify_Sound50", logged);
        StringAssert.Contains("test://stale.tsv", logged);
        Assert.IsFalse(AnimNotifyTable.TryGetBySequence("Wait", out _));
    }

    [Test]
    public void Shipped_table_carries_the_authored_random_of_gremlin_idle_and_attack_voices()
    {
        string path = Path.Combine(Application.streamingAssetsPath, AnimNotifyTable.RelativePath);
        AnimNotifyTable.LoadFrom(File.ReadAllText(path), path);
        Assert.IsNull(AnimNotifyTable.LoadError);

        Assert.IsTrue(AnimNotifyTable.TryGetByMeshSequence("gremlin_anim", "Wait", out var wait));
        bool foundChirp = false;
        for (int i = 0; i < wait.Count; i++)
        {
            if (wait[i].Sound == "gremlin_wait")
            {
                foundChirp = true;
                Assert.AreEqual(30, wait[i].Random, "Engine.u AnimNotify_Sound.Random of gremlin Wait gremlin_wait");
            }
        }

        Assert.IsTrue(foundChirp, "gremlin_anim Wait gremlin_wait notify");

        Assert.IsTrue(AnimNotifyTable.TryGetByMeshSequence("FFighter_anim", "Atk01_1HS_FFighter", out var atk));
        bool foundVoice = false;
        for (int i = 0; i < atk.Count; i++)
        {
            if (atk[i].ClassName != "AnimNotify_AttackVoice")
                continue;
            foundVoice = true;
            Assert.AreEqual(50, atk[i].Random, "AnimNotify_AttackVoice.Random");
        }

        Assert.IsTrue(foundVoice, "FFighter_anim Atk01_1HS_FFighter AnimNotify_AttackVoice");
    }
}
