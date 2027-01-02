using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Refs #3569: systemic Interlude LineageEffect.u / skill-effect-placement attach_on, bone, and trail semantics.
/// </summary>
public sealed class SkillVisualVfxAnchor3569EditModeTests
{
    const string PlacementRelative = "docs/interlude-ref/skills/skill-effect-placement.tsv";
    const string EditModeCountsRelative = "docs/interlude-ref/vfx-anchors/phase2-editmode-expected-counts.json";

    /// <summary>
    /// Generator-only attach overrides (<see cref="L2EffectGeneratorAssetOverrides"/>); runtime trail rules differ by design.
    /// </summary>
    static readonly string[] GeneratorAttachOverrideAllowlist =
    {
        "el_prominence_ca",
        "el_prominence_cs",
    };

    static readonly DefaultEffectAttachmentResolver TrailResolver = new DefaultEffectAttachmentResolver();

    static readonly (int SkillId, string EffectClass, EffectAttachmentPoint Expected)[] AttachNineTaSamples =
    {
        (264, "ph_song_of_earth_ta", EffectAttachmentPoint.TargetCenter),
        (1040, "wh_shield_ta", EffectAttachmentPoint.TargetCenter),
        (3, "p_u002_a", EffectAttachmentPoint.TargetTrail),
        (1177, "el_wind_strike_ca", EffectAttachmentPoint.CasterTrail),
        (1177, "el_wind_strike_ta", EffectAttachmentPoint.TargetCenter),
        (1230, "el_prominence_cs", EffectAttachmentPoint.CasterTrail),
        (5124, "su_acumen_ta", EffectAttachmentPoint.TargetCenter),
    };

    [OneTimeSetUp]
    public void BindSkillgrp() => EditModeSkillgrp.Bind();

    static string DocsPath(string relative) =>
        Path.GetFullPath(Path.Combine(Application.dataPath, "..", relative));

    static SkillVisualCatalog LoadInterludeCatalog()
    {
        string table = File.ReadAllText(
            Path.Combine(Application.dataPath, "StreamingAssets", "Data", "Meta", "SkillVisual", "skill-visual-table.txt"));
        string h5 = File.ReadAllText(
            Path.Combine(Application.dataPath, "StreamingAssets", "Data", "Meta", "SkillVisual", "skill-effects-h5-placement.txt"));
        string skillgrp = File.ReadAllText(DocsPath("docs/interlude-ref/dats/skillgrp.tsv"));
        string placement = File.ReadAllText(DocsPath(PlacementRelative));
        Assert.IsTrue(
            SkillVisualCatalog.TryParse(skillgrp, placement, table, h5, out SkillVisualCatalog catalog, out string error),
            error);
        return catalog;
    }

    [Test]
    public void ResolveAttachOnNineTrail_matches_retail_rules_for_regression_samples()
    {
        foreach ((int skillId, string effectClass, EffectAttachmentPoint expected) in AttachNineTaSamples)
        {
            SkillVisualResolution r = LoadInterludeCatalog().Resolve(skillId, 1, _ => true);
            Assert.AreEqual(SkillVisualStatus.Ready, r.Status, "skill " + skillId);
            SkillVisualAction action = FindAction(r, effectClass);
            Assert.AreEqual(expected, action.Attachment, skillId + " " + effectClass);
        }
    }

    [Test]
    public void Shot_like_attach_nine_ta_rows_never_map_to_trail_sockets()
    {
        PlacementTable table = PlacementTable.Load(DocsPath(PlacementRelative));
        SkillVisualCatalog catalog = LoadInterludeCatalog();
        var violations = new List<string>();
        foreach (PlacementRow row in table.Rows)
        {
            if (row.AttachOnVisual != 9)
                continue;
            if (!row.EffectClass.EndsWith("_ta", StringComparison.OrdinalIgnoreCase))
                continue;
            if (!IsShotLikePlacementPhase(row.Phase))
                continue;

            SkillVisualResolution resolution = catalog.Resolve(row.SkillId, 1, _ => true);
            if (resolution.Status != SkillVisualStatus.Ready)
                continue;

            SkillVisualAction action = TryFindAction(resolution, row.EffectClass);
            if (action == null)
                continue;

            if (action.Attachment == EffectAttachmentPoint.CasterTrail ||
                action.Attachment == EffectAttachmentPoint.TargetTrail)
            {
                violations.Add(
                    "skill=" + row.SkillId.ToString(CultureInfo.InvariantCulture) +
                    " phase=" + row.Phase +
                    " effect=" + row.EffectClass +
                    " on_target=" + row.OnTarget +
                    " got " + action.Attachment);
            }
        }

        Assert.IsEmpty(violations, string.Join("\n", violations));
    }

