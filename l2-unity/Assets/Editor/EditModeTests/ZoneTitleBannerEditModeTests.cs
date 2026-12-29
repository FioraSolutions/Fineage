using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

public class ZoneTitleBannerEditModeTests
{
    static InterludeZoneNameTable Load()
    {
        string path = Path.Combine(Application.streamingAssetsPath, InterludeZoneNameTable.RelativePath);
        Assert.IsTrue(File.Exists(path), "missing " + path);
        var errors = new List<string>();
        InterludeZoneNameTable table = InterludeZoneNameTable.Parse(File.ReadAllText(path), errors);
        Assert.AreEqual(0, errors.Count, string.Join("\n", errors));
        return table;
    }

    [Test]
    public void Runtime_copy_matches_interlude_reference()
    {
        string docs = File.ReadAllText(Path.Combine(Application.dataPath, "../docs/interlude-ref/dats/zonename-e.tsv"));
        string runtime = File.ReadAllText(Path.Combine(Application.streamingAssetsPath, InterludeZoneNameTable.RelativePath));
        Assert.AreEqual(docs, runtime);
        Assert.Greater(Load().Count, 300);
    }

    [TestCase(83000f, 148000f, -3400f, "Giran Castle Town")]
    [TestCase(-84000f, 243000f, -3700f, "Talking Island Village")]
    [TestCase(15600f, 142900f, -2700f, "Town of Dion")]
    [TestCase(-14200f, 123500f, -3100f, "Town of Gludio")]
    [TestCase(147000f, 26000f, -2200f, "Town of Aden")]
    [TestCase(82900f, 53200f, -1490f, "Town of Oren")]
    [TestCase(87300f, -143200f, -1290f, "Town of Schuttgart")]
    [TestCase(46900f, 51500f, -2970f, "Elven Village")]
    public void Key_towns_resolve_to_interlude_names(float x, float y, float z, string expected)
    {
        Assert.IsTrue(Load().TryResolveL2(x, y, z, out InterludeZoneNameTable.Row row));
        Assert.AreEqual(expected, row.Name);
    }

    [Test]
    public void Underground_band_wins_inside_its_height_range()
    {
        InterludeZoneNameTable table = Load();
        Assert.IsTrue(table.TryResolve(19, 23, -6000f, out InterludeZoneNameTable.Row row));
        Assert.AreEqual("The Ant Nest", row.Name);
        Assert.IsTrue(table.TryResolve(19, 23, 0f, out row));
        Assert.AreNotEqual("The Ant Nest", row.Name);
    }

    [Test]
    public void Unknown_tile_has_no_title()
    {
        Assert.IsFalse(Load().TryResolve(1, 1, 0f, out InterludeZoneNameTable.Row row));
        Assert.IsNull(row);
    }

    [Test]
    public void Bad_rows_are_reported()
    {
        var errors = new List<string>();
        InterludeZoneNameTable t = InterludeZoneNameTable.Parse("header\nx\t1\n5\t1\t2\t3\t10\t-10\t\t\n", errors);
        Assert.AreEqual(0, t.Count);
        Assert.AreEqual(2, errors.Count);
    }

    [Test]
    public void Same_zone_does_not_retrigger_new_zone_does()
    {
        var tracker = new ZoneTitleTransitionTracker();
        tracker.OnSample(43, true, out bool try43);
        Assert.IsTrue(try43);
        tracker.MarkPresented(43);
        tracker.OnSample(43, true, out bool tryAgain);
        Assert.IsFalse(tryAgain);
        tracker.OnSample(48, true, out bool try48);
        Assert.IsTrue(try48);
        tracker.MarkPresented(48);
        tracker.OnSample(43, true, out bool tryBack);
        Assert.IsTrue(tryBack);
        tracker.Reset();
        tracker.OnSample(43, true, out bool afterReset);
        Assert.IsTrue(afterReset);
    }

    [Test]
    public void Fade_runs_in_hold_out_then_hides()
    {
        var fade = new ZoneTitleFadeState();
        Assert.IsFalse(fade.Visible);
        Assert.AreEqual(0f, fade.Advance(1f));
        fade.Begin();
        Assert.AreEqual(ZoneTitlePhase.FadeIn, fade.Current);
        Assert.AreEqual(0.5f, fade.Advance(ZoneTitleFadeState.FadeInSeconds * 0.5f), 1e-4f);
        fade.Advance(ZoneTitleFadeState.FadeInSeconds * 0.5f);
        Assert.AreEqual(ZoneTitlePhase.Hold, fade.Current);
        Assert.AreEqual(1f, fade.Advance(ZoneTitleFadeState.HoldSeconds - 0.01f), 1e-4f);
        fade.Advance(0.01f + ZoneTitleFadeState.FadeOutSeconds * 0.5f);
        Assert.AreEqual(ZoneTitlePhase.FadeOut, fade.Current);
        Assert.AreEqual(0.5f, fade.Alpha, 1e-3f);
        fade.Advance(ZoneTitleFadeState.FadeOutSeconds);
        Assert.IsFalse(fade.Visible);
        Assert.AreEqual(0f, fade.Alpha);
    }

    [Test]
    public void Restart_while_visible_begins_fresh_fade()
    {
        var fade = new ZoneTitleFadeState();
        fade.Begin();
        fade.Advance(ZoneTitleFadeState.FadeInSeconds + ZoneTitleFadeState.HoldSeconds + 0.2f);
        Assert.AreEqual(ZoneTitlePhase.FadeOut, fade.Current);
        fade.Begin();
        Assert.AreEqual(ZoneTitlePhase.FadeIn, fade.Current);
        Assert.AreEqual(0f, fade.Alpha);
    }
}
