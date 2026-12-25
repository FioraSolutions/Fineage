using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2811: notifyless official sequences must not log missing notify rows; binding resolution is explicit.
/// </summary>
public sealed class AnimNotifyIdleWait2811EditModeTests
{
    const string Header =
        "package\tanimation\tsequence\ttime\tclass\tnotify\tfunction\tvolume\tradius\tsound\tsounds\tsurface_step\tframe_count\trate\trandom";

    static string Row(string animation, string sequence, float time = 0.3f) =>
        string.Join("\t", "Test", animation, sequence, time.ToString("F4", System.Globalization.CultureInfo.InvariantCulture),
            "AnimNotify_Sound", "n", "f", "100", "250", "", "", "0", "30", "30", "100");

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
        string path = Path.Combine(Application.streamingAssetsPath, AnimNotifyTable.RelativePath);
        AnimNotifyTable.LoadFrom(File.ReadAllText(path), path);
    }

    [Test]
    public void ResolveBindings_table_match_with_rows_returns_bindings()
    {
        var result = AnimNotifyPlayback.ResolveBindingsForClip("walk_1HS_FDarkElf", "FDarkElf_anim");
        Assert.IsNull(result.Error);
        Assert.IsNotNull(result.Bindings);
        Assert.Greater(result.Bindings.Count, 0);
        Assert.AreEqual("FDarkElf_anim", result.Animation);
        Assert.AreEqual("Walk_1HS_FDarkElf", result.Sequence);
    }

    [TestCase("MFighter_m000_b.ao_wait_Dual_MFighter", "MFighter_anim", "Wait_dual_MFighter")]
    [TestCase("MMagic_M000_b.ao_wait_1HS_MMagic", "MMagic_anim", "wait_1HS_Mmagic")]
    public void ResolveBindings_notifyless_official_sequence_returns_empty_bindings(
        string clipName, string meshAnim, string expectedSequence)
    {
        var result = AnimNotifyPlayback.ResolveBindingsForClip(clipName, meshAnim);
        Assert.IsNull(result.Error, result.Error);
        Assert.IsNotNull(result.Bindings);
        Assert.AreEqual(0, result.Bindings.Count);
        Assert.AreEqual(meshAnim, result.Animation);
        Assert.IsNotNull(result.Sequence);
        Assert.IsTrue(
            string.Equals(result.Sequence, expectedSequence, System.StringComparison.OrdinalIgnoreCase),
            "expected official sequence name, got " + result.Sequence);
    }

    [Test]
    public void ResolveBindings_table_match_without_mesh_rows_returns_error()
    {
        string table = Header + "\n" + Row("FDarkElf_anim", "Walk_1HS_FDarkElf") + "\n";
        LogAssert.Expect(
            LogType.Error,
            new System.Text.RegularExpressions.Regex("empty walk/run footstep notifies.*test-gap\\.tsv"));
        AnimNotifyTable.LoadFrom(table, "test-gap.tsv");
        StripMeshSequenceRows("FDarkElf_anim", "Walk_1HS_FDarkElf");

        var result = AnimNotifyPlayback.ResolveBindingsForClip("walk_1HS_FDarkElf", "FDarkElf_anim");
        Assert.IsNull(result.Bindings);
        Assert.IsNotNull(result.Error);
        StringAssert.Contains("no notify row", result.Error);
        StringAssert.Contains("Walk_1HS_FDarkElf", result.Error);
    }

    [Test]
    public void ResolveBindings_unresolved_clip_returns_error()
    {
        var result = AnimNotifyPlayback.ResolveBindingsForClip("TotallyUnknownClip_xyz", "MFighter_anim");
        Assert.IsNull(result.Bindings);
        StringAssert.Contains("no official sequence", result.Error);
    }

    [Test]
    public void Wait_sequences_do_not_require_uk_verification_warning()
    {
        Assert.IsFalse(AnimNotifyPlayback.OfficialSequenceNeedsNotifylessUkVerification("Wait_dual_Mfighter"));
        Assert.IsFalse(AnimNotifyPlayback.OfficialSequenceNeedsNotifylessUkVerification("wait_1HS_FDarkElf"));
    }

    [Test]
    public void Walk_and_attack_sequences_require_uk_verification_when_notifyless()
    {
        Assert.IsTrue(AnimNotifyPlayback.OfficialSequenceNeedsNotifylessUkVerification("Walk_1HS_FDarkElf"));
        Assert.IsTrue(AnimNotifyPlayback.OfficialSequenceNeedsNotifylessUkVerification("Run_Hand_MFighter"));
        Assert.IsTrue(AnimNotifyPlayback.OfficialSequenceNeedsNotifylessUkVerification("Atk01_1HS_FFighter"));
        Assert.IsFalse(AnimNotifyPlayback.OfficialSequenceNeedsNotifylessUkVerification("atkWait_1HS_FFighter"));
    }

    [Test]
    public void Table_failed_to_load_surfaces_error_not_silent_empty()
    {
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("AnimNotifyTable"));
        AnimNotifyTable.LoadFrom("", "missing-notify-table.tsv");
        Assert.IsFalse(string.IsNullOrEmpty(AnimNotifyTable.LoadError));

        var result = AnimNotifyPlayback.ResolveBindingsForClip(
            "MFighter_m000_b.ao_wait_Dual_MFighter", "MFighter_anim");
        Assert.IsNull(result.Bindings);
        StringAssert.Contains("AnimNotifyTable", result.Error);
    }

    [TestCase("MFighter_m000_b.ao_wait_Dual_MFighter", "MFighter_anim", false)]
    [TestCase("MMagic_M000_b.ao_wait_1HS_MMagic", "MMagic_anim", false)]
    [TestCase("walk_1HS_FDarkElf", "FDarkElf_anim", true)]
    public void TryResolve_sets_hasNotifyRows_from_match_source(string clip, string meshAnim, bool expectRows)
    {
        Assert.IsTrue(AnimNotifySequenceResolver.TryResolve(
            clip,
            meshAnim,
            out _,
            out _,
            out bool hasNotifyRows,
            out string error),
            error);
        Assert.IsNull(error);
        Assert.AreEqual(expectRows, hasNotifyRows);
    }

    static void StripMeshSequenceRows(string animation, string sequence)
    {
        FieldInfo field = typeof(AnimNotifyTable).GetField(
            "ByMeshSequence",
            BindingFlags.NonPublic | BindingFlags.Static);
        Assert.IsNotNull(field);
        var dict = (Dictionary<string, List<AnimNotifyBinding>>)field.GetValue(null);
        string key = animation + "\0" + sequence;
        Assert.IsTrue(dict.ContainsKey(key), "expected mesh/sequence key in test table");
        dict[key] = new List<AnimNotifyBinding>();
    }
}