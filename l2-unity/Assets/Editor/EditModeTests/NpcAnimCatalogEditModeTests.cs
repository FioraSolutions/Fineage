using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>#2352: LineageNPCs UKX clip names (mesh.ao|Seq, double .ao_ Resources takes) ↔ AnimTween.</summary>
public sealed class NpcAnimCatalogEditModeTests
{
    [OneTimeSetUp]
    public void LoadTables()
    {
        AnimTweenTable.Instance.Initialize();
        InterludeAnimResourceTakeTable.EnsureLoaded();
        string path = Path.Combine(Application.streamingAssetsPath, AnimNotifyTable.RelativePath);
        AnimNotifyTable.TextOverride = null;
        AnimNotifyTable.LoadFrom(File.ReadAllText(path), path);
    }

    [Test]
    public void Resource_take_maps_fox_wait_to_young_fox_identity_take()
    {
        string take = InterludeAnimResourceTakeTable.ResourcesTakeName("Fox_anim", "Wait");
        Assert.AreEqual("Wait", take);
    }

    [Test]
    public void Resource_take_maps_e_guard_morc_run_bow_to_nested_Model_take()
    {
        string take = InterludeAnimResourceTakeTable.ResourcesTakeName("e_guard_MOrc_anim", "run_bow");
        Assert.AreEqual("e_guard_MOrc_m00.ao_ao_Run_Bow", take);
    }

    [Test]
    public void Resource_take_maps_e_guard_mdwarf_run_bow_to_nested_Model_take()
    {
        string take = InterludeAnimResourceTakeTable.ResourcesTakeName("e_guard_MDwarf_anim", "run_bow");
        Assert.AreEqual("e_guard_MDwarf_m00.ao_ao_Run_Bow", take);
    }

    [Test]
    public void Every_shipped_creature_clip_with_animtween_row_resolves_in_resource_take_catalog()
    {
        AnimTweenTable table = AnimTweenTable.Instance;
        string animRoot = Path.Combine(Application.dataPath, "Resources/Data/Animations");
        string[] packages = { "LineageMonsters", "LineageNPCs", "LineageNPCs4" };
        var misses = new List<string>(32);

        for (int p = 0; p < packages.Length; p++)
        {
            string packageDir = Path.Combine(animRoot, packages[p]);
            if (!Directory.Exists(packageDir))
                continue;

            foreach (string animPath in Directory.EnumerateFiles(packageDir, "*.anim", SearchOption.AllDirectories))
            {
                string stem = Path.GetFileNameWithoutExtension(animPath);
                string meshStem = ClipMeshStem(stem);
                if (string.IsNullOrEmpty(meshStem))
                    continue;

                string resourcesTake = TryResourcesTakeSuffix(meshStem, stem);
                if (string.IsNullOrEmpty(resourcesTake))
                    continue;

                string sequence = AnimTweenSequenceFromShippedClip(stem, resourcesTake);
                if (string.IsNullOrEmpty(sequence))
                    continue;

                string meshAnim = InterludeAnimationClipResolver.ResolveCreatureMeshAnimation(meshStem, stem);
                if (!table.TryResolveExactSequence(meshAnim, sequence, out string canonicalSeq))
                    continue;

                try
                {
                    InterludeAnimResourceTakeTable.ResourcesTakeName(meshAnim, canonicalSeq);
                }
                catch (Exception ex)
                {
                    misses.Add(meshAnim + "\t" + canonicalSeq + "\t" + stem + " → " + ex.Message);
                }
            }
        }

        if (misses.Count > 0)
            Assert.Fail("Missing InterludeAnimResourceTake rows:\n" + string.Join("\n", misses));
    }

    [Test]
    public void Resource_take_maps_trader_walk_1hs_to_nested_LineageNPCs_suffix()
    {
        string take = InterludeAnimResourceTakeTable.ResourcesTakeName("a_trader_FDarkElf_anim", "walk_1hs");
        Assert.AreEqual("a_trader_FDarkElf_m00.ao_Walk_1HS", take);
    }

    [Test]
    public void Creature_locomotion_loads_trader_walk_1hs_from_LineageNPCs_Model()
    {
        AnimationClip clip = InterludeAnimationClipResolver.TryLoadCreatureLocomotion(
            "a_trader_fdarkelf_m00",
            "a_trader_fdarkelf_m00",
            "a_trader_FDarkElf_anim",
            "walk",
            "_1hs");
        Assert.IsNotNull(clip, "walk_1hs double-prefix take under LineageNPCs");
        StringAssert.Contains("Walk_1HS", clip.name);
    }

    [Test]
    public void Notify_resolver_reads_UKX_pipe_clip_name_and_Dual_suffix()
    {
        Assert.IsTrue(AnimNotifySequenceResolver.TryResolve(
            "a_trader_FDarkElf_m00.ao|SpWait01",
            "a_trader_FDarkElf_anim",
            out string animation,
            out string sequence,
            out string error));
        Assert.IsNull(error);
        Assert.AreEqual("a_trader_FDarkElf_anim", animation);
        Assert.AreEqual("SpWait01", sequence);

        Assert.IsTrue(AnimNotifySequenceResolver.TryResolve(
            "FDarkElf_m000_b.ao|Walk_Dual_FDarkElf",
            "FDarkElf_anim",
            out animation,
            out sequence,
            out error));
        Assert.IsNull(error);
        Assert.AreEqual("Walk_Dual_FDarkElf", sequence);
    }

