using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class NpcLocomotionAnimAndVoiceEditModeTests
{
    [OneTimeSetUp]
    public void LoadTables()
    {
        AnimTweenTable.Instance.Initialize();
        InterludeSkeletalMeshAnimationTable.EnsureLoaded();
        InterludeAnimResourceTakeTable.EnsureLoaded();
        AnimNotifyTable.Load();
    }

    [Test]
    public void Treant_ti_mi_tran_resolves_to_ti_mi_riran_anim_with_walk_and_run_clocks()
    {
        Assert.IsTrue(
            InterludeSkeletalMeshAnimationTable.TryGetMeshAnimation("ti_mi_tran_m00", out string mapped));
        Assert.AreEqual("ti_mi_riran_anim", mapped);

        // Table-first beats AnimTween's ti_mi_tran_anim entry.
        Assert.AreEqual(
            "ti_mi_riran_anim",
            InterludeAnimationClipResolver.ResolveCreatureMeshAnimation("ti_mi_tran_m00", null));

        Assert.AreEqual(
            "ti_mi_riran_anim",
            AnimNotifySequenceResolver.ResolveExistingOwner("ti_mi_tran_anim", "ti_mi_tran_m00.ao_Walk"));

        Assert.IsTrue(AnimNotifyTable.TryGetSequenceClock("ti_mi_riran_anim", "Walk", out int walkFrames, out float walkRate));
        Assert.Greater(walkFrames, 0);
        Assert.Greater(walkRate, 0f);

        Assert.IsTrue(AnimNotifyTable.TryGetSequenceClock("ti_mi_riran_anim", "run", out int runFrames, out float runRate));
        Assert.Greater(runFrames, 0);
        Assert.Greater(runRate, 0f);
    }

    [Test]
    public void Goblin_resolves_to_Goblin_animation_and_handles_1HS_weapon_stance()
    {
        string meshAnim = InterludeAnimationClipResolver.ResolveCreatureMeshAnimation("goblin_m00", null);
        Assert.AreEqual("Goblin_animation", meshAnim);

        // AnimTween.txt (LineageMonsters Goblin_animation): plain locomotion is Wait / Walk / run only — no wait_1HS row.
        Assert.IsFalse(
            AnimTweenTable.Instance.TryResolveLocomotionSequence(meshAnim, "wait", "1HS", out _),
            "Goblin_animation has no 1HS wait stance in Interlude AnimTween.");
        Assert.IsFalse(
            AnimTweenTable.Instance.HasLocomotionForWeapon(meshAnim, "1HS"));
        Assert.IsFalse(
            InterludeAnimResourceTakeTable.TryGetResourcesTakeNameForMesh(
                "goblin_m00", meshAnim, "wait_1HS", out _));

        Assert.IsTrue(
            AnimTweenTable.Instance.TryResolveLocomotionSequence(meshAnim, "wait", null, out string waitSeq));
        Assert.AreEqual("Wait", waitSeq);
        Assert.IsTrue(
            InterludeAnimResourceTakeTable.TryGetResourcesTakeNameForMesh("goblin_m00", meshAnim, waitSeq, out string take));
        Assert.AreEqual("Wait", take);
    }

    [Test]
    public void Hunter_gargoyle_and_keltir_resolve_via_table_without_token_stripping()
    {
        Assert.AreEqual(
            "hunter_gargolye_anim",
            InterludeAnimationClipResolver.ResolveCreatureMeshAnimation("hunter_gargoyle_m00", null));

        Assert.AreEqual(
            "Fox_anim",
            InterludeAnimationClipResolver.ResolveCreatureMeshAnimation("keltir_m00", null));
        Assert.AreEqual(
            "Fox_anim",
            InterludeAnimationClipResolver.ResolveCreatureMeshAnimation("young_fox_m00", null));

        // dre_vanul must NOT be aliased.
        Assert.AreEqual(
            "dre_vanul_anim",
            InterludeAnimationClipResolver.ResolveCreatureMeshAnimation("dre_vanul_m00", null));

        // No token-stripping: unknown prefix + fox_m00 must NOT strip to Fox_anim.
        InterludeAnimationClipResolver.ResetMissingLogForTests();
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("unmapped creature meshStem"));
        Assert.IsNull(
            InterludeAnimationClipResolver.ResolveCreatureMeshAnimation("fake_prefix_fox_m00", null));
    }

    [Test]
    public void Shared_MeshAnimation_meshes_peopleA_peopleC_traderA_peopleB_traderC_resolve_own_takes()
    {
        Assert.IsTrue(InterludeAnimResourceTakeTable.TryGetResourcesTakeNameForMesh(
            "a_common_peopleA_MHuman_m00", "a_common_peopleA_MHuman_anim", "wait_1HS", out string peopleA));
        Assert.AreEqual("wait_1HS.003", peopleA);

        Assert.IsTrue(InterludeAnimResourceTakeTable.TryGetResourcesTakeNameForMesh(
            "a_common_peopleC_Mhuman_m00", "a_traderA_Mhuman_anim", "wait_1HS", out string peopleC));
        Assert.AreEqual("a_common_peopleC_MHuman_m00.ao_ao_Wait_1HS", peopleC);

        Assert.IsTrue(InterludeAnimResourceTakeTable.TryGetResourcesTakeNameForMesh(
            "a_traderA_Mhuman_m00", "a_traderA_Mhuman_anim", "wait_1HS", out string traderA));
        Assert.AreEqual("wait_1HS.010", traderA);
        Assert.AreNotEqual(peopleC, traderA);

        Assert.IsTrue(InterludeAnimResourceTakeTable.TryGetResourcesTakeNameForMesh(
            "a_common_peopleB_Fhuman_m00", "a_common_peopleB_FHuman_anim", "wait_1HS", out string peopleB));
        Assert.AreEqual("wait_1HS.004", peopleB);

        Assert.IsTrue(InterludeAnimResourceTakeTable.TryGetResourcesTakeNameForMesh(
            "a_traderC_Fhuman_m00", "a_sanctuary_teacher_FHuman_anim", "wait_1HS", out string traderC));
        Assert.AreEqual("a_traderC_FHuman_m00.ao_ao_Wait_1HS", traderC);
    }

    [Test]
    public void Notifyless_official_walk_run_sequence_provides_clock_from_anim_sequences_tsv()
    {
        // Skirt_FDarkElf Walk_Hand_FDarkElf has no rows in anim-sequence-notifies.tsv,
        // but exists in anim-sequences.tsv with frames=19, rate=24.0.
        Assert.IsFalse(AnimNotifyTable.TryGetByMeshSequence("Skirt_FDarkElf", "Walk_Hand_FDarkElf", out _));
        Assert.IsTrue(AnimNotifyTable.TryGetSequenceClock("Skirt_FDarkElf", "Walk_Hand_FDarkElf", out int frames, out float rate));
        Assert.AreEqual(19, frames);
        Assert.AreEqual(24f, rate, 0.001f);
    }

    [Test]
    public void LogMissing_deduplicates_by_mesh_sequence_reason_not_catalog_path()
    {
        InterludeAnimationClipResolver.ResetMissingLogForTests();
        var logged = new List<string>();
        Application.LogCallback handler = (condition, stackTrace, type) =>
        {
            if (type == LogType.Error)
                logged.Add(condition);
        };
        Application.logMessageReceived += handler;
        try
        {
            LogAssert.ignoreFailingMessages = true;
            InterludeAnimationClipResolver.LogMissing(
                "catalog|meshA|Walk|missing_take_row",
                "mesh=meshA sequence=Walk reason=missing_take_row",
                InterludeAnimResourceTakeTable.CatalogPath);
            InterludeAnimationClipResolver.LogMissing(
                "catalog|meshB|run|missing_take_row",
                "mesh=meshB sequence=run reason=missing_take_row",
                InterludeAnimResourceTakeTable.CatalogPath);
            // Duplicate of meshA|Walk must be suppressed.
            InterludeAnimationClipResolver.LogMissing(
                "catalog|meshA|Walk|missing_take_row",
                "mesh=meshA sequence=Walk reason=missing_take_row",
                InterludeAnimResourceTakeTable.CatalogPath);
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
            Application.logMessageReceived -= handler;
        }

        Assert.AreEqual(2, logged.Count, "Two distinct missing (mesh, sequence, reason) rows must both log once.");
    }

    [Test]
    public void Every_skeletal_mesh_table_entry_resolves_identically_in_csharp_resolver()
    {
        Assert.Greater(InterludeSkeletalMeshAnimationTable.Count, 900);
        foreach (KeyValuePair<string, string> kv in InterludeSkeletalMeshAnimationTable.Entries)
        {
            string resolved = InterludeAnimationClipResolver.ResolveCreatureMeshAnimation(kv.Key, null);
            Assert.IsNotNull(resolved, "meshStem=" + kv.Key);
            Assert.IsTrue(
                string.Equals(resolved, kv.Value, System.StringComparison.OrdinalIgnoreCase),
                "meshStem=" + kv.Key + " expected=" + kv.Value + " actual=" + resolved);
        }
    }

    [Test]
    public void NpcAnimationAudioHandler_Initialize_accepts_MonSound_and_empty_damage_sound_without_error()
    {
        var go = new GameObject("TestNpcVoice");
        try
        {
            var npc = go.AddComponent<NpcEntity>();
            var grp = new Npcgrp
            {
                NpcId = 31851,
                DamageSounds = new[] { "MonSound.treant_dmg_1", "MonSound.treant_dmg_2", "MonSound.treant_dmg_3" }
            };
            npc.NpcData = new NpcData(new NpcName(), grp);

            var handler = go.AddComponent<NpcAnimationAudioHandler>();
            MethodInfo init = typeof(NpcAnimationAudioHandler).GetMethod(
                "Initialize",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(init);
            init.Invoke(handler, null);

            // Empty damage_sound ({}) must also not log any error.
            grp.DamageSounds = DatUtils.ParseArray("{}");
            init.Invoke(handler, null);

            LogAssert.NoUnexpectedReceived();
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void MonsterAnimationAudioHandler_Initialize_accepts_ChrSound_and_MonSound2_without_error()
    {
        var go = new GameObject("TestMonsterVoice");
        try
        {
            var monster = go.AddComponent<MonsterEntity>();
            var grp = new Npcgrp
            {
                NpcId = 20001,
                DamageSounds = new[] { "ChrSound.MHFighter_Dmg_1" }
            };
            monster.NpcData = new NpcData(new NpcName(), grp);

            var handler = go.AddComponent<MonsterAnimationAudioHandler>();
            MethodInfo init = typeof(MonsterAnimationAudioHandler).GetMethod(
                "Initialize",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(init);
            init.Invoke(handler, null);

            grp.DamageSounds = new[] { "MonSound2.golem_dmg_1" };
            init.Invoke(handler, null);

            LogAssert.NoUnexpectedReceived();
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }
}