    [Test]
    public void Placement_table_direct_attach_on_values_resolve_without_catalog_errors()
    {
        PlacementTable table = PlacementTable.Load(DocsPath(PlacementRelative));
        SkillVisualCatalog catalog = LoadInterludeCatalog();
        var attachErrors = new List<string>();
        foreach (PlacementRow row in table.Rows)
        {
            if (row.AttachOnVisual == 9)
                continue;

            SkillVisualResolution resolution = catalog.Resolve(row.SkillId, 1, _ => true);
            if (resolution.Status != SkillVisualStatus.Ready)
                continue;

            SkillVisualAction action = TryFindAction(resolution, row.EffectClass);
            if (action == null)
                continue;

            if (action.AttachOn != row.AttachOnVisual)
            {
                attachErrors.Add(
                    "skill=" + row.SkillId + " effect=" + row.EffectClass +
                    " placement attach=" + row.AttachOnVisual + " catalog=" + action.AttachOn);
            }

            if (row.AttachOnVisual is 7 or 101 or 102)
            {
                Assert.IsTrue(action.NamedBone, row.EffectClass);
                Assert.AreEqual(row.Bone, action.Bone, row.EffectClass);
            }

            if (row.AttachOnVisual == 8)
            {
                Assert.IsTrue(action.EffectBoneAlias, row.EffectClass);
                Assert.AreEqual(row.Bone, action.Bone, row.EffectClass);
            }
        }

        Assert.IsEmpty(attachErrors, string.Join("\n", attachErrors));
    }

    [Test]
    public void Power_strike_puff_uses_target_trail_while_npcgrp_aggro_stays_overhead()
    {
        SkillVisualResolution r = LoadInterludeCatalog().Resolve(3, 1, _ => true);
        Assert.AreEqual(SkillVisualStatus.Ready, r.Status);
        SkillVisualAction puff = FindAction(r, "p_u002_a");
        Assert.AreEqual(EffectAttachmentPoint.TargetTrail, puff.Attachment);
        Assert.AreEqual(
            EffectAttachmentPoint.TargetOverHead,
            NpcgrpAttackEffectPresentationRules.AttachmentPoint);
    }

    [Test]
    public void Raw_skill_effects_tsv_matches_placement_groups()
    {
        PlacementTable placement = PlacementTable.Load(DocsPath(PlacementRelative));
        List<L2EffectSkillLaunchTable.LaunchRow> rawLaunch =
            L2EffectSkillLaunchTable.ParseRowsFromDisk();

        Dictionary<LaunchGroupKey, List<PlacementRow>> placementByGroup = GroupPlacement(placement);
        Dictionary<LaunchGroupKey, List<L2EffectSkillLaunchTable.LaunchRow>> launchByGroup =
            GroupLaunchRows(rawLaunch);

        int extraLaunchOnlyGroups = 0;
        foreach (LaunchGroupKey launchKey in launchByGroup.Keys)
        {
            if (!placementByGroup.ContainsKey(launchKey))
                extraLaunchOnlyGroups++;
        }

        Phase2EditModeExpectedCounts expected = Phase2EditModeExpectedCounts.Load(DocsPath(EditModeCountsRelative));
        var mismatches = new List<string>();
        int skippedMissingLaunchGroup = 0;

        foreach (KeyValuePair<LaunchGroupKey, List<PlacementRow>> kv in placementByGroup)
        {
            if (!launchByGroup.TryGetValue(kv.Key, out List<L2EffectSkillLaunchTable.LaunchRow> launchRows))
            {
                skippedMissingLaunchGroup++;
                continue;
            }

            List<PlacementRow> placeRows = kv.Value;
            if (launchRows.Count == 1)
            {
                PlacementRow expectedRow = CoalescePlacementRow(placeRows, kv.Key);
                CompareLaunchToPlacement(kv.Key, launchRows[0], expectedRow, mismatches);
                continue;
            }

            if (launchRows.Count != placeRows.Count)
            {
                mismatches.Add(
                    "skill=" + kv.Key.SkillId + " phase=" + kv.Key.Phase + " effect=" + kv.Key.EffectClass +
                    " launch_rows=" + launchRows.Count + " placement_rows=" + placeRows.Count);
                continue;
            }

            placeRows.Sort(PlacementRow.CompareBySpawnDelay);
            launchRows.Sort(LaunchRowCompareByStableZipOrder);
            for (int i = 0; i < placeRows.Count; i++)
                CompareLaunchToPlacement(kv.Key, launchRows[i], placeRows[i], mismatches);
        }

        Assert.IsEmpty(
            mismatches,
            "raw skill-effects.tsv vs placement (" + mismatches.Count + " mismatches; " +
            skippedMissingLaunchGroup + " placement groups missing from launch; " +
            extraLaunchOnlyGroups + " extra launch-only groups):\n" +
            string.Join("\n", mismatches));
        Assert.AreEqual(expected.SkippedMissingPlacementGroups, skippedMissingLaunchGroup);
        Assert.LessOrEqual(extraLaunchOnlyGroups, expected.ExtraLaunchOnlyGroupsMax);
    }

