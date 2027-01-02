using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #3050 baseline shrink-only guard: mob skills (skill_id &gt;= 4000, skill_visual_effect=[None], table binding unresolved).
/// </summary>
public sealed class MobSkillUnresolvedVfx3050EditModeTests
{
    const int MobUnresolvedBindingCount = 164;
    const int MobReadyBaselineCount = 104;
    const int AllowlistSkillCount = 60;
    const int AllowlistedMissingReportRowBaselineCount = 817;
    static readonly int[] UnresolvedMissingH5SkillIds = { 4144, 4159 };

    const string AllowlistPath = "docs/interlude-ref/skills/mob-unresolved-vfx-allowlist.tsv";
    const string MissingRowsBaselinePath = "docs/interlude-ref/skills/mob-unresolved-vfx-missing-rows-baseline.tsv";
    const string VisualTablePath = "StreamingAssets/Data/Meta/SkillVisual/skill-visual-table.txt";
    const string SkillgrpPath = "StreamingAssets/Data/Meta/Skillgrp_Interlude.txt";

    enum ResolveOutcome
    {
        Ready,
        Missing,
        Unresolved,
        Throws,
    }

    sealed class AllowlistRow
    {
        public int SkillId;
        public int Level;
        public string Group;
    }

    [Test]
    public void Mob_unresolved_binding_audit_counts_match_pr3044_baseline()
    {
        HashSet<int> mobUnresolved = LoadMobUnresolvedSkillIds();
        Assert.AreEqual(MobUnresolvedBindingCount, mobUnresolved.Count, "skill-visual-table unresolved mob rows");
        HashSet<int> allowlist = LoadAllowlistSkillIds();
        Assert.AreEqual(AllowlistSkillCount, allowlist.Count);
        Assert.AreEqual(MobReadyBaselineCount, mobUnresolved.Count - allowlist.Count);
    }

    [Test]
    public void Eighty_six_mob_unresolved_skills_stay_ready_at_level_one()
    {
        SkillVisualCatalog catalog = Catalog();
        HashSet<int> allowlist = LoadAllowlistSkillIds();
        var ready = new List<int>();
        foreach (int skillId in LoadMobUnresolvedSkillIds())
        {
            if (allowlist.Contains(skillId))
                continue;
            SkillVisualResolution resolution = catalog.Resolve(skillId, 1, HasPrefab);
            Assert.AreEqual(
                SkillVisualStatus.Ready,
                resolution.Status,
                "mob unresolved skill " + skillId + " must stay Ready at level 1");
            ready.Add(skillId);
        }

        Assert.AreEqual(MobReadyBaselineCount, ready.Count);
    }

    [Test]
    public void Allowlist_shrink_only_guard_level_one()
    {
        List<string> violations = EvaluateLevelOneShrinkGuard(HasPrefab);
        if (violations.Count > 0)
            Assert.Fail(string.Join("\n", violations));
    }

    [Test]
    public void Non_allowlisted_mob_unresolved_ready_at_every_skillgrp_level()
    {
        SkillVisualCatalog catalog = Catalog();
        Dictionary<int, HashSet<int>> levelsBySkill = LoadSkillgrpLevels(LoadMobUnresolvedSkillIds());
        HashSet<int> allowlist = LoadAllowlistSkillIds();
        var failures = new List<string>();
        foreach (KeyValuePair<int, HashSet<int>> pair in levelsBySkill)
        {
            int skillId = pair.Key;
            if (allowlist.Contains(skillId))
                continue;
            foreach (int level in pair.Value)
            {
                if (TryResolveOutcome(catalog, skillId, level, HasPrefab) != ResolveOutcome.Ready)
                    failures.Add("skill=" + skillId + " level=" + level + " expected Ready");
            }
        }

        if (failures.Count > 0)
            Assert.Fail(string.Join("\n", failures.Take(40)) +
                        (failures.Count > 40 ? "\n... +" + (failures.Count - 40) + " more" : ""));
    }

