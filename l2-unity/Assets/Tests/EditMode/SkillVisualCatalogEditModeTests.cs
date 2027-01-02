using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

public sealed class SkillVisualCatalogEditModeTests
{
    const int CatalogSkillCount = 2630;
    const int UniqueEffectCount = 1032;
    const int NoUniqueEffectCount = 1208;
    // #2311: of the 390 unresolved skills, 388 now resolve from the H5 LineageSkillEffect.u placement (Ready, or Missing
    // when an effect prefab is not imported or the emitter has no EffectClass); 4144 and 4159 name H5 classes that do not
    // exist in LineageSkillEffect.u and throw.
    const int UnresolvedCount = 0;
    const int UnresolvedBeforeH5PlacementCount = 390;
    const int H5PlacementResolvedCount = 388;

    [Test]
    public void Catalog_partitions_1032_with_assets_1208_none_and_390_unresolved()
    {
        string docs = DocsRoot();
        string effectsRoot = Path.Combine(Application.dataPath, "Resources", "Data", "Effects");
        string reportPath = Path.Combine(docs, "skills", "skill-visual-missing-assets.tsv");
        string nonePath = Path.Combine(docs, "skills", "skills-without-unique-effect.tsv");

        SkillVisualCatalog catalog = LoadCatalog(docs);
        Assert.AreEqual(CatalogSkillCount, catalog.SkillCount);

        Dictionary<string, List<string>> prefabs = ScanPrefabs(effectsRoot);
        Func<string, bool> hasAsset = key => prefabs.ContainsKey(key);

        var missing = new List<string>();
        var noneIds = new HashSet<int>();
        var unresolvedIds = new HashSet<int>();
        int ready = 0;
        int missingIds = 0;
        var noPlacementIds = new HashSet<int>();
        var unresolvedRowReachedStep3 = new HashSet<int>();
        foreach (int skillId in catalog.SkillIds)
        {
            SkillVisualStatus status;
            try
            {
                status = catalog.Rollup(skillId, hasAsset, missing);
            }
            catch (InvalidOperationException e)
            {
                // #2311: an unresolved row whose H5 class has no emitter placement throws, naming the skill and the dump.
                StringAssert.Contains("skill=" + skillId, e.Message);
                StringAssert.Contains(SkillVisualCatalog.H5PlacementPath, e.Message);
                noPlacementIds.Add(skillId);
                continue;
            }

            if (status == SkillVisualStatus.None)
                noneIds.Add(skillId);
            else if (status == SkillVisualStatus.Unresolved)
                unresolvedIds.Add(skillId);
            else if (status == SkillVisualStatus.Ready)
                ready++;
            else
                missingIds++;
        }

        Assert.AreEqual(NoUniqueEffectCount, noneIds.Count, "skills with no unique effect");
        Assert.AreEqual(UnresolvedCount, unresolvedIds.Count, "skills whose step 3 table row is unresolved");
        CollectionAssert.AreEquivalent(new[] { 4144, 4159 }, noPlacementIds, "unresolved rows without H5 placement throw");
        Assert.AreEqual(UniqueEffectCount + H5PlacementResolvedCount, ready + missingIds, "desc path, skill.usk or H5 placement");
        Assert.AreEqual(CatalogSkillCount, noneIds.Count + unresolvedIds.Count + ready + missingIds + noPlacementIds.Count);

        var tableBinding = new Dictionary<int, string>();
        foreach (string line in File.ReadAllLines(Path.Combine(Application.dataPath, "StreamingAssets", "Data", "Meta", "SkillVisual", "skill-visual-table.txt")))
        {
            string[] cols = line.Split('\t');
            int id;
            if (cols.Length > 1 && int.TryParse(cols[0], out id))
                tableBinding[id] = cols[1];
        }
        foreach (int skillId in catalog.SkillIds)
        {
            if (!tableBinding.ContainsKey(skillId) || tableBinding[skillId] != "unresolved")
                continue;
            SkillVisualResolution step3 = noPlacementIds.Contains(skillId) ? null : catalog.Resolve(skillId, 1, hasAsset);
            // #2867: an unresolved row whose H5 effects are missing may reuse the referenced skill's Interlude skill.usk visual.
            if (noPlacementIds.Contains(skillId) || step3.Source == SkillVisualCatalog.SourceH5Placement || step3.ReferencedSkillId > 0)
                unresolvedRowReachedStep3.Add(skillId);
        }
        foreach (int skillId in unresolvedIds)
            Assert.AreEqual("unresolved", tableBinding[skillId], "unresolved skill " + skillId + " is an unresolved table row");
        foreach (int skillId in noneIds)
            Assert.AreNotEqual("unresolved", tableBinding.ContainsKey(skillId) ? tableBinding[skillId] : "none", "none skill " + skillId + " is not an unresolved table row");

        HashSet<int> listedNone = ReadSkillIds(nonePath);
        var derivedNone = new HashSet<int>(noneIds);
        derivedNone.UnionWith(unresolvedIds);
        // #2311: skills that were unresolved before now resolve from H5 placement (or throw without placement); the list
        // still names every skill whose step 3 table row is unresolved.
        foreach (int skillId in unresolvedRowReachedStep3)
            derivedNone.Add(skillId);
        Assert.AreEqual(NoUniqueEffectCount + UnresolvedBeforeH5PlacementCount, listedNone.Count);
        Assert.IsTrue(derivedNone.SetEquals(listedNone), "derived none + unresolved set must match skills-without-unique-effect.tsv");

        missing.Sort(StringComparer.Ordinal);
        List<string> report = ReadReportRows(reportPath);
        report.Sort(StringComparer.Ordinal);
        CollectionAssert.AreEqual(missing, report, "missing-asset report drifted from the catalog");

        var reportedIds = new HashSet<int>();
        for (int i = 0; i < report.Count; i++)
        {
            string idText = report[i].Split('\t')[0];
            reportedIds.Add(int.Parse(idText));
        }

        Assert.AreEqual(missingIds, reportedIds.Count, "every missing skill id is in the report");
        foreach (int skillId in catalog.SkillIds)
        {
            SkillVisualStatus status;
            try
            {
                status = catalog.Rollup(skillId, hasAsset, null);
            }
            catch (InvalidOperationException)
            {
                Assert.IsTrue(noPlacementIds.Contains(skillId), "unexpected throw for skill " + skillId);
                Assert.IsFalse(reportedIds.Contains(skillId), "skill without H5 placement " + skillId + " is not a missing-asset row");
                continue;
            }

            if (status == SkillVisualStatus.Missing)
                Assert.IsTrue(reportedIds.Contains(skillId), "missing skill " + skillId);
            else
                Assert.IsFalse(reportedIds.Contains(skillId), "skill " + skillId + " is " + status);
        }
    }

