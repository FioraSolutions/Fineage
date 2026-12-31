using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #3027 step 2: Interlude npcgrp.dat ids and mesh parity in Npcgrp_Classic.txt (C6 authority).
/// </summary>
public sealed class NpcgrpInterludeCoverage3027EditModeTests
{
    const string InterludeNpcgrpTsv = "docs/interlude-ref/dats/npcgrp.tsv";
    const string ClassicNpcgrp = "Assets/StreamingAssets/Data/Meta/Npcgrp_Classic.txt";
    const string PendingNpcgrp = "Assets/StreamingAssets/Data/Meta/Npcgrp_Interlude_pending_import.txt";

    static readonly (int NpcId, string ClassicClass, string InterludeClass)[] KnownClassNameDeltas =
    {
        (20078, "LineageMonster.sylph", "LineageMonster.sylph_100_bi"),
        (20494, "LineageMonster.dire_wolf_50_bi", "LineageMonster.dire_wolf"),
        (20761, "LineageMonster.bloody_queen_50_bi", "LineageMonster.bloody_queen"),
        (21636, "LineageMonster.vale_master_10_bi", "LineageMonster.vale_master"),
        (25004, "LineageMonster.orc_champion", "LineageMonster.orc_champion_50_bi"),
        (29022, "LineageMonster.zaken_night", "LineageMonster.zaken"),
    };

    [Test]
    public void Every_interlude_npcgrp_id_in_Classic_or_pending_staging_file()
    {
        var interlude = LoadInterludeNpcgrp();
        var classic = LoadClassicNpcgrpFromAsset(ClassicNpcgrp);
        var pending = LoadClassicNpcgrpFromAsset(PendingNpcgrp);
        var union = new HashSet<int>(classic.Keys);
        union.UnionWith(pending.Keys);
        var missing = interlude.Keys.Where(id => !union.Contains(id)).OrderBy(id => id).ToList();
        if (missing.Count > 0)
            Assert.Fail(
                "Interlude npcgrp ids missing from Classic ∪ pending; count="
                + missing.Count
                + " first: "
                + string.Join(", ", missing.Take(10)));
        Assert.Greater(interlude.Count, 6000);
        Assert.AreEqual(259, pending.Count, "pending rows blocked on LineageMonsters3 / LineageNPCs2 import");
    }

    [Test]
    public void Classic_mesh_name_matches_Interlude_npcgrp_for_every_shared_id()
    {
        var interlude = LoadInterludeNpcgrp();
        var classic = LoadClassicNpcgrpFromAsset(ClassicNpcgrp);
        var meshDiffs = new List<string>();
        foreach (var kv in interlude)
        {
            if (!classic.TryGetValue(kv.Key, out var row))
                continue;
            if (!string.Equals(row.Mesh, kv.Value.Mesh, StringComparison.Ordinal))
                meshDiffs.Add(kv.Key + ": classic=" + row.Mesh + " interlude=" + kv.Value.Mesh);
        }
        if (meshDiffs.Count > 0)
            Assert.Fail("mesh_name drift vs Interlude npcgrp:\n" + string.Join("\n", meshDiffs.Take(30)));
    }

    [Test]
    public void Known_class_name_collisions_match_audit_list_and_same_mesh()
    {
        var interlude = LoadInterludeNpcgrp();
        var classic = LoadClassicNpcgrpFromAsset(ClassicNpcgrp);
        var known = new HashSet<int>(KnownClassNameDeltas.Select(r => r.NpcId));
        var unexpectedClass = new List<string>();

        foreach (var kv in classic)
        {
            if (!interlude.TryGetValue(kv.Key, out var iRow))
                continue;
            if (kv.Value.ClassName == iRow.ClassName)
                continue;
            if (known.Contains(kv.Key))
                continue;
            string detail = kv.Key + ": classic=" + kv.Value.ClassName + " interlude=" + iRow.ClassName;
            if (kv.Value.Mesh != iRow.Mesh)
                detail += " (mesh also differs: " + kv.Value.Mesh + " vs " + iRow.Mesh + ")";
            unexpectedClass.Add(detail);
        }

        foreach (var row in KnownClassNameDeltas)
        {
            Assert.IsTrue(classic.TryGetValue(row.NpcId, out var c), "npc " + row.NpcId);
            Assert.IsTrue(interlude.TryGetValue(row.NpcId, out var i), "npc " + row.NpcId);
            Assert.AreEqual(row.ClassicClass, c.ClassName);
            Assert.AreEqual(row.InterludeClass, i.ClassName);
            Assert.AreEqual(i.Mesh, c.Mesh, "class-only collision must keep same mesh");
        }

        Assert.AreEqual(KnownClassNameDeltas.Length, known.Count);
        if (unexpectedClass.Count > 0)
            Assert.Fail(
                "Unexpected class_name drift vs Interlude npcgrp (not in KnownClassNameDeltas):\n"
                + string.Join("\n", unexpectedClass));
    }

    struct NpcgrpRow
    {
        public string ClassName;
        public string Mesh;
    }

    static Dictionary<int, NpcgrpRow> LoadInterludeNpcgrp()
    {
        string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", InterludeNpcgrpTsv));
        if (!File.Exists(path))
            Assert.Ignore("Interlude reference missing: " + path);
        var rows = new Dictionary<int, NpcgrpRow>();
        string[] lines = File.ReadAllLines(path);
        for (int i = 1; i < lines.Length; i++)
        {
            string line = lines[i];
            if (string.IsNullOrWhiteSpace(line))
                continue;
            string[] cols = line.Split('\t');
            if (cols.Length < 3 || !int.TryParse(cols[0], out int npcId))
                continue;
            string mesh = string.IsNullOrEmpty(cols[2]) ? "None" : cols[2];
            rows[npcId] = new NpcgrpRow { ClassName = cols[1], Mesh = mesh };
        }
        return rows;
    }

    static Dictionary<int, NpcgrpRow> LoadClassicNpcgrpFromAsset(string assetsRelative)
    {
        var rows = new Dictionary<int, NpcgrpRow>();
        string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetsRelative));
        if (!File.Exists(path))
            Assert.Fail("Missing npcgrp table: " + path);
        var idRe = new Regex(@"\tnpc_id=(\d+)", RegexOptions.Compiled);
        var clsRe = new Regex(@"\tclass_name=\[(.*?)\]", RegexOptions.Compiled);
        var meshRe = new Regex(@"\tmesh_name=\[(.*?)\]", RegexOptions.Compiled);
        foreach (string line in File.ReadAllLines(path))
        {
            Match idM = idRe.Match(line);
            if (!idM.Success)
                continue;
            int npcId = int.Parse(idM.Groups[1].Value);
            rows[npcId] = new NpcgrpRow
            {
                ClassName = clsRe.Match(line).Groups[1].Value,
                Mesh = meshRe.Match(line).Groups[1].Value,
            };
        }
        return rows;
    }
}