    [Test]
    public void Generator_and_runtime_agree_on_every_launch_row_attach_resolution()
    {
        SkillVisualCatalog catalog = LoadInterludeCatalog();
        Assert.IsTrue(L2EffectSkillLaunchTable.TryLoad(out string loadError), loadError ?? "launch table");

        int examined = 0;
        int skippedUnsetAttach = 0;
        int skippedCatalog = 0;
        int allowlistedSkips = 0;
        var mismatches = new List<string>();
        var unknownOverrides = new List<string>();

        foreach (L2EffectSkillLaunchTable.LaunchRow row in L2EffectSkillLaunchTable.LoadedRows)
        {
            if (!row.HasAttachOn)
            {
                skippedUnsetAttach++;
                continue;
            }

            examined++;
            string shortClass = ShortLaunchEffectClass(row.EffectClass);
            EffectAttachmentPoint generator = L2EffectSkillLaunchTable.ResolveGeneratorSpawnAttachment(row);

            if (IsGeneratorAttachOverride(shortClass))
            {
                allowlistedSkips++;
                continue;
            }

            EffectAttachmentPoint runtime = ResolveRuntimeAttachmentForLaunchRow(catalog, row, out bool resolved);
            if (L2EffectGeneratorAssetOverrides.TryGetAttachmentOverride(shortClass, out EffectAttachmentPoint ovr) &&
                generator == ovr &&
                resolved &&
                generator != runtime)
            {
                unknownOverrides.Add(
                    "effect=" + shortClass +
                    " generator=" + generator +
                    " runtime=" + runtime +
                    " (add to GeneratorAttachOverrideAllowlist if intentional)");
                continue;
            }
            if (!resolved)
            {
                skippedCatalog++;
                continue;
            }

            if (generator != runtime)
            {
                mismatches.Add(
                    "skill=" + row.SkillId +
                    " phase=" + row.Phase +
                    " effect=" + shortClass +
                    " attach_on=" + row.AttachOn +
                    " generator=" + generator +
                    " runtime=" + runtime);
            }
        }

        Phase2EditModeExpectedCounts expected = Phase2EditModeExpectedCounts.Load(DocsPath(EditModeCountsRelative));

        Assert.Greater(examined, 0, "expected launch rows with explicit attach_on");
        Assert.Greater(allowlistedSkips, 0, "allowlist should cover known generator overrides");
        Assert.AreEqual(expected.SkippedCatalogNoPlacementGroup, skippedCatalog);
        Assert.IsEmpty(
            unknownOverrides,
            "generator attach overrides not in allowlist:\n" + string.Join("\n", unknownOverrides));
        Assert.IsEmpty(
            mismatches,
            "generator/runtime attach mismatches (" + mismatches.Count + " of " + examined + "; " +
            allowlistedSkips + " allowlisted; " + skippedCatalog + " skipped no catalog row; " +
            skippedUnsetAttach + " skipped unset attach_on):\n" + string.Join("\n", mismatches));
    }

