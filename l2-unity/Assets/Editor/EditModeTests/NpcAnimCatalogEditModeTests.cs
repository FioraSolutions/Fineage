using System;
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
}