    [Test]
    public void Wind_strike_1177_uses_usk_flight_and_hit_phases()
    {
        SkillVisualCatalog catalog = LoadCatalog(DocsRoot());
        SkillVisualResolution wind = catalog.Resolve(1177, 1, Present);
        Assert.AreEqual(SkillVisualStatus.Ready, wind.Status);
        Assert.AreEqual(SkillVisualCatalog.SourceUsk, wind.Source);
        Assert.AreEqual("skill.el.1177", wind.VisualKey);
        Assert.AreEqual(0.4f, wind.FlyingTime, 0.0001f);
        Assert.AreEqual(4, wind.Actions.Count);
        Assert.AreEqual("casting", wind.Actions[0].Phase);
        Assert.AreEqual("el_wind_strike_ca", wind.Actions[0].AssetKey);
        Assert.AreEqual(EffectAttachmentPoint.CasterTrail, wind.Actions[0].Attachment);
        Assert.AreEqual(SkillVisualPartKind.Projectile, wind.Actions[2].Kind);
        Assert.AreEqual("el_wind_strike_fl", wind.Actions[2].AssetKey);
        Assert.AreEqual(CompositePartSpawnTiming.OnAnimationShoot, wind.Actions[2].Timing);
        Assert.AreEqual(SkillVisualPartKind.Impact, wind.Actions[3].Kind);
        Assert.AreEqual(CompositePartSpawnTiming.OnHitCollider, wind.Actions[3].Timing);
        Assert.AreEqual(EffectAttachmentPoint.WorldHitPoint, wind.Actions[3].Attachment);
        Assert.AreEqual(0f, wind.Actions[0].OffsetX);
        Assert.AreEqual(0f, wind.Actions[0].OffsetY);
        Assert.AreEqual(-1f, wind.Actions[0].OffsetZ);
        Assert.IsTrue(wind.Actions[0].RelativeToCylinder);
        Assert.AreEqual(0.25f, wind.Actions[0].DrawScale, 0.0001f);
        Assert.IsFalse(wind.Actions[0].UseCharacterRotation);
        Assert.AreEqual(1f, wind.Actions[1].OffsetX);
        Assert.AreEqual(0.1f, wind.Actions[1].DrawScale, 0.0001f);
        Assert.IsTrue(wind.Actions[1].UseCharacterRotation);
        Assert.AreEqual(32892f, wind.Actions[1].RotationYaw, 0.0001f);
        Assert.AreEqual(1000f, wind.Actions[2].Speed, 0.0001f);
        Assert.AreEqual(3000f, wind.Actions[2].AccSpeed, 0.0001f);
        Assert.AreEqual(0.05f, wind.Actions[2].DrawScale, 0.0001f);
        Assert.IsTrue(wind.Actions[3].OnTarget);
        Assert.AreEqual(0.1f, wind.Actions[3].DrawScale, 0.0001f);

        SkillVisualResolution vortex = catalog.Resolve(1341, 1, Present);
        Assert.AreEqual(SkillVisualStatus.Ready, vortex.Status);
        Assert.AreEqual(SkillVisualCatalog.SourceDesc, vortex.Source);
        Assert.AreEqual("skill.sp.1201", vortex.VisualKey);
        Assert.AreEqual(0f, vortex.FlyingTime, 0.0001f);
        Assert.AreEqual(2, vortex.Actions.Count);
        Assert.AreEqual("casting", vortex.Actions[0].Phase);
        Assert.AreEqual("sp_agility_ca", vortex.Actions[0].AssetKey);
        Assert.AreEqual(0f, vortex.Actions[0].OffsetX);
        Assert.AreEqual(0f, vortex.Actions[0].OffsetY);
        Assert.AreEqual(-1f, vortex.Actions[0].OffsetZ);
        Assert.IsTrue(vortex.Actions[0].RelativeToCylinder);
        Assert.AreEqual("sp_dryad_root_ta", vortex.Actions[1].AssetKey);
        Assert.IsTrue(vortex.Actions[1].OnTarget);

        SkillVisualResolution prominence = catalog.Resolve(1230, 1, Present);
        Assert.AreEqual(SkillVisualStatus.Ready, prominence.Status);
        Assert.AreEqual(SkillVisualCatalog.SourceDesc, prominence.Source);
        Assert.AreEqual("skill.el.1230", prominence.VisualKey);
        Assert.AreEqual(0.4f, prominence.FlyingTime, 0.0001f);
        Assert.AreEqual(4, prominence.Actions.Count);
        Assert.AreEqual("el_prominence_ca", prominence.Actions[0].AssetKey);
        Assert.AreEqual(1f, prominence.Actions[0].OffsetX);
        Assert.AreEqual(SkillVisualPartKind.Projectile, prominence.Actions[1].Kind);
        Assert.AreEqual("el_prominence_fl", prominence.Actions[1].AssetKey);
        Assert.AreEqual(1000f, prominence.Actions[1].Speed, 0.0001f);
        Assert.AreEqual("el_prominence_cs", prominence.Actions[2].AssetKey);
        Assert.AreEqual(1f, prominence.Actions[2].OffsetX);
        Assert.AreEqual(CompositePartSpawnTiming.OnAnimationShoot, prominence.Actions[2].Timing);
        Assert.AreEqual(SkillVisualPartKind.Impact, prominence.Actions[3].Kind);
        Assert.AreEqual("el_prominence_ta", prominence.Actions[3].AssetKey);
        Assert.IsTrue(prominence.Actions[3].OnTarget);

        SkillVisualResolution emptyCast = catalog.Resolve(4548, 1, Present);
        Assert.AreEqual(SkillVisualStatus.Missing, emptyCast.Status);
        CollectionAssert.Contains(emptyCast.MissingAssets, "phase:casting missing field=EffectClass");

        SkillVisualResolution power = catalog.Resolve(3, 1, Present);
        Assert.AreEqual(SkillVisualStatus.Ready, power.Status, "skill 3: unresolved table row, actions from H5 l2_3_skill placement (#2311)");
        Assert.AreEqual(SkillVisualCatalog.SourceH5Placement, power.Source);
        Assert.AreEqual(2, power.Actions.Count);

        SkillVisualResolution healAlias = catalog.Resolve(21, 1, Present);
        Assert.AreEqual(SkillVisualCatalog.SourceDesc, healAlias.Source);
        Assert.AreEqual("skill.wh.1012", healAlias.VisualKey);
        Assert.AreNotEqual(SkillVisualStatus.None, healAlias.Status);

        SkillVisualResolution dance = catalog.Resolve(365, 1, Present);
        Assert.AreEqual(SkillVisualCatalog.SourceDesc, dance.Source);
        Assert.AreEqual("skill.phenomenon.271", dance.VisualKey);
        Assert.AreNotEqual(SkillVisualStatus.None, dance.Status);
    }

