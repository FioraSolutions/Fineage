using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #3140 PR 1a: Interlude C6 sysstring-e.tsv is the sole runtime sysstring source.
/// </summary>
public sealed class SysStringC6Parity3140EditModeTests
{
    [Test]
    public void Loaded_table_maps_1337_to_Confirm_and_1342_to_Cancel()
    {
        var table = new SysStringTable();
        table.Initialize();

        Assert.AreEqual("Confirm", table.Get(1337));
        Assert.AreEqual("Cancel", table.Get(1342));
        Assert.AreEqual("Confirm", table.GetInterlude(1337));
    }

    [Test]
    public void Missing_sysstring_logs_error_and_returns_visible_placeholder()
    {
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
            @"SysStringTable: missing sysstring id=42424242 in table path="));

        var table = new SysStringTable();
        table.Initialize();

        const int missingId = 42_424_242;
        Assert.AreEqual("[text " + missingId + "]", table.Get(missingId));
        // Second lookup must not log again for the same id in one table instance.
        Assert.AreEqual("[text " + missingId + "]", table.Get(missingId));
    }

    [Test]
    public void Runtime_sysstring_tsv_matches_interlude_ref_authority()
    {
        string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
        string runtime = Path.Combine(
            Application.streamingAssetsPath, SysStringTable.InterludeSysStringRelativePath);
        string authority = Path.Combine(
            root, "docs", "interlude-ref", "dats", "sysstring-e.tsv");

        Assert.IsTrue(File.Exists(runtime), "runtime sysstring-e.tsv missing: " + runtime);
        Assert.IsTrue(File.Exists(authority), "authority sysstring-e.tsv missing: " + authority);
        CollectionAssert.AreEqual(
            File.ReadAllBytes(authority),
            File.ReadAllBytes(runtime),
            "StreamingAssets sysstring-e.tsv must match docs/interlude-ref/dats/");
    }

    [Test]
    public void Classic_sysstring_and_actionname_assets_are_absent()
    {
        string metaDir = Path.Combine(Application.streamingAssetsPath, "Data/Meta");
        Assert.IsFalse(File.Exists(Path.Combine(metaDir, "SysString_Classic-eu.txt")));
        Assert.IsFalse(File.Exists(Path.Combine(metaDir, "ActionName_Classic-eu.txt")));
    }
}