    static EffectAttachmentPoint ResolveRuntimeAttachmentForLaunchRow(
        SkillVisualCatalog catalog,
        L2EffectSkillLaunchTable.LaunchRow row,
        out bool resolved)
    {
        resolved = TryCatalogAttachmentForLaunchRow(catalog, row, out EffectAttachmentPoint attachment);
        return attachment;
    }

    static bool TryCatalogAttachmentForLaunchRow(
        SkillVisualCatalog catalog,
        L2EffectSkillLaunchTable.LaunchRow row,
        out EffectAttachmentPoint attachment)
    {
        attachment = default;
        SkillVisualResolution resolution = catalog.Resolve(row.SkillId, 1, _ => true);
        if (resolution.Status != SkillVisualStatus.Ready)
            return false;

        string shortClass = ShortLaunchEffectClass(row.EffectClass);
        string catalogPhase = SkillVisualAttachOnRules.NormalizeLaunchPhase(row.Phase);
        SkillVisualAction best = null;
        for (int i = 0; i < resolution.Actions.Count; i++)
        {
            SkillVisualAction action = resolution.Actions[i];
            if (!string.Equals(action.EffectClass, shortClass, StringComparison.OrdinalIgnoreCase))
                continue;
            if (!string.Equals(action.Phase, catalogPhase, StringComparison.OrdinalIgnoreCase))
                continue;
            if (row.HasSpawnDelay && Math.Abs(action.Delay - row.SpawnDelay) > 0.0001f)
                continue;
            best = action;
            break;
        }

        if (best == null)
            return false;

        attachment = best.Attachment;
        return true;
    }

    static string ToLaunchPhase(string placementPhase)
    {
        if (string.IsNullOrEmpty(placementPhase))
            return string.Empty;
        switch (placementPhase.ToLowerInvariant())
        {
            case "casting":
                return "CastingAction";
            case "channeling":
                return "ChannelingAction";
            case "preshot":
            case "shot":
                return "ShotAction";
            case "explosion":
                return "ExplosionAction";
            default:
                return placementPhase;
        }
    }