    [Test]
    public void Streaming_tables_match_the_interlude_sources_and_prefab_scan()
    {
        string docs = DocsRoot();
        string streaming = Path.Combine(Application.dataPath, "StreamingAssets", "Data", "Meta", "SkillVisual");
        string effectsRoot = Path.Combine(Application.dataPath, "Resources", "Data", "Effects");

        Assert.AreEqual(
            Normalize(File.ReadAllText(Path.Combine(docs, "skill-effects-engine.tsv"))),
            Normalize(File.ReadAllText(Path.Combine(streaming, "skill-effects-engine.txt"))));
        Assert.AreEqual(
            Normalize(File.ReadAllText(Path.Combine(docs, "skills", "skill-effect-placement.tsv"))),
            Normalize(File.ReadAllText(Path.Combine(streaming, "skill-effect-placement.txt"))));
        Assert.AreEqual(
            Normalize(File.ReadAllText(Path.Combine(docs, "skills", "skill-effect-placement-socket-overrides.tsv"))),
            Normalize(File.ReadAllText(Path.Combine(streaming, "skill-effect-placement-socket-overrides.txt"))));

        Dictionary<int, Dictionary<int, string>> fromDat = ReadDesc(Path.Combine(docs, "dats", "skillgrp.tsv"), "skill_level");
        Dictionary<int, Dictionary<int, string>> fromRuntime = ReadDesc(Path.Combine(streaming, "skillgrp-desc.txt"), "level");
        Assert.AreEqual(fromDat.Count, fromRuntime.Count);
        foreach (KeyValuePair<int, Dictionary<int, string>> skill in fromDat)
        {
            Dictionary<int, string> runtimeLevels;
            Assert.IsTrue(fromRuntime.TryGetValue(skill.Key, out runtimeLevels), "streaming desc missing skill " + skill.Key);
            Assert.AreEqual(skill.Value.Count, runtimeLevels.Count, "level count skill " + skill.Key);
            foreach (KeyValuePair<int, string> level in skill.Value)
            {
                string desc;
                Assert.IsTrue(runtimeLevels.TryGetValue(level.Key, out desc));
                Assert.AreEqual(level.Value, desc, "desc skill " + skill.Key + " level " + level.Key);
            }
        }

        Dictionary<string, List<string>> prefabs = ScanPrefabs(effectsRoot);
        Dictionary<string, string> index = ReadIndex(Path.Combine(streaming, "effect-prefabs.txt"));
        Assert.AreEqual(prefabs.Count, index.Count);
        foreach (KeyValuePair<string, List<string>> pair in prefabs)
        {
            string chosen;
            Assert.IsTrue(index.TryGetValue(pair.Key, out chosen), pair.Key);
            string prefabPath = Path.Combine(Application.dataPath, "Resources", chosen + ".prefab");
            Assert.IsTrue(File.Exists(prefabPath), "effect-prefabs index path missing on disk: " + chosen);
        }
    }

