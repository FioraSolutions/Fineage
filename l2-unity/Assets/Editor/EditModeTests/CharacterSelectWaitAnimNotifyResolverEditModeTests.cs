using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Character-select idle poses often have zero AnimNotify rows; they must still resolve against InterludeAnimResourceTake.tsv.
/// </summary>
public sealed class CharacterSelectWaitAnimNotifyResolverEditModeTests
{
    [SetUp]
    public void SetUp()
    {
        string path = Path.Combine(Application.streamingAssetsPath, AnimNotifyTable.RelativePath);
        AnimNotifyTable.TextOverride = null;
        AnimNotifyTable.ErrorLogged = null;
        AnimNotifyTable.LoadFrom(File.ReadAllText(path), path);
        Assert.IsTrue(AnimNotifyTable.IsLoaded, AnimNotifyTable.LoadError);
        InterludeAnimResourceTakeTable.EnsureLoaded();
    }

    [TearDown]
    public void TearDown()
    {
        AnimNotifyTable.TextOverride = null;
        AnimNotifyTable.ErrorLogged = null;
    }

    [TestCase("MFighter_m000_b.ao_wait_Dual_MFighter", "MFighter_anim")]
    [TestCase("MOrc_m000_b.ao_Wait_Hand_MOrc", "MOrc_anim")]
    [TestCase("MMagic_M000_b.ao_wait_1HS_MMagic", "MMagic_anim")]
    [TestCase("FFighter_m000_b.ao_Wait_Pole_FFighter", "FFighter_anim")]
    public void Character_select_wait_clips_resolve_without_official_sequence_error(
        string clipName,
        string meshAnim)
    {
        Assert.IsTrue(AnimNotifySequenceResolver.TryResolve(
            clipName,
            meshAnim,
            out string animation,
            out string sequence,
            out bool hasNotifyRows,
            out string error),
            error);
        Assert.IsNull(error);
        Assert.AreEqual(meshAnim, animation);
        Assert.IsNotNull(sequence);
        Assert.IsFalse(hasNotifyRows, "wait poses resolve via InterludeAnimResourceTake, not notify rows");
        Assert.IsFalse(AnimNotifyTable.TryGetByMeshSequence(meshAnim, sequence, out _),
            "wait poses with no notifies must not require anim-sequence-notifies.tsv rows");
    }

    [Test]
    public void Scoring_match_keeps_notify_rows_when_catalog_also_has_sequence()
    {
        // Resources-style casing is not a notify-table sequence key; scoring must win over catalog fallback.
        Assert.IsTrue(AnimNotifySequenceResolver.TryResolve(
            "walk_1HS_FDarkElf",
            "FDarkElf_anim",
            out string animation,
            out string sequence,
            out bool hasNotifyRows,
            out string error),
            error);
        Assert.IsNull(error);
        Assert.IsTrue(hasNotifyRows, "scoring match must retain notify rows");
        Assert.AreEqual("FDarkElf_anim", animation);
        Assert.AreEqual("Walk_1HS_FDarkElf", sequence);
        Assert.IsTrue(AnimNotifyTable.TryGetByMeshSequence(animation, sequence, out var bindings));
        Assert.Greater(bindings.Count, 0, "scored sequence must keep walk surface notifies");
    }

    [Test]
    public void Bogus_clip_still_reports_no_official_sequence()
    {
        Assert.IsFalse(AnimNotifySequenceResolver.TryResolve(
            "TotallyUnknownClip_xyz",
            "MFighter_anim",
            out _,
            out _,
            out string error));
        StringAssert.Contains("no official sequence", error);
        StringAssert.Contains("TotallyUnknownClip_xyz", error);
    }
}