    [Test]
    public void Allowlisted_skills_missing_report_rows_match_shrink_only_baseline()
    {
        HashSet<int> allowlist = LoadAllowlistSkillIds();
        List<string> expected = LoadMissingRowBaseline();
        var actual = new List<string>();
        string reportPath = DocsPath("docs/interlude-ref/skills/skill-visual-missing-assets.tsv");
        bool pastHeader = false;
        foreach (string line in File.ReadAllLines(reportPath))
        {
            if (line.StartsWith("skill_id\t", StringComparison.Ordinal))
            {
                pastHeader = true;
                continue;
            }

            if (!pastHeader || string.IsNullOrWhiteSpace(line) || line.StartsWith("#", StringComparison.Ordinal))
                continue;
            string[] cols = line.Split('\t');
            if (cols.Length < 5 || !int.TryParse(cols[0], out int skillId))
                continue;
            if (!allowlist.Contains(skillId))
                continue;
            actual.Add(cols[0] + "\t" + cols[1] + "\t" + cols[4]);
        }

        actual.Sort(StringComparer.Ordinal);
        expected.Sort(StringComparer.Ordinal);
        Assert.AreEqual(AllowlistedMissingReportRowBaselineCount, expected.Count,
            "frozen mob-unresolved-vfx-missing-rows-baseline.tsv row count");
        CollectionAssert.AreEqual(expected, actual, "skill-visual-missing-assets mob allowlist drift (shrink-only)");
    }

    [Test]
    public void Skills_4144_and_4159_resolve_unresolved_without_throw()
    {
        SkillVisualCatalog catalog = Catalog();
        foreach (int skillId in UnresolvedMissingH5SkillIds)
        {
            SkillVisualResolution resolution = catalog.Resolve(skillId, 1, HasPrefab);
            Assert.AreEqual(SkillVisualStatus.Unresolved, resolution.Status, "skill " + skillId);
            StringAssert.Contains(SkillVisualCatalog.H5PlacementPath, string.Join(";", resolution.MissingAssets));
        }
    }

    [Test]
    public void Shrink_guard_negative_detects_hidden_prefab_on_ready_skill()
    {
        SkillVisualCatalog catalog = Catalog();
        HashSet<int> allowlist = LoadAllowlistSkillIds();
        int probeSkill = -1;
        string denyKey = null;
        foreach (int skillId in LoadMobUnresolvedSkillIds())
        {
            if (allowlist.Contains(skillId))
                continue;
            SkillVisualResolution resolution = catalog.Resolve(skillId, 1, HasPrefab);
            if (resolution.Status != SkillVisualStatus.Ready || resolution.Actions.Count == 0)
                continue;
            probeSkill = skillId;
            denyKey = resolution.Actions[0].AssetKey;
            break;
        }

        Assert.Greater(probeSkill, 0, "precondition: found a Ready mob-unresolved skill with at least one action");
        Assert.IsFalse(string.IsNullOrEmpty(denyKey));

        List<string> violations = EvaluateLevelOneShrinkGuard(key =>
            !string.Equals(key, denyKey, StringComparison.OrdinalIgnoreCase) && HasPrefab(key));
        Assert.IsTrue(
            violations.Exists(v => v.Contains("skill=" + probeSkill) || v.Contains("new failure")),
            "denying one Ready skill asset must trip the shrink guard:\n" + string.Join("\n", violations));
    }

    internal static List<string> EvaluateLevelOneShrinkGuard(Func<string, bool> hasAsset)
    {
        SkillVisualCatalog catalog = Catalog();
        HashSet<int> mobUnresolved = LoadMobUnresolvedSkillIds();
        Dictionary<int, AllowlistRow> allowlist = LoadAllowlistBySkillId();
        var violations = new List<string>();

        foreach (int skillId in mobUnresolved)
        {
            bool listed = allowlist.ContainsKey(skillId);
            ResolveOutcome outcome;
            try
            {
                outcome = TryResolveOutcome(catalog, skillId, 1, hasAsset);
            }
            catch (InvalidOperationException e)
            {
                outcome = ResolveOutcome.Throws;
                if (!listed)
                    violations.Add("new throw skill=" + skillId + " (" + e.Message + ")");
                else
                    violations.Add("allowlisted skill=" + skillId + " Resolve throws: " + e.Message);
                continue;
            }

            if (!listed)
            {
                if (outcome != ResolveOutcome.Ready)
                    violations.Add("new failure skill=" + skillId + " outcome=" + outcome + " (not on allowlist)");
                continue;
            }

            if (outcome == ResolveOutcome.Ready)
            {
                violations.Add(
                    "allowlisted skill=" + skillId +
                    " is now Ready at level 1; remove it from mob-unresolved-vfx-allowlist.tsv first");
            }
            else if (outcome == ResolveOutcome.Throws)
            {
                violations.Add("allowlisted skill=" + skillId + " Resolve throws (must not abort casts)");
            }
            else if (outcome == ResolveOutcome.Unresolved && allowlist[skillId].Group != "F")
            {
                violations.Add(
                    "allowlisted skill=" + skillId + " is Unresolved but allowlist group is " +
                    allowlist[skillId].Group + " (expected Missing or Ready per group)");
            }
            else if (outcome == ResolveOutcome.Missing && allowlist[skillId].Group == "F")
            {
                violations.Add("allowlisted group-F skill=" + skillId + " is Missing instead of Unresolved");
            }
        }

        return violations;
    }