    [Test]
    public void Runtime_game_assembly_does_not_resolve_effect_prefabs_from_uc()
    {
        string gameRoot = Path.Combine(UnityEngine.Application.dataPath, "Scripts", "Fineage.Game");
        Assert.IsFalse(File.Exists(Path.Combine(gameRoot, "Combat", "EffectPrefabResolver.cs")),
            "EffectPrefabResolver must not ship in the player assembly");
        foreach (string file in Directory.GetFiles(gameRoot, "*.cs", SearchOption.AllDirectories))
        {
            string text = File.ReadAllText(file);
            StringAssert.DoesNotContain("EffectPrefabResolver", text, file);
            StringAssert.DoesNotContain("ChoosePrefabResourcePath", text, file);
        }
    }

    [Test]
    public void Issue2932_wh_heal_ca_prefab_index_uses_interlude_v1012_for_braveheart()
    {
        string streaming = Path.Combine(Application.dataPath, "StreamingAssets", "Data", "Meta", "SkillVisual");
        Dictionary<string, string> index = ReadIndex(Path.Combine(streaming, "effect-prefabs.txt"));
        string path;
        Assert.IsTrue(index.TryGetValue("wh_heal_ca", out path));
        StringAssert.Contains("wh_heal_v1012", path);

        SkillVisualCatalog catalog = LoadCatalog(DocsRoot());
        SkillVisualResolution braveheart = catalog.Resolve(440, 1, Present);
        Assert.AreEqual(SkillVisualStatus.Ready, braveheart.Status);
        Assert.AreEqual("wh_heal_ca", braveheart.Actions[0].AssetKey);
    }

