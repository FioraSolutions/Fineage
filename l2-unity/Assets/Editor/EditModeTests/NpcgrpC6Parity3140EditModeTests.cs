using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #3140 PR 4: Interlude-trimmed Npcgrp.txt replaces Npcgrp_Classic.txt.
/// </summary>
public sealed class NpcgrpC6Parity3140EditModeTests
{
    [Test]
    public void Runtime_npcgrp_matches_interlude_ref_authority()
    {
        string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
        string runtime = Path.Combine(
            Application.streamingAssetsPath, NpcgrpTable.InterludeNpcgrpRelativePath);
        string authority = Path.Combine(root, "docs", "interlude-ref", "dats", "npcgrp-runtime.txt");

        Assert.IsTrue(File.Exists(runtime), "runtime Npcgrp.txt missing: " + runtime);
        Assert.IsTrue(File.Exists(authority), "authority npcgrp-runtime.txt missing: " + authority);
        CollectionAssert.AreEqual(
            File.ReadAllBytes(authority),
            File.ReadAllBytes(runtime),
            "StreamingAssets Npcgrp.txt must match docs/interlude-ref/dats/npcgrp-runtime.txt");
    }

    [Test]
    public void Classic_npcgrp_asset_is_absent()
    {
        string metaDir = Path.Combine(Application.streamingAssetsPath, "Data/Meta");
        Assert.IsFalse(File.Exists(Path.Combine(metaDir, "Npcgrp_Classic.txt")));
    }

    [Test]
    public void Missing_npcgrp_logs_error_and_returns_null()
    {
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
            @"NpcgrpTable: missing npcgrp npc_id=42424242 in table path="));

        var table = new NpcgrpTable();
        table.Initialize();

        Assert.IsNull(table.GetNpcgrp(42_424_242));
        Assert.IsNull(table.GetNpcgrp(42_424_242));
    }

    [Test]
    public void Loaded_table_includes_interlude_npc_29022_with_retail_mesh()
    {
        var table = new NpcgrpTable();
        table.Initialize();

        Npcgrp row = table.GetNpcgrp(29_022);
        Assert.IsNotNull(row);
        Assert.AreEqual("LineageMonsters.zaken_m00", row.Mesh);
    }
}