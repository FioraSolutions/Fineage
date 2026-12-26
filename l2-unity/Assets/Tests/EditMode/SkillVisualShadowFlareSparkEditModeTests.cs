using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2867: Shadow Spark 1266 and Shadow Flare 1267 (and the item skills 3171/3178/3185) are unresolved table rows that
/// name the H5 class l2_1159_skill (Curse Death Link) whose s_u226_* effects do not exist in Interlude. When the H5
/// result has missing effect assets, the catalog reuses the referenced skill's Interlude skill.usk visual.
/// </summary>
public sealed class SkillVisualShadowFlareSparkEditModeTests
{
    static readonly int[] ChangedSkillIds = { 1266, 1267, 3171, 3178, 3185 };

    static bool Present(string assetKey)
    {
        return true;
    }

    static string Streaming(string file)
    {
        return File.ReadAllText(Path.Combine(Application.dataPath, "StreamingAssets", "Data", "Meta", "SkillVisual", file));
    }

    static string Docs(string relative)
    {
        return File.ReadAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "interlude-ref", relative)));
    }

    static SkillVisualCatalog Load(string table)
    {
        string error;
        SkillVisualCatalog catalog;
        bool ok = SkillVisualCatalog.TryParse(
            Docs("dats/skillgrp.tsv"),
            Docs("skills/skill-effect-placement.tsv"),
            table,
            Streaming("skill-effects-h5-placement.txt"),
            out catalog,
            out error);
        Assert.IsTrue(ok, error);
        return catalog;
    }

    static SkillVisualCatalog Load()
    {
        return Load(Streaming("skill-visual-table.txt"));
    }

    static Func<string, bool> PrefabScan()
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string root = Path.Combine(Application.dataPath, "Resources", "Data", "Effects");
        foreach (string file in Directory.GetFiles(root, "*.prefab", SearchOption.AllDirectories))
            names.Add(Path.GetFileNameWithoutExtension(file));
        return key => key != null && names.Contains(key);
    }

    static Dictionary<int, List<int>> SkillgrpLevels()
    {
        var levels = new Dictionary<int, List<int>>();
        foreach (string line in Docs("dats/skillgrp.tsv").Split('\n'))
        {
            string[] cols = line.TrimEnd('\r').Split('\t');
            int id, level;
            if (cols.Length < 2 || !int.TryParse(cols[0], out id) || !int.TryParse(cols[1], out level))
                continue;
            List<int> list;
            if (!levels.TryGetValue(id, out list))
            {
                list = new List<int>();
                levels[id] = list;
            }

            if (!list.Contains(level))
                list.Add(level);
        }

        return levels;
    }

    static string Describe(SkillVisualResolution r)
    {
        var parts = new List<string>();
        for (int i = 0; i < r.Actions.Count; i++)
            parts.Add(r.Actions[i].Phase + ":" + r.Actions[i].AssetKey + (r.Actions[i].AssetPresent ? "" : "(missing)"));
        return r.Status + " " + r.SourceWithProvenance + " " + r.VisualKey + " [" + string.Join(";", parts) + "] missing=[" +
               string.Join(";", r.MissingAssets) + "]";
    }

    static void AssertSameAsCurseDeathLink(SkillVisualCatalog catalog, Func<string, bool> hasAsset, int skillId, int level)
    {
        SkillVisualResolution cdl = catalog.Resolve(1159, 1, hasAsset);
        SkillVisualResolution r = catalog.Resolve(skillId, level, hasAsset);
        string at = "skill " + skillId + " level " + level + ": " + Describe(r);
        Assert.AreEqual(SkillVisualStatus.Ready, r.Status, at);
        Assert.AreEqual(SkillVisualCatalog.SourceUsk, r.Source, at);
        Assert.AreEqual(1159, r.ReferencedSkillId, at);
        Assert.AreEqual("skill.usk (ref 1159)", r.SourceWithProvenance, at);
        Assert.AreEqual(cdl.VisualKey, r.VisualKey, at);
        Assert.AreEqual("skill.bl.1159", r.VisualKey, at);
        Assert.AreEqual(0, r.MissingAssets.Count, at);
        Assert.AreEqual(cdl.FlyingTime, r.FlyingTime, at);
        Assert.AreEqual(cdl.Actions.Count, r.Actions.Count, at);
        var keys = new List<string>();
        for (int i = 0; i < r.Actions.Count; i++)
        {
            SkillVisualAction a = r.Actions[i];
            SkillVisualAction b = cdl.Actions[i];
            keys.Add(a.AssetKey);
            Assert.IsTrue(a.AssetPresent, at + " " + a.AssetKey);
            Assert.IsFalse(a.AssetKey.StartsWith("s_u226_", StringComparison.OrdinalIgnoreCase), at);
            Assert.AreEqual(b.Phase, a.Phase, at);
            Assert.AreEqual(b.AssetKey, a.AssetKey, at);
            Assert.AreEqual(b.Kind, a.Kind, at);
            Assert.AreEqual(b.Timing, a.Timing, at);
            Assert.AreEqual(b.AttachOn, a.AttachOn, at);
            Assert.AreEqual(b.Attachment, a.Attachment, at);
            Assert.AreEqual(b.OnTarget, a.OnTarget, at);
            Assert.AreEqual(b.RelativeToCylinder, a.RelativeToCylinder, at);
            Assert.AreEqual(b.OffsetX, a.OffsetX, at);
            Assert.AreEqual(b.OffsetY, a.OffsetY, at);
            Assert.AreEqual(b.OffsetZ, a.OffsetZ, at);
            Assert.AreEqual(b.Speed, a.Speed, at);
        }

        CollectionAssert.AreEqual(new[] { "bl_berserker_spirit_ca", "el_flame_strike_fl", "el_flame_strike_ta" }, keys, at);
    }

    [Test]
    public void Shadow_spark_1266_level_3_and_shadow_flare_1267_level_14_use_curse_death_link_interlude_visual()
    {
        SkillVisualCatalog catalog = Load();
        Func<string, bool> hasAsset = PrefabScan();
        AssertSameAsCurseDeathLink(catalog, hasAsset, 1266, 3);
        AssertSameAsCurseDeathLink(catalog, hasAsset, 1267, 14);
    }

    [Test]
    public void Every_level_of_the_changed_skills_uses_curse_death_link_interlude_visual()
    {
        SkillVisualCatalog catalog = Load();
        Func<string, bool> hasAsset = PrefabScan();
        Dictionary<int, List<int>> levels = SkillgrpLevels();
        foreach (int skillId in ChangedSkillIds)
        {
            Assert.IsTrue(levels.ContainsKey(skillId), "skillgrp has " + skillId);
            foreach (int level in levels[skillId])
                AssertSameAsCurseDeathLink(catalog, hasAsset, skillId, level);
            Assert.AreEqual(SkillVisualStatus.Ready, catalog.Rollup(skillId, hasAsset, null), "rollup " + skillId);
        }
    }

    [Test]
    public void Unresolved_skill_whose_h5_assets_all_exist_keeps_the_h5_placement_result()
    {
        SkillVisualCatalog catalog = Load();
        // Present reports every asset as imported, so no unresolved H5 row has a missing effect asset.
        var fromReference = new List<int>();
        int checkedRows = 0;
        foreach (string line in Streaming("skill-visual-table.txt").Split('\n'))
        {
            string[] cols = line.TrimEnd('\r').Split('\t');
            int id;
            if (cols.Length < 2 || cols[1] != "unresolved" || !int.TryParse(cols[0], out id))
                continue;
            SkillVisualResolution r;
            try
            {
                r = catalog.Resolve(id, 1, Present);
            }
            catch (InvalidOperationException)
            {
                continue;
            }

            if (r.ReferencedSkillId > 0)
                fromReference.Add(id);
            if (r.Source == SkillVisualCatalog.SourceH5Placement)
                checkedRows++;
        }

        CollectionAssert.IsEmpty(fromReference, "fallback must not run when every H5 effect asset exists");
        Assert.Greater(checkedRows, 0);

        foreach (int skillId in ChangedSkillIds)
        {
            SkillVisualResolution r = catalog.Resolve(skillId, 1, Present);
            Assert.AreEqual(SkillVisualCatalog.SourceH5Placement, r.Source, "skill " + skillId);
            Assert.AreEqual(0, r.ReferencedSkillId, "skill " + skillId);
            Assert.AreEqual("l2_1159_skill", r.VisualKey, "skill " + skillId);
        }

        // Real prefab scan: unresolved rows whose H5 effects are all imported keep the H5 placement.
        Func<string, bool> scan = PrefabScan();
        foreach (int skillId in new[] { 7, 35, 54 })
        {
            SkillVisualResolution r = catalog.Resolve(skillId, 1, scan);
            Assert.AreEqual(SkillVisualStatus.Ready, r.Status, "skill " + skillId);
            Assert.AreEqual(SkillVisualCatalog.SourceH5Placement, r.Source, "skill " + skillId);
            Assert.AreEqual(0, r.ReferencedSkillId, "skill " + skillId);
        }
    }

    [Test]
    public void Conflicting_reference_ids_leave_the_h5_result_unchanged()
    {
        Func<string, bool> scan = PrefabScan();
        SkillVisualCatalog baseline = Load();
        string table = Streaming("skill-visual-table.txt");
        string original = "1266\tunresolved\t\ts_u226_pr;s_u226_ca;s_u226_fl;s_u226_ta\tSkillgrp.dat:desc=1159->LineageSkillEffect.u:l2_1159_skill";
        Assert.AreEqual(1, CountOccurrences(table, original), "precondition: 1266 row");
        string conflicting = table.Replace(original,
            "1266\tunresolved\t\ts_u226_pr;s_u226_ca;s_u226_fl;s_u226_ta\tSkillgrp.dat:desc=1234->LineageSkillEffect.u:l2_1159_skill");
        SkillVisualCatalog catalog = Load(conflicting);

        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("skill=1266 .*desc=<id> and l2_<id>_skill; Interlude skill.usk fallback not used"));
        SkillVisualResolution r = catalog.Resolve(1266, 1, scan);
        Assert.AreEqual(SkillVisualCatalog.SourceH5Placement, r.Source, Describe(r));
        Assert.AreEqual(0, r.ReferencedSkillId, Describe(r));
        Assert.AreEqual(SkillVisualStatus.Missing, r.Status, Describe(r));
        Assert.AreEqual("l2_1159_skill", r.VisualKey, Describe(r));

        // Other rows are untouched by the conflict.
        SkillVisualResolution other = catalog.Resolve(1267, 1, scan);
        Assert.AreEqual(1159, other.ReferencedSkillId, Describe(other));
        Assert.AreEqual(1159, baseline.Resolve(1267, 1, scan).ReferencedSkillId);
    }

    static int CountOccurrences(string text, string needle)
    {
        int count = 0;
        int index = 0;
        while ((index = text.IndexOf(needle, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += needle.Length;
        }

        return count;
    }

    [Test]
    public void Exactly_the_pinned_skill_ids_change_to_a_referenced_interlude_visual()
    {
        SkillVisualCatalog catalog = Load();
        Func<string, bool> scan = PrefabScan();
        Dictionary<int, List<int>> levels = SkillgrpLevels();
        var changed = new SortedSet<int>();
        var ids = new List<int>(catalog.SkillIds);
        ids.Sort();
        foreach (int skillId in ids)
        {
            var lv = new List<int>();
            if (levels.ContainsKey(skillId))
                lv.AddRange(levels[skillId]);
            else
                lv.Add(0);
            foreach (int level in lv)
            {
                SkillVisualResolution r;
                try
                {
                    r = catalog.Resolve(skillId, level, scan);
                }
                catch (InvalidOperationException)
                {
                    continue;
                }

                if (r.ReferencedSkillId > 0)
                    changed.Add(skillId);
            }
        }

        CollectionAssert.AreEqual(ChangedSkillIds, new List<int>(changed), "skills resolved through an H5 reference: " + string.Join(",", changed));
    }
}