    [Test]
    public void Desc_path_follows_referenced_skill_visual_with_cycle_and_empty_desc_logged()
    {
        SkillVisualCatalog catalog = LoadCatalog(DocsRoot());

        SkillVisualResolution escape = catalog.Resolve(2177, 1, Present);
        Assert.AreEqual(SkillVisualStatus.Ready, escape.Status);
        Assert.AreEqual("it_scroll_of_escape_ta", escape.Actions[0].AssetKey);

        SkillVisualResolution scrollLv2 = catalog.Resolve(2036, 2, Present);
        Assert.AreEqual(SkillVisualStatus.Ready, scrollLv2.Status);
        Assert.AreEqual(escape.VisualKey, scrollLv2.VisualKey);
        Assert.AreEqual(escape.Actions.Count, scrollLv2.Actions.Count);
        Assert.AreEqual("it_scroll_of_escape_ta", scrollLv2.Actions[0].AssetKey);

        SkillVisualResolution warCry = catalog.Resolve(78, 1, Present);
        Assert.AreEqual(SkillVisualStatus.Ready, warCry.Status);
        Assert.AreEqual("mo_war_cry_ca", warCry.Actions[0].AssetKey);

        SkillVisualResolution followWar = catalog.Resolve(4028, 3, Present);
        Assert.AreEqual(SkillVisualStatus.Ready, followWar.Status);
        Assert.AreEqual(warCry.VisualKey, followWar.VisualKey);
        Assert.AreEqual("mo_war_cry_ca", followWar.Actions[0].AssetKey);
        Assert.AreEqual("mo_war_cry_ta", followWar.Actions[1].AssetKey);

        SkillVisualResolution followWar4029 = catalog.Resolve(4029, 1, Present);
        Assert.AreEqual(SkillVisualStatus.Ready, followWar4029.Status);
        Assert.AreEqual("mo_war_cry_ca", followWar4029.Actions[0].AssetKey);

        // #2311: 1147 has an empty desc and no usk visual, an unresolved table row; it now plays the H5 l2_1090_skill
        // placement, so 4999/5001 following skill.bl.1147 get that visual instead of Missing.
        SkillVisualResolution followed1147 = catalog.Resolve(1147, 1, Present);
        Assert.AreEqual(SkillVisualCatalog.SourceH5Placement, followed1147.Source);
        SkillVisualResolution vampiric = catalog.Resolve(4999, 1, Present);
        Assert.AreEqual(followed1147.Status, vampiric.Status);
        Assert.AreEqual(followed1147.VisualKey, vampiric.VisualKey);
        Assert.AreEqual(followed1147.Actions.Count, vampiric.Actions.Count);
        Assert.Greater(vampiric.Actions.Count, 0);

        SkillVisualResolution vampiric5001 = catalog.Resolve(5001, 1, Present);
        Assert.AreEqual(followed1147.Status, vampiric5001.Status);
        Assert.AreEqual(followed1147.VisualKey, vampiric5001.VisualKey);
        Assert.AreEqual(followed1147.Actions.Count, vampiric5001.Actions.Count);
    }

    [Test]
    public void AccSpeed_1000_uu_is_slower_than_default_anprojectile_3000()
    {
        float distance = 10f;
        float accel1000 = VectorUtils.ConvertPosToUnity(new Vector3(1000f, 0f, 0f)).magnitude;
        float official = ProjectileFlightTimeCalculator.CalculateL2AccelFlightTimeSeconds(distance, accel1000);
        float def = ProjectileFlightTimeCalculator.CalculateL2AccelFlightTimeSeconds(distance);
        Assert.Greater(official, def);
        Assert.AreEqual(
            ProjectileFlightTimeCalculator.CalculateL2AccelFlightTimeSeconds(distance, 0f),
            def,
            0.0001f);
    }

    static bool Present(string assetKey)
    {
        return true;
    }

    const string H5PlacementHeaderOnly =
        "class\tskill_id\tflying_time\tphase\taction_index\temitter_export\teffect_class\tattach_on\tattach_bone_name\t" +
        "b_spawn_on_target\tb_on_multi_target\tb_relative_to_cylinder\toffset_x\toffset_y\toffset_z\tscale_size\t" +
        "spawn_delay\tb_absolute\teffect_super\tserialized_props\nl2_0_skill\t0\t\t\t\t\t\t\t\t\t\t\t\t\t\t\t\t\t\n";

