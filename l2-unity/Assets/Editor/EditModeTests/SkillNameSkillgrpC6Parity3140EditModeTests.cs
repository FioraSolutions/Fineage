using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #3140 PR 3: C6 skillname-e.tsv and Interlude-filtered Skillgrp_Supplement replace Classic tables.
/// </summary>
public sealed class SkillNameSkillgrpC6Parity3140EditModeTests
{
    [Test]
    public void Loaded_skillname_maps_3_1_to_Power_Strike()
    {
        var table = new SkillNameTable();
        table.Initialize();

        SkillNameData row = table.GetName(3, 1);
        Assert.IsNotNull(row);
        Assert.AreEqual("Power Strike", row.Name);
        Assert.That(row.Desc, Does.Contain("Power 25"));
    }

    [Test]
    public void Missing_skillname_logs_error_and_returns_visible_placeholder()
    {
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
            @"SkillNameTable: missing skillname id=42424242 level=7 in table path="));

        var table = new SkillNameTable();
        table.Initialize();

        SkillNameData row = table.GetName(42_424_242, 7);
        Assert.IsNotNull(row);
        Assert.AreEqual("[text 42424242]", row.Name);
        Assert.AreEqual("[text 42424242]", table.GetName(42_424_242, 7).Name);
    }

    [Test]
    public void Runtime_skillname_tsv_matches_interlude_ref_authority()
    {
        string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
        string runtime = Path.Combine(
            Application.streamingAssetsPath, SkillNameTable.InterludeSkillNameRelativePath);
        string authority = Path.Combine(root, "docs", "interlude-ref", "dats", "skillname-e.tsv");

        Assert.IsTrue(File.Exists(runtime), "runtime skillname-e.tsv missing: " + runtime);
        Assert.IsTrue(File.Exists(authority), "authority skillname-e.tsv missing: " + authority);
        CollectionAssert.AreEqual(
            File.ReadAllBytes(authority),
            File.ReadAllBytes(runtime),
            "StreamingAssets skillname-e.tsv must match docs/interlude-ref/dats/");
    }

    [Test]
    public void Classic_skillname_assets_are_absent()
    {
        string metaDir = Path.Combine(Application.streamingAssetsPath, "Data/Meta");
        Assert.IsFalse(File.Exists(Path.Combine(metaDir, "SkillName_Classic-eu.txt")));
        Assert.IsFalse(File.Exists(Path.Combine(metaDir, "Skillname_interlude-e.txt")));
        Assert.IsFalse(File.Exists(Path.Combine(metaDir, "Skillgrp_Classic.txt")));
    }

    [Test]
    public void Sync_skillname_table_loads_29748_rows()
    {
        var table = new SkillNameTable();
        table.Initialize();
        int count = 0;
        foreach (Dictionary<int, SkillNameData> levels in table.Names.Values)
            count += levels.Count;
        Assert.AreEqual(29748, count);
    }

    [Test]
    public void Skillgrp_supplement_applies_cool_time_without_Classic_table()
    {
        var skillGrps = new SkillgrpTable();
        skillGrps.Initialize();
        Skillgrp row = skillGrps.GetSkill(1, 1);
        Assert.IsNotNull(row, "Interlude skillgrp must include skill 1 level 1");
        Assert.AreEqual(0.5d, row.CoolTime, 1e-6, "supplement cool_time from Skillgrp_Supplement.txt");
    }
}