    [Test]
    public void Power_strike_target_trail_on_weaponless_mob_resolves_same_as_target_center()
    {
        SkillVisualResolution r = LoadInterludeCatalog().Resolve(3, 1, _ => true);
        SkillVisualAction puff = FindAction(r, "p_u002_a");
        Assert.AreEqual(EffectAttachmentPoint.TargetTrail, puff.Attachment);

        var root = new GameObject("weaponless-mob-trail");
        try
        {
            MonsterEntity mob = root.AddComponent<MonsterEntity>();
            mob.Appearance = new Appearance { CollisionHeight = 25f / L2WorldUnits.UuPerMeter };

            var ctx = new EffectResolveContext
            {
                TargetEntity = mob,
                TargetTransform = root.transform,
                CasterEntity = mob,
                CasterTransform = root.transform,
            };

            Assert.IsTrue(
                TrailResolver.Resolve(EffectAttachmentPoint.TargetTrail, ctx, out _, out Vector3 trail));
            Assert.IsTrue(
                TrailResolver.Resolve(EffectAttachmentPoint.TargetCenter, ctx, out _, out Vector3 center));
            Assert.AreEqual(center, trail, "weaponless target must not leave trail on a missing weapon bone");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    static bool IsGeneratorAttachOverride(string shortClass)
    {
        for (int i = 0; i < GeneratorAttachOverrideAllowlist.Length; i++)
        {
            if (string.Equals(shortClass, GeneratorAttachOverrideAllowlist[i], StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    static bool LaunchRowDefaultsOnTarget(L2EffectSkillLaunchTable.LaunchRow row)
    {
        if (row.HasOnTarget)
            return row.OnTarget;

        return string.Equals(row.Phase, "ShotAction", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(row.Phase, "ExplosionAction", StringComparison.OrdinalIgnoreCase);
    }

    static string ShortLaunchEffectClass(string effectClass)
    {
        if (string.IsNullOrEmpty(effectClass))
            return string.Empty;
        int dot = effectClass.LastIndexOf('.');
        return dot >= 0 && dot < effectClass.Length - 1
            ? effectClass.Substring(dot + 1)
            : effectClass;
    }

    static bool IsShotLikePlacementPhase(string phase) =>
        string.Equals(phase, "shot", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(phase, "explosion", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(phase, "union_target", StringComparison.OrdinalIgnoreCase);

    readonly struct LaunchGroupKey : IEquatable<LaunchGroupKey>
    {
        public readonly int SkillId;
        public readonly string Phase;
        public readonly string EffectClass;

        public LaunchGroupKey(int skillId, string phase, string effectClass)
        {
            SkillId = skillId;
            Phase = phase ?? string.Empty;
            EffectClass = effectClass ?? string.Empty;
        }

        public bool Equals(LaunchGroupKey other) =>
            SkillId == other.SkillId &&
            string.Equals(Phase, other.Phase, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(EffectClass, other.EffectClass, StringComparison.OrdinalIgnoreCase);

        public override bool Equals(object obj) => obj is LaunchGroupKey other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = SkillId;
                hash = (hash * 397) ^ StringComparer.OrdinalIgnoreCase.GetHashCode(Phase ?? string.Empty);
                hash = (hash * 397) ^ StringComparer.OrdinalIgnoreCase.GetHashCode(EffectClass ?? string.Empty);
                return hash;
            }
        }
    }

    static string LaunchEffectFullName(string shortOrFull)
    {
        if (string.IsNullOrEmpty(shortOrFull))
            return string.Empty;
        if (shortOrFull.IndexOf("LineageEffect.", StringComparison.OrdinalIgnoreCase) >= 0)
            return shortOrFull;
        return "LineageEffect." + shortOrFull;
    }

    static LaunchGroupKey LaunchKeyFromLaunchRow(L2EffectSkillLaunchTable.LaunchRow row) =>
        new LaunchGroupKey(row.SkillId, row.Phase, row.EffectClass);

    static LaunchGroupKey PlacementKeyFromRow(PlacementRow row) =>
        new LaunchGroupKey(row.SkillId, ToLaunchPhase(row.Phase), LaunchEffectFullName(row.EffectClass));

    static Dictionary<LaunchGroupKey, List<PlacementRow>> GroupPlacement(PlacementTable table)
    {
        var groups = new Dictionary<LaunchGroupKey, List<PlacementRow>>();
        foreach (PlacementRow row in table.Rows)
        {
            LaunchGroupKey key = PlacementKeyFromRow(row);
            if (!groups.TryGetValue(key, out List<PlacementRow> list))
            {
                list = new List<PlacementRow>();
                groups[key] = list;
            }

            list.Add(row);
        }

        return groups;
    }

    static Dictionary<LaunchGroupKey, List<L2EffectSkillLaunchTable.LaunchRow>> GroupLaunchRows(
        List<L2EffectSkillLaunchTable.LaunchRow> rows)
    {
        var groups = new Dictionary<LaunchGroupKey, List<L2EffectSkillLaunchTable.LaunchRow>>();
        foreach (L2EffectSkillLaunchTable.LaunchRow row in rows)
        {
            LaunchGroupKey key = LaunchKeyFromLaunchRow(row);
            if (!groups.TryGetValue(key, out List<L2EffectSkillLaunchTable.LaunchRow> list))
            {
                list = new List<L2EffectSkillLaunchTable.LaunchRow>();
                groups[key] = list;
            }

            list.Add(row);
        }

        return groups;
    }

    static PlacementRow CoalescePlacementRow(List<PlacementRow> placeRows, LaunchGroupKey key)
    {
        int attach = placeRows[0].AttachOnVisual;
        string bone = placeRows[0].Bone ?? string.Empty;
        string onTarget = placeRows[0].OnTargetRaw ?? string.Empty;
        for (int i = 1; i < placeRows.Count; i++)
        {
            PlacementRow row = placeRows[i];
            if (row.AttachOnVisual != attach || (row.Bone ?? string.Empty) != bone ||
                (row.OnTargetRaw ?? string.Empty) != onTarget)
            {
                Assert.Fail(
                    "placement group skill=" + key.SkillId + " phase=" + key.Phase + " effect=" + key.EffectClass +
                    " has conflicting fields for one launch row");
            }
        }

        return placeRows[0];
    }

    static void CompareLaunchToPlacement(
        LaunchGroupKey key,
        L2EffectSkillLaunchTable.LaunchRow launch,
        PlacementRow placement,
        List<string> mismatches)
    {
        if (!launch.HasAttachOn || launch.AttachOn != placement.AttachOnVisual)
        {
            mismatches.Add(
                "attach skill=" + key.SkillId + " effect=" + placement.EffectClass +
                " launch=" + (launch.HasAttachOn ? launch.AttachOn.ToString(CultureInfo.InvariantCulture) : "<unset>") +
                " placement=" + placement.AttachOnVisual);
        }

        string launchBone = launch.Bone ?? string.Empty;
        string placeBone = placement.Bone ?? string.Empty;
        if ((placement.AttachOnVisual is 0 or 9) && string.IsNullOrEmpty(placeBone))
            placeBone = string.Empty;
        if ((launch.AttachOn is 0 or 9) && string.IsNullOrEmpty(launchBone))
            launchBone = string.Empty;
        if (launchBone != placeBone)
        {
            mismatches.Add(
                "bone skill=" + key.SkillId + " effect=" + placement.EffectClass +
                " launch=" + (launchBone.Length == 0 ? "<empty>" : launchBone) +
                " placement=" + (placeBone.Length == 0 ? "<empty>" : placeBone));
        }

        string launchOn = LaunchRowOnTargetRaw(launch);
        string placeOn = placement.OnTargetRaw ?? string.Empty;
        if (launchOn != placeOn)
        {
            mismatches.Add(
                "on_target skill=" + key.SkillId + " effect=" + placement.EffectClass +
                " launch=" + (launchOn.Length == 0 ? "<empty>" : launchOn) +
                " placement=" + (placeOn.Length == 0 ? "<empty>" : placeOn));
        }
    }

    static string LaunchRowOnTargetRaw(L2EffectSkillLaunchTable.LaunchRow row) =>
        row.HasOnTarget ? (row.OnTarget ? "1" : "0") : string.Empty;

    sealed class Phase2EditModeExpectedCounts
    {
        public int SkippedMissingPlacementGroups { get; set; }
        public int ExtraLaunchOnlyGroupsMax { get; set; }
        public int SkippedCatalogNoPlacementGroup { get; set; }

        public static Phase2EditModeExpectedCounts Load(string path)
        {
            string json = File.ReadAllText(path);
            return new Phase2EditModeExpectedCounts
            {
                SkippedMissingPlacementGroups = ReadJsonInt(json, "skipped_missing_placement_groups"),
                ExtraLaunchOnlyGroupsMax = ReadJsonInt(json, "extra_launch_only_groups_max"),
                SkippedCatalogNoPlacementGroup = ReadJsonInt(json, "skipped_catalog_no_placement_group"),
            };
        }

        static int ReadJsonInt(string json, string key)
        {
            Match m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*(\\d+)");
            if (!m.Success)
                throw new InvalidDataException("phase2-editmode-expected-counts.json missing " + key);
            return int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        }
    }

    static int LaunchRowCompareByStableZipOrder(
        L2EffectSkillLaunchTable.LaunchRow a,
        L2EffectSkillLaunchTable.LaunchRow b)
    {
        float da = a.HasSpawnDelay ? a.SpawnDelay : 0f;
        float db = b.HasSpawnDelay ? b.SpawnDelay : 0f;
        int cmp = da.CompareTo(db);
        if (cmp != 0)
            return cmp;
        cmp = string.Compare(a.Bone ?? string.Empty, b.Bone ?? string.Empty, StringComparison.Ordinal);
        if (cmp != 0)
            return cmp;
        cmp = string.Compare(LaunchRowOnTargetRaw(a), LaunchRowOnTargetRaw(b), StringComparison.Ordinal);
        if (cmp != 0)
            return cmp;
        cmp = (a.HasAttachOn ? a.AttachOn : -1).CompareTo(b.HasAttachOn ? b.AttachOn : -1);
        return cmp != 0 ? cmp : string.Compare(a.EffectClass, b.EffectClass, StringComparison.Ordinal);
    }

    static SkillVisualAction FindAction(SkillVisualResolution r, string effectClass)
    {
        SkillVisualAction a = TryFindAction(r, effectClass);
        Assert.NotNull(a, "missing " + effectClass);
        return a;
    }

    static SkillVisualAction TryFindAction(SkillVisualResolution r, string effectClass)
    {
        if (r?.Actions == null)
            return null;
        for (int i = 0; i < r.Actions.Count; i++)
        {
            SkillVisualAction a = r.Actions[i];
            if (string.Equals(a.EffectClass, effectClass, StringComparison.OrdinalIgnoreCase))
                return a;
        }

        return null;
    }

    sealed class PlacementTable
    {
        public readonly List<PlacementRow> Rows = new List<PlacementRow>();

        public static PlacementTable Load(string path)
        {
            var table = new PlacementTable();
            string[] lines = File.ReadAllLines(path);
            int skillCol = -1;
            int phaseCol = -1;
            int effectCol = -1;
            int attachCol = -1;
            int boneCol = -1;
            int onTargetCol = -1;
            int spawnDelayCol = -1;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#", StringComparison.Ordinal))
                    continue;
                string[] cols = line.Split('\t');
                if (skillCol < 0)
                {
                    skillCol = IndexOf(cols, "skill_id");
                    phaseCol = IndexOf(cols, "phase");
                    effectCol = IndexOf(cols, "effect_class");
                    attachCol = IndexOf(cols, "attach_on_visual");
                    boneCol = IndexOf(cols, "attach_bone_name");
                    onTargetCol = IndexOf(cols, "b_spawn_on_target");
                    spawnDelayCol = IndexOfOptional(cols, "spawn_delay");
                    continue;
                }

                if (cols.Length <= skillCol)
                    continue;
                float spawnDelay = 0f;
                if (spawnDelayCol >= 0 && spawnDelayCol < cols.Length && cols[spawnDelayCol].Length > 0)
                    float.TryParse(cols[spawnDelayCol], NumberStyles.Float, CultureInfo.InvariantCulture, out spawnDelay);

                table.Rows.Add(new PlacementRow
                {
                    SkillId = int.Parse(cols[skillCol], CultureInfo.InvariantCulture),
                    Phase = cols[phaseCol],
                    EffectClass = cols[effectCol],
                    AttachOnVisual = int.Parse(cols[attachCol], CultureInfo.InvariantCulture),
                    Bone = boneCol >= 0 && boneCol < cols.Length ? cols[boneCol] : string.Empty,
                    OnTarget = ParseBool(cols[onTargetCol]),
                    OnTargetRaw = onTargetCol >= 0 && onTargetCol < cols.Length ? cols[onTargetCol] : string.Empty,
                    SpawnDelay = spawnDelay,
                });
            }

            return table;
        }

        static int IndexOf(string[] cols, string name)
        {
            int idx = IndexOfOptional(cols, name);
            if (idx < 0)
                Assert.Fail("missing column " + name);
            return idx;
        }

        static int IndexOfOptional(string[] cols, string name)
        {
            for (int i = 0; i < cols.Length; i++)
            {
                if (string.Equals(cols[i], name, StringComparison.Ordinal))
                    return i;
            }

            return -1;
        }

        static bool ParseBool(string text) =>
            string.Equals(text, "1", StringComparison.Ordinal) ||
            string.Equals(text, "true", StringComparison.OrdinalIgnoreCase);
    }

    sealed class PlacementRow
    {
        public int SkillId;
        public string Phase;
        public string EffectClass;
        public int AttachOnVisual;
        public string Bone;
        public bool OnTarget;
        public string OnTargetRaw;
        public float SpawnDelay;

        public static int CompareBySpawnDelay(PlacementRow a, PlacementRow b)
        {
            int cmp = a.SpawnDelay.CompareTo(b.SpawnDelay);
            return cmp != 0 ? cmp : string.Compare(a.EffectClass, b.EffectClass, StringComparison.Ordinal);
        }
    }
}