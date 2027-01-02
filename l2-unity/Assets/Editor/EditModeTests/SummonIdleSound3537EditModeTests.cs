using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #3537: summon / monster idle wait vocals — co-timed alternatives and npcgrp sound_random.
/// </summary>
public sealed class SummonIdleSound3537EditModeTests
{
    [SetUp]
    public void SetUp()
    {
        string path = Path.Combine(Application.streamingAssetsPath, AnimNotifyTable.RelativePath);
        AnimNotifyTable.TextOverride = null;
        AnimNotifyTable.LoadFrom(File.ReadAllText(path), path);
        Assert.IsTrue(AnimNotifyTable.IsLoaded, AnimNotifyTable.LoadError);
    }

    [TearDown]
    public void TearDown()
    {
        AnimNotifyTable.TextOverride = null;
        string path = Path.Combine(Application.streamingAssetsPath, AnimNotifyTable.RelativePath);
        AnimNotifyTable.LoadFrom(File.ReadAllText(path), path);
    }

    static Func<int, int, int> FixedRoll(int value) => (min, max) => value;

    [Test]
    public void Unicorn_boxer_Wait_co_timed_idle_vocals_collapse_to_one_row()
    {
        Assert.IsTrue(
            AnimNotifyTable.TryGetByMeshSequence("unicorn_boxer_anim", "Wait", out IReadOnlyList<AnimNotifyBinding> bindings));
        var idleSounds = new List<AnimNotifyBinding>();
        for (int i = 0; i < bindings.Count; i++)
        {
            AnimNotifyBinding row = bindings[i];
            if (AnimNotifyIdleVocalPlayback.ShouldCoalesceIdleVocal(row))
                idleSounds.Add(row);
        }
        Assert.AreEqual(3, idleSounds.Count, "retail unicorn_boxer Wait idle stack");
        long key = AnimNotifyIdleVocalPlayback.CoTimeKey(idleSounds[0].Time);
        for (int i = 1; i < idleSounds.Count; i++)
            Assert.AreEqual(key, AnimNotifyIdleVocalPlayback.CoTimeKey(idleSounds[i].Time));

        Assert.IsNotNull(AnimNotifyIdleVocalPlayback.PickCoTimedIdleVocal(idleSounds, FixedRoll(1)));
        Assert.IsNotNull(AnimNotifyIdleVocalPlayback.PickCoTimedIdleVocal(idleSounds, FixedRoll(230)));

        var pickedWaves = new HashSet<string>();
        pickedWaves.Add(AnimNotifyIdleVocalPlayback.PickCoTimedIdleVocal(idleSounds, FixedRoll(1)).Sound);
        pickedWaves.Add(AnimNotifyIdleVocalPlayback.PickCoTimedIdleVocal(idleSounds, FixedRoll(101)).Sound);
        pickedWaves.Add(AnimNotifyIdleVocalPlayback.PickCoTimedIdleVocal(idleSounds, FixedRoll(230)).Sound);
        CollectionAssert.AreEquivalent(
            new[] { "unicorn_b_wait", "unicorn_b_wait_idle" },
            pickedWaves.ToArray());
    }

    [Test]
    public void Gremlin_Wait_keeps_distinct_idle_slots()
    {
        Assert.IsTrue(
            AnimNotifyTable.TryGetByMeshSequence("gremlin_anim", "Wait", out IReadOnlyList<AnimNotifyBinding> bindings));
        var keys = new HashSet<long>();
        int idleCount = 0;
        for (int i = 0; i < bindings.Count; i++)
        {
            AnimNotifyBinding row = bindings[i];
            if (!AnimNotifyIdleVocalPlayback.ShouldCoalesceIdleVocal(row))
                continue;
            idleCount++;
            keys.Add(AnimNotifyIdleVocalPlayback.CoTimeKey(row.Time));
        }
        Assert.AreEqual(2, idleCount);
        Assert.AreEqual(2, keys.Count, "gremlin Wait chirps at separate normalized times (Random 30 each)");
    }

    [Test]
    public void Npcgrp_parses_sound_random_for_summon_unicorn_boxer()
    {
        var table = new NpcgrpTable();
        table.Initialize();
        Npcgrp row = table.GetNpcgrp(14_295);
        Assert.IsNotNull(row);
        Assert.AreEqual(30, row.SoundRandomPercent);
    }

    [Test]
    public void Npcgrp_sound_random_uses_same_percent_roll_as_anim_notify()
    {
        Assert.IsTrue(AnimNotifyIdleVocalPlayback.PassesNpcgrpSoundRandom(30, (min, max) => 30));
        Assert.IsFalse(AnimNotifyIdleVocalPlayback.PassesNpcgrpSoundRandom(30, (min, max) => 31));
        Assert.IsTrue(AnimNotifyIdleVocalPlayback.PassesNpcgrpSoundRandom(100, (min, max) => 100));
    }

    [Test]
    public void Atk01_co_timed_attack_layers_are_not_idle_coalesced()
    {
        Assert.IsTrue(
            AnimNotifyTable.TryGetByMeshSequence("unicorn_boxer_anim", "atk01", out IReadOnlyList<AnimNotifyBinding> bindings));
        int coalesceable = 0;
        int otherSounds = 0;
        for (int i = 0; i < bindings.Count; i++)
        {
            AnimNotifyBinding row = bindings[i];
            if (row.ClassName != "AnimNotify_Sound")
                continue;
            if (AnimNotifyIdleVocalPlayback.ShouldCoalesceIdleVocal(row))
                coalesceable++;
            else
                otherSounds++;
        }
        Assert.AreEqual(0, coalesceable);
        Assert.AreEqual(2, otherSounds, "atk + swish at same time stay independent");
    }
}