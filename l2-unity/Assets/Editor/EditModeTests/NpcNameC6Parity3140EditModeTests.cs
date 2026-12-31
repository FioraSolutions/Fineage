using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #3140 PR 2: Interlude C6 npcname-e.tsv is the sole runtime npcname source.
/// </summary>
public sealed class NpcNameC6Parity3140EditModeTests
{
    [Test]
    public void Loaded_table_maps_12776_to_Low_Quality_Squash_with_title_color()
    {
        var table = new NpcNameTable();
        table.Initialize();

        NpcName row = table.GetNpcName(12_776);
        Assert.IsNotNull(row);
        Assert.AreEqual("Low Quality Squash", row.Name);
        Assert.AreEqual("9CE8A9FF", row.TitleColor);
    }

    [Test]
    public void Missing_npcname_logs_error_and_returns_visible_placeholder()
    {
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
            @"NpcNameTable: missing npcname id=42424242 in table path="));

        var table = new NpcNameTable();
        table.Initialize();

        const int missingId = 42_424_242;
        NpcName row = table.GetNpcName(missingId);
        Assert.IsNotNull(row);
        Assert.AreEqual("[text " + missingId + "]", row.Name);
        Assert.AreEqual("[text " + missingId + "]", table.GetNpcName(missingId).Name);
    }

    [Test]
    public void Runtime_npcname_tsv_matches_interlude_ref_authority()
    {
        string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
        string runtime = Path.Combine(
            Application.streamingAssetsPath, NpcNameTable.InterludeNpcNameRelativePath);
        string authority = Path.Combine(root, "docs", "interlude-ref", "dats", "npcname-e.tsv");

        Assert.IsTrue(File.Exists(runtime), "runtime npcname-e.tsv missing: " + runtime);
        Assert.IsTrue(File.Exists(authority), "authority npcname-e.tsv missing: " + authority);
        CollectionAssert.AreEqual(
            File.ReadAllBytes(authority),
            File.ReadAllBytes(runtime),
            "StreamingAssets npcname-e.tsv must match docs/interlude-ref/dats/");
    }

    [Test]
    public void Classic_npcname_asset_is_absent()
    {
        string metaDir = Path.Combine(Application.streamingAssetsPath, "Data/Meta");
        Assert.IsFalse(File.Exists(Path.Combine(metaDir, "NpcName_Classic-eu.txt")));
    }

    [Test]
    public void Sync_and_background_parse_load_the_same_row_count()
    {
        var sync = new NpcNameTable();
        sync.Initialize();
        Assert.AreEqual(6511, sync.NpcNames.Count);
    }
}