    static ResolveOutcome TryResolveOutcome(SkillVisualCatalog catalog, int skillId, int level, Func<string, bool> hasAsset)
    {
        SkillVisualResolution resolution = catalog.Resolve(skillId, level, hasAsset);
        if (resolution.Status == SkillVisualStatus.Ready)
            return ResolveOutcome.Ready;
        if (resolution.Status == SkillVisualStatus.Missing)
            return ResolveOutcome.Missing;
        if (resolution.Status == SkillVisualStatus.Unresolved)
            return ResolveOutcome.Unresolved;
        return ResolveOutcome.Missing;
    }

    static SkillVisualCatalog Catalog()
    {
        return SkillVisualRuntime.Catalog();
    }

    internal static bool HasPrefab(string assetKey)
    {
        BaseEffect prefab;
        string path;
        return SkillVisualRuntime.TryLoadPrefab(assetKey, out prefab, out path);
    }

    static string DocsPath(string relative)
    {
        return Path.GetFullPath(Path.Combine(Application.dataPath, "..", relative.Replace('/', Path.DirectorySeparatorChar)));
    }

    static string DataPath(string relative)
    {
        return Path.Combine(Application.dataPath, relative.Replace('/', Path.DirectorySeparatorChar));
    }

    static HashSet<int> LoadMobUnresolvedSkillIds()
    {
        var set = new HashSet<int>();
        foreach (string line in File.ReadAllLines(DataPath(VisualTablePath)))
        {
            if (line.StartsWith("skill_id\t", StringComparison.Ordinal))
                continue;
            string[] cols = line.Split('\t');
            int id;
            if (cols.Length > 1 && int.TryParse(cols[0], out id) && cols[1] == "unresolved" && id >= 4000)
                set.Add(id);
        }

        return set;
    }

    static Dictionary<int, AllowlistRow> LoadAllowlistBySkillId()
    {
        var map = new Dictionary<int, AllowlistRow>();
        foreach (string line in File.ReadAllLines(DocsPath(AllowlistPath)))
        {
            if (line.StartsWith("#", StringComparison.Ordinal) || line.StartsWith("skill_id\t", StringComparison.Ordinal))
                continue;
            string[] cols = line.Split('\t');
            if (cols.Length < 4 || !int.TryParse(cols[0], out int skillId))
                continue;
            int level = 1;
            if (cols.Length > 1)
                int.TryParse(cols[1], out level);
            map[skillId] = new AllowlistRow { SkillId = skillId, Level = level, Group = cols[3] };
        }

        return map;
    }

    static HashSet<int> LoadAllowlistSkillIds()
    {
        return new HashSet<int>(LoadAllowlistBySkillId().Keys);
    }

    static List<string> LoadMissingRowBaseline()
    {
        var rows = new List<string>();
        foreach (string line in File.ReadAllLines(DocsPath(MissingRowsBaselinePath)))
        {
            if (line.StartsWith("#", StringComparison.Ordinal) || line.StartsWith("skill_id\t", StringComparison.Ordinal))
                continue;
            if (!string.IsNullOrWhiteSpace(line))
                rows.Add(line.TrimEnd('\r'));
        }

        return rows;
    }

    static Dictionary<int, HashSet<int>> LoadSkillgrpLevels(HashSet<int> skillIds)
    {
        var levels = new Dictionary<int, HashSet<int>>();
        var rx = new Regex(@"skill_id=(\d+).*skill_level=(\d+)", RegexOptions.Compiled);
        foreach (string line in File.ReadAllLines(DataPath(SkillgrpPath)))
        {
            if (!line.StartsWith("skill_begin", StringComparison.Ordinal))
                continue;
            Match m = rx.Match(line);
            if (!m.Success)
                continue;
            int skillId = int.Parse(m.Groups[1].Value);
            if (!skillIds.Contains(skillId))
                continue;
            int level = int.Parse(m.Groups[2].Value);
            if (!levels.TryGetValue(skillId, out HashSet<int> set))
            {
                set = new HashSet<int>();
                levels[skillId] = set;
            }

            set.Add(level);
        }

        return levels;
    }
}