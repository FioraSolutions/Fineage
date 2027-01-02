using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Refs #2144 — learnable skills called out in the issue must not bind particle VFX through
/// <c>Data/Effects/imported-missing/</c> once retail Interlude folder stems are known.
/// </summary>
public sealed class LearnableSkillImportedMissing2144EditModeTests
{
    static readonly int[] LearnableSkillIds =
    {
        34, 45, 58, 82, 110, 442, 443, 450, 1011, 1015, 1027, 1068,
        1126, 1127, 1216, 1388, 1391, 1395, 1403, 1418, 1419, 1429,
    };

    static readonly Dictionary<string, string> ExpectedRetailFolderByAssetKey =
        new Dictionary<string, string>
        {
            { "wh_heal_ta", "wh_heal_v1012" },
            { "su_might_ta", "su_empower_v1068" },
            { "s_u804_a_ta", "s_u804_a_v443" },
            { "it_scroll_of_escape_ca", "it_scroll_of_escape_v2013" },
            { "it_scroll_of_escape_ta", "it_scroll_of_escape_v2013" },
        };

    [Test]
    public void Effect_prefab_index_pins_issue_asset_keys_to_retail_visual_folders()
    {
        Dictionary<string, string> index = ReadEffectPrefabIndex();
        foreach (KeyValuePair<string, string> pair in ExpectedRetailFolderByAssetKey)
        {
            string path;
            Assert.IsTrue(index.TryGetValue(pair.Key, out path), "effect-prefabs missing " + pair.Key);
            StringAssert.DoesNotContain("imported-missing", path, pair.Key + " still under imported-missing");
            StringAssert.Contains(pair.Value, path, pair.Key + " folder stem");
            string prefabPath = Path.Combine(Application.dataPath, "Resources", path + ".prefab");
            Assert.IsTrue(File.Exists(prefabPath), "prefab missing on disk: " + path);
        }
    }

    [TestCaseSource(nameof(LearnableSkillCases))]
    public void Learnable_skill_resolves_ready_without_imported_missing_prefabs(int skillId)
    {
        SkillVisualCatalog catalog = LoadCatalog();
        SkillVisualResolution resolution = catalog.Resolve(skillId, 1, HasPrefab);
        Assert.AreNotEqual(SkillVisualStatus.None, resolution.Status, "skill " + skillId);
        Assert.AreNotEqual(SkillVisualStatus.Missing, resolution.Status, "skill " + skillId);

        Dictionary<string, string> index = ReadEffectPrefabIndex();
        for (int i = 0; i < resolution.Actions.Count; i++)
        {
            SkillVisualAction action = resolution.Actions[i];
            if (string.IsNullOrEmpty(action.AssetKey))
                continue;

            string path;
            if (!index.TryGetValue(action.AssetKey.ToLowerInvariant(), out path))
                continue;

            StringAssert.DoesNotContain(
                "imported-missing",
                path,
                "skill " + skillId + " action " + action.AssetKey);
        }
    }

    static IEnumerable<TestCaseData> LearnableSkillCases()
    {
        for (int i = 0; i < LearnableSkillIds.Length; i++)
        {
            int skillId = LearnableSkillIds[i];
            yield return new TestCaseData(skillId).SetName("Skill_" + skillId);
        }
    }

    static bool HasPrefab(string assetKey)
    {
        Dictionary<string, string> index = ReadEffectPrefabIndex();
        string path;
        if (!index.TryGetValue(assetKey.ToLowerInvariant(), out path))
            return false;

        return File.Exists(Path.Combine(Application.dataPath, "Resources", path + ".prefab"));
    }

    static Dictionary<string, string> ReadEffectPrefabIndex()
    {
        string file = Path.Combine(
            Application.dataPath,
            "StreamingAssets",
            "Data",
            "Meta",
            "SkillVisual",
            "effect-prefabs.txt");

        var index = new Dictionary<string, string>();
        foreach (string line in File.ReadAllLines(file))
        {
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("asset_key"))
                continue;

            string[] cols = line.Split('\t');
            if (cols.Length < 2)
                continue;

            index[cols[0].Trim().ToLowerInvariant()] = cols[1].Trim();
        }

        return index;
    }

    static SkillVisualCatalog LoadCatalog()
    {
        string root = Path.Combine(Application.dataPath, "StreamingAssets", "Data", "Meta", "SkillVisual");
        string docs = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "interlude-ref"));
        string error;
        SkillVisualCatalog catalog;
        bool ok = SkillVisualCatalog.TryParse(
            File.ReadAllText(Path.Combine(docs, "dats", "skillgrp.tsv")),
            File.ReadAllText(Path.Combine(docs, "skills", "skill-effect-placement.tsv")),
            File.ReadAllText(Path.Combine(root, "skill-visual-table.txt")),
            File.ReadAllText(Path.Combine(root, "skill-effects-h5-placement.txt")),
            out catalog,
            out error);
        Assert.IsTrue(ok, error);
        return catalog;
    }
}