    static SkillVisualCatalog LoadCatalog(string docs)
    {
        string error;
        SkillVisualCatalog catalog;
        bool ok = SkillVisualCatalog.TryParse(
            File.ReadAllText(Path.Combine(docs, "dats", "skillgrp.tsv")),
            File.ReadAllText(Path.Combine(docs, "skills", "skill-effect-placement.tsv")),
            File.ReadAllText(Path.Combine(Application.dataPath, "StreamingAssets", "Data", "Meta", "SkillVisual", "skill-visual-table.txt")),
            File.ReadAllText(Path.Combine(Application.dataPath, "StreamingAssets", "Data", "Meta", "SkillVisual", "skill-effects-h5-placement.txt")),
            out catalog,
            out error);
        Assert.IsTrue(ok, error);
        return catalog;
    }

    static string DocsRoot()
    {
        return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "interlude-ref"));
    }

    static Dictionary<string, List<string>> ScanPrefabs(string effectsRoot)
    {
        var byName = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        string resources = Path.Combine(Application.dataPath, "Resources");
        string[] files = Directory.GetFiles(effectsRoot, "*.prefab", SearchOption.AllDirectories);
        for (int i = 0; i < files.Length; i++)
        {
            string file = files[i].Replace('\\', '/');
            string key = Path.GetFileNameWithoutExtension(file).ToLowerInvariant();
            string relative = file.Substring(resources.Replace('\\', '/').Length + 1);
            if (relative.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                relative = relative.Substring(0, relative.Length - ".prefab".Length);
            List<string> paths;
            if (!byName.TryGetValue(key, out paths))
            {
                paths = new List<string>();
                byName[key] = paths;
            }

            paths.Add(relative);
        }

        return byName;
    }

    static HashSet<int> ReadSkillIds(string path)
    {
        var ids = new HashSet<int>();
        string[] lines = File.ReadAllLines(path);
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (line.Length == 0 || line[0] == '#')
                continue;
            string id = line.Split('\t')[0];
            int skillId;
            if (int.TryParse(id, out skillId))
                ids.Add(skillId);
        }

        return ids;
    }

    static List<string> ReadReportRows(string path)
    {
        var rows = new List<string>();
        string[] lines = File.ReadAllLines(path);
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (line.Length == 0 || line[0] == '#')
                continue;
            if (line.StartsWith("skill_id", StringComparison.Ordinal))
                continue;
            rows.Add(line);
        }

        return rows;
    }

    static Dictionary<int, Dictionary<int, string>> ReadDesc(string path, string levelColumn)
    {
        var map = new Dictionary<int, Dictionary<int, string>>();
        string[] lines = File.ReadAllLines(path);
        string[] header = lines[0].Split('\t');
        int idCol = Array.IndexOf(header, "skill_id");
        int levelCol = Array.IndexOf(header, levelColumn);
        int descCol = Array.IndexOf(header, "desc");
        Assert.GreaterOrEqual(idCol, 0);
        Assert.GreaterOrEqual(levelCol, 0);
        Assert.GreaterOrEqual(descCol, 0);
        for (int i = 1; i < lines.Length; i++)
        {
            if (lines[i].Length == 0)
                continue;
            string[] cols = lines[i].Split('\t');
            int skillId = int.Parse(cols[idCol]);
            int level = int.Parse(cols[levelCol]);
            Dictionary<int, string> levels;
            if (!map.TryGetValue(skillId, out levels))
            {
                levels = new Dictionary<int, string>();
                map[skillId] = levels;
            }

            levels[level] = cols[descCol];
        }

        return map;
    }

    static Dictionary<string, string> ReadIndex(string path)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        string[] lines = File.ReadAllLines(path);
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].Length == 0 || lines[i][0] == '#')
                continue;
            string[] cols = lines[i].Split('\t');
            if (cols[0] == "asset_key")
                continue;
            map[cols[0]] = cols[1];
        }

        return map;
    }

    static string Normalize(string text)
    {
        return text.Replace("\r\n", "\n").TrimEnd('\n') + "\n";
    }

    /// <summary>
    /// #2253: skill 6 (Sonic Blaster) has an empty skillgrp desc and no skill.usk visual. Step 3 of Resolve reads the
    /// skill_id -> visual table (from docs/interlude-ref/skill-effects-h5-map.csv, H5 desc=6 -> l2_6_skill) and plays the
    /// IL visual skill.py.4573: the same cast, flying blade and impact as NPC Sonic Blaster 4573.
    /// </summary>
    [Test]
    public void Sonic_blaster_6_resolves_skill_py_4573_through_the_visual_table()
    {
        SkillVisualCatalog catalog = LoadCatalog(DocsRoot());
        SkillVisualResolution blaster = catalog.Resolve(6, 1, Present);
        SkillVisualResolution npc = catalog.Resolve(4573, 1, Present);

        Assert.AreEqual(SkillVisualStatus.Ready, blaster.Status);
        Assert.AreEqual(SkillVisualCatalog.SourceTable, blaster.Source);
        Assert.AreEqual("skill.py.4573", blaster.VisualKey);
        Assert.AreEqual(0.4f, blaster.FlyingTime, 0.0001f);
        Assert.AreEqual(npc.VisualKey, blaster.VisualKey);
        Assert.AreEqual(3, blaster.Actions.Count);
        Assert.AreEqual("at_fatal_strike_ca", blaster.Actions[0].AssetKey);
        Assert.AreEqual(SkillVisualPartKind.Projectile, blaster.Actions[1].Kind);
        Assert.AreEqual("at_sonic_blast_fl", blaster.Actions[1].AssetKey);
        Assert.AreEqual("at_sonic_blast_ta", blaster.Actions[2].AssetKey);
        Assert.AreEqual(npc.Actions.Count, blaster.Actions.Count);
        for (int i = 0; i < npc.Actions.Count; i++)
        {
            Assert.AreEqual(npc.Actions[i].AssetKey, blaster.Actions[i].AssetKey, "action " + i);
            Assert.AreEqual(npc.Actions[i].Kind, blaster.Actions[i].Kind, "action " + i);
        }

        Assert.AreEqual(SkillVisualStatus.Ready, catalog.Rollup(6, Present, null));
    }

    /// <summary>#2253: a skill with empty desc, no skill.usk visual and no table row throws, naming the id and the table paths.</summary>
    [Test]
    public void Empty_desc_skill_without_a_visual_table_row_throws_naming_the_id_and_the_table()
    {
        const string desc = "skill_id\tlevel\tdesc\n6\t1\t\n424242\t1\t\n";
        const string usk =
            "skill_id\tclass\tflying\tphase\teffect\n" +
            "4573\tskill.py.4573\t0.4\tcasting\tat_fatal_strike_ca\n" +
            "4573\tskill.py.4573\t0.4\tshot\tat_sonic_blast_fl\n";
        const string table =
            "skill_id\tbinding\tvisual_key\th5_effects\tsource\n" +
            "6\tvisual\tskill.py.4573\tat_fatal_strike_ca;at_sonic_blast_fl\tSkillgrp.dat:desc=6\n";

        string error;
        Assert.IsTrue(SkillVisualCatalog.TryParse(desc, usk, table, H5PlacementHeaderOnly, out SkillVisualCatalog catalog, out error), error);
        Assert.AreEqual("skill.py.4573", catalog.Resolve(6, 1, Present).VisualKey);

        var missing = Assert.Throws<InvalidOperationException>(() => catalog.Resolve(424242, 1, Present));
        StringAssert.Contains("skill=424242", missing.Message);
        StringAssert.Contains(SkillVisualCatalog.TablePath, missing.Message);
        StringAssert.Contains(SkillVisualCatalog.TableSourcePath, missing.Message);
    }

    /// <summary>
    /// #2253: the runtime table is the H5 map. Row for row: skill id, source, h5_effects = cast;fly;impact of the CSV,
    /// binding none exactly where H5 desc is empty. For every bound row the expected binding and visual are recomputed
    /// here from the placement table: visual = the IL skill.usk visuals whose effect multiset equals the H5 tree are one
    /// visual, or several with identical placement; otherwise unresolved.
    /// </summary>
    [Test]
    public void Visual_table_matches_the_h5_map_csv_row_for_row()
    {
        string docs = DocsRoot();
        string streaming = Path.Combine(Application.dataPath, "StreamingAssets", "Data", "Meta", "SkillVisual");
        string[] csv = File.ReadAllLines(Path.Combine(docs, "skill-effects-h5-map.csv"));
        string[] table = File.ReadAllLines(Path.Combine(streaming, "skill-visual-table.txt"));
        Assert.AreEqual(csv.Length, table.Length, "one table row per CSV row");

        var visuals = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var placements = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        string[] placement = File.ReadAllLines(Path.Combine(streaming, "skill-effect-placement.txt"));
        string[] header = placement[0].TrimEnd('\r').Split('\t');
        var ignore = new HashSet<string> { "skill_id", "package", "object_name", "visual_key", "desc", "action_object" };
        for (int i = 1; i < placement.Length; i++)
        {
            string[] cols = placement[i].TrimEnd('\r').Split('\t');
            if (cols.Length < header.Length)
                continue;
            string key = cols[3];
            if (!visuals.ContainsKey(key))
            {
                visuals[key] = new List<string>();
                placements[key] = new List<string>();
            }

            visuals[key].Add(cols[10].ToLowerInvariant());
            var kept = new List<string>();
            for (int c = 0; c < header.Length; c++)
            {
                if (!ignore.Contains(header[c]))
                    kept.Add(cols[c]);
            }

            placements[key].Add(string.Join("\t", kept));
        }

        int visualRows = 0;
        int unresolvedRows = 0;
        for (int i = 1; i < csv.Length; i++)
        {
            string[] c = csv[i].TrimEnd('\r').Split(',');
            string[] t = table[i].TrimEnd('\r').Split('\t');
            Assert.AreEqual(c[0], t[0], "row " + i);
            Assert.AreEqual(c[2], t[4], "source row " + i);

            var effects = new List<string>();
            for (int col = 3; col <= 5; col++)
            {
                foreach (string e in c[col].Split(';'))
                {
                    if (e.Trim().Length > 0)
                        effects.Add(e.Trim());
                }
            }

            Assert.AreEqual(string.Join(";", effects), t[3], "h5_effects skill " + c[0]);

            if (c[2].Contains("desc=(empty)"))
            {
                Assert.AreEqual("none", t[1], "skill " + c[0]);
                Assert.AreEqual(string.Empty, t[2], "skill " + c[0]);
                continue;
            }

            var want = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (string e in effects)
            {
                string k = e.ToLowerInvariant();
                want[k] = want.ContainsKey(k) ? want[k] + 1 : 1;
            }

            var matches = new List<string>();
            if (want.Count > 0)
            {
                foreach (KeyValuePair<string, List<string>> visual in visuals)
                {
                    var have = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                    foreach (string e in visual.Value)
                        have[e] = have.ContainsKey(e) ? have[e] + 1 : 1;
                    if (have.Count != want.Count)
                        continue;
                    bool same = true;
                    foreach (KeyValuePair<string, int> w in want)
                    {
                        int n;
                        if (!have.TryGetValue(w.Key, out n) || n != w.Value)
                            same = false;
                    }

                    if (same)
                        matches.Add(visual.Key);
                }
            }

            string expectedKey = null;
            if (matches.Count == 1)
                expectedKey = matches[0];
            else if (matches.Count > 1)
            {
                var signatures = new HashSet<string>();
                foreach (string m in matches)
                {
                    var rows = new List<string>(placements[m]);
                    rows.Sort(StringComparer.Ordinal);
                    signatures.Add(string.Join("\n", rows));
                }

                if (signatures.Count == 1)
                {
                    matches.Sort(StringComparer.Ordinal);
                    expectedKey = matches[0];
                }
            }

            if (expectedKey != null)
            {
                visualRows++;
                Assert.AreEqual("visual", t[1], "skill " + c[0]);
                Assert.AreEqual(expectedKey.ToLowerInvariant(), t[2].ToLowerInvariant(), "skill " + c[0]);
            }
            else
            {
                unresolvedRows++;
                Assert.AreEqual("unresolved", t[1], "skill " + c[0]);
                Assert.AreEqual(string.Empty, t[2], "skill " + c[0]);
            }
        }

        Assert.Greater(visualRows, 0);
        Assert.Greater(unresolvedRows, 0);
    }

    /// <summary>
    /// #2311: an unresolved table row builds its actions from the H5 LineageSkillEffect.u placement of the class the row
    /// names, through SkillVisualCatalog. Skills 7/35/54 are unresolved rows; skill 42 is a none row and stays None.
    /// </summary>
    [Test]
    public void Unresolved_table_rows_resolve_from_the_h5_placement()
    {
        SkillVisualCatalog catalog = LoadCatalog(DocsRoot());
        foreach (int skillId in new[] { 7, 35, 54 })
        {
            SkillVisualResolution r = catalog.Resolve(skillId, 1, Present);
            Assert.AreEqual(SkillVisualStatus.Ready, r.Status, "skill " + skillId);
            Assert.AreEqual(SkillVisualCatalog.SourceH5Placement, r.Source, "skill " + skillId);
            Assert.Greater(r.Actions.Count, 0, "skill " + skillId);
            Assert.AreEqual(SkillVisualStatus.Ready, catalog.Rollup(skillId, Present, null), "rollup skill " + skillId);
        }

        SkillVisualResolution none = catalog.Resolve(42, 1, Present);
        Assert.AreEqual(SkillVisualStatus.None, none.Status, "skill 42: H5 desc empty");
    }
}