    [Test]
    public void Locomotion_loop_detection_uses_sequence_after_pipe_not_mesh_stem()
    {
        Assert.IsTrue(L2AnimClipPipeline.ShouldLoopCreatureLocomotion("a_guard_MHuman_m00.ao|Run_1HS"));
        Assert.IsFalse(L2AnimClipPipeline.ShouldLoopCreatureLocomotion("a_guard_MHuman_m00.ao|SpWait01"));
    }

    [Test]
    public void Resource_take_throws_when_catalog_has_no_mesh_sequence_row()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            InterludeAnimResourceTakeTable.ResourcesTakeName("totally_missing_mesh_anim", "Wait"));
        StringAssert.Contains("totally_missing_mesh_anim", ex.Message);
        StringAssert.Contains("Wait", ex.Message);
        StringAssert.Contains("InterludeAnimResourceTake.tsv", ex.Message);
    }

    [Test]
    public void Clip_name_parse_throws_on_unknown_format()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            InterludeAnimClipNameParse.AnimTweenSequenceFromClipName("not.a.shipped.l2.clip"));
        StringAssert.Contains("not.a.shipped.l2.clip", ex.Message);
    }

    static string ClipMeshStem(string clipName)
    {
        if (string.IsNullOrEmpty(clipName))
            return null;
        int idx = clipName.IndexOf(".ao_", StringComparison.OrdinalIgnoreCase);
        if (idx <= 0)
            return null;
        return clipName.Substring(0, idx);
    }

    static string TryResourcesTakeSuffix(string clipFileStem, string clipStem)
    {
        if (string.IsNullOrEmpty(clipFileStem) || string.IsNullOrEmpty(clipStem))
            return null;
        string prefix = clipFileStem + ".ao_";
        if (!clipStem.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return null;
        string take = clipStem.Substring(prefix.Length);
        return take.Length > 0 ? take : null;
    }

    static string AnimTweenSequenceFromShippedClip(string clipStem, string resourcesTake)
    {
        if (!string.IsNullOrEmpty(resourcesTake))
        {
            int idx = resourcesTake.LastIndexOf(".ao_ao_", StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                string seq = resourcesTake.Substring(idx + ".ao_ao_".Length);
                if (!string.IsNullOrEmpty(seq))
                    return seq;
            }
        }

        return InterludeAnimClipNameParse.AnimTweenSequenceFromClipName(clipStem);
    }

    [Test]
    public void All_imported_npc_death_clips_are_one_shot_and_deathwait_clips_loop()
    {
        string[] folders =
        {
            "Assets/Resources/Data/Animations/LineageNPCs",
            "Assets/Resources/Data/Animations/LineageNPCs2",
            "Assets/Resources/Data/Animations/LineageNPCs4",
            "Assets/Resources/Data/Animations/LineageNPCsEV",
        };
        var existingFolders = new System.Collections.Generic.List<string>();
        foreach (string folder in folders)
        {
            if (UnityEditor.AssetDatabase.IsValidFolder(folder))
                existingFolders.Add(folder);
        }

        string[] guids = UnityEditor.AssetDatabase.FindAssets("t:AnimationClip", existingFolders.ToArray());
        Assert.Greater(guids.Length, 0, "expected imported NPC AnimationClips");

        var violations = new System.Collections.Generic.List<string>();
        int deathChecked = 0;
        int deathWaitChecked = 0;
        foreach (string guid in guids)
        {
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
            // Runtime NPC controllers bind the extracted .anim clips; embedded FBX takes are unused
            // and out of FineageAssetImportPostprocessor's loop policy (.anim only). LoadAssetAtPath on
            // an .fbx returns an arbitrary first take, so checking it tests nothing real.
            if (!path.EndsWith(".anim", System.StringComparison.OrdinalIgnoreCase))
                continue;
            AnimationClip clip = UnityEditor.AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
                continue;

            // Check deathwait BEFORE death (shared production classifier).
            if (L2AnimClipPipeline.IsDeathWaitSequence(clip.name))
            {
                deathWaitChecked++;
                if (!clip.isLooping)
                    violations.Add("deathwait must loop (m_LoopTime=1): " + path);
            }
            else if (L2AnimClipPipeline.IsDeathSequence(clip.name))
            {
                deathChecked++;
                if (clip.isLooping)
                    violations.Add("death must NOT loop (m_LoopTime=0): " + path);
            }
        }

        Assert.Greater(deathChecked, 0, "expected at least one NPC death clip");
        Assert.Greater(deathWaitChecked, 0, "expected at least one NPC deathwait clip");
        Assert.IsEmpty(violations, string.Join("\n", violations));
    }
}