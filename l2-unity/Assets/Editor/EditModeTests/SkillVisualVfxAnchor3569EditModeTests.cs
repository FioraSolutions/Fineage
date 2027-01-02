using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Refs #3569: systemic Interlude LineageEffect.u / skill-effect-placement attach_on, bone, and trail semantics.
/// </summary>
public sealed class SkillVisualVfxAnchor3569EditModeTests
{
    const string PlacementRelative = "docs/interlude-ref/skills/skill-effect-placement.tsv";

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
    public void Launch_table_attach_on_matches_placement_launch_index_for_interlude_keys()
    {
        PlacementTable table = PlacementTable.Load(DocsPath(PlacementRelative));
        Assert.IsTrue(L2EffectSkillLaunchTable.TryLoad(out string loadError), loadError ?? "launch table");

        var mismatches = new List<string>();
        foreach (PlacementRow row in table.Rows)
        {
            string launchPhase = ToLaunchPhase(row.Phase);
            string effectFull = SkillEffectPlacementLaunchLookup.NormalizeEffectClass(row.EffectClass);
            if (!SkillEffectPlacementLaunchLookup.TryGet(row.SkillId, launchPhase, effectFull, out SkillEffectPlacementLaunchLookup.Entry expected))
                continue;

            L2EffectSkillLaunchTable.LaunchRow launch = null;
            foreach (L2EffectSkillLaunchTable.LaunchRow candidate in L2EffectSkillLaunchTable.LoadedRows)
            {
                if (candidate.SkillId != row.SkillId ||
                    !string.Equals(candidate.Phase, launchPhase, StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(
                        SkillEffectPlacementLaunchLookup.NormalizeEffectClass(candidate.EffectClass),
                        effectFull,
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                launch = candidate;
                break;
            }

            if (launch == null)
                continue;

            if (!launch.HasAttachOn || launch.AttachOn != expected.AttachOn)
            {
                mismatches.Add(
                    "skill=" + row.SkillId +
                    " phase=" + launchPhase +
                    " effect=" + row.EffectClass +
                    " launch attach=" + (launch.HasAttachOn ? launch.AttachOn.ToString(CultureInfo.InvariantCulture) : "<unset>") +
                    " placement=" + expected.AttachOn);
            }
        }

        Assert.IsEmpty(
            mismatches,
            "launch table vs placement launch index attach_on (" + mismatches.Count + "):\n" +
            string.Join("\n", mismatches));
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
    public void Generator_and_runtime_agree_on_every_attach_on_nine_launch_row()
    {
        Assert.IsTrue(L2EffectSkillLaunchTable.TryLoad(out string loadError), loadError ?? "launch table");

        int examined = 0;
        int allowlistedSkips = 0;
        var mismatches = new List<string>();
        var unknownOverrides = new List<string>();

        foreach (L2EffectSkillLaunchTable.LaunchRow row in L2EffectSkillLaunchTable.LoadedRows)
        {
            if (!row.HasAttachOn || row.AttachOn != 9)
                continue;

            examined++;
            string shortClass = ShortLaunchEffectClass(row.EffectClass);
            bool onTarget = LaunchRowDefaultsOnTarget(row);
            string runtimePhase = SkillVisualAttachOnRules.NormalizeLaunchPhase(row.Phase);
            EffectAttachmentPoint runtime = SkillVisualAttachOnRules.ResolveAttachOnNineTrail(
                runtimePhase,
                shortClass,
                onTarget,
                row.SkillId);
            EffectAttachmentPoint generator = L2EffectSkillLaunchTable.ResolveGeneratorSpawnAttachment(row);

            if (IsGeneratorAttachOverride(shortClass))
            {
                allowlistedSkips++;
                continue;
            }

            if (L2EffectGeneratorAssetOverrides.TryGetAttachmentOverride(shortClass, out EffectAttachmentPoint ovr) &&
                generator == ovr &&
                generator != runtime)
            {
                unknownOverrides.Add(
                    "effect=" + shortClass +
                    " generator=" + generator +
                    " runtime=" + runtime +
                    " (add to GeneratorAttachOverrideAllowlist if intentional)");
                continue;
            }

            if (generator != runtime)
            {
                mismatches.Add(
                    "skill=" + row.SkillId +
                    " phase=" + row.Phase +
                    " effect=" + shortClass +
                    " on_target=" + onTarget +
                    " generator=" + generator +
                    " runtime=" + runtime);
            }
        }

        Assert.Greater(examined, 0, "expected attach_on=9 rows in skill-effects.tsv");
        Assert.Greater(allowlistedSkips, 0, "allowlist should cover known generator overrides");
        Assert.IsEmpty(
            unknownOverrides,
            "generator attach overrides not in allowlist:\n" + string.Join("\n", unknownOverrides));
        Assert.IsEmpty(
            mismatches,
            "attach_on=9 generator/runtime mismatches (" + mismatches.Count + " of " + examined + ", " +
            allowlistedSkips + " allowlisted):\n" + string.Join("\n", mismatches));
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
            Object.DestroyImmediate(root);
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
                    continue;
                }

                if (cols.Length <= skillCol)
                    continue;
                table.Rows.Add(new PlacementRow
                {
                    SkillId = int.Parse(cols[skillCol], CultureInfo.InvariantCulture),
                    Phase = cols[phaseCol],
                    EffectClass = cols[effectCol],
                    AttachOnVisual = int.Parse(cols[attachCol], CultureInfo.InvariantCulture),
                    Bone = boneCol >= 0 && boneCol < cols.Length ? cols[boneCol] : string.Empty,
                    OnTarget = ParseBool(cols[onTargetCol]),
                });
            }

            return table;
        }

        static int IndexOf(string[] cols, string name)
        {
            for (int i = 0; i < cols.Length; i++)
            {
                if (string.Equals(cols[i], name, StringComparison.Ordinal))
                    return i;
            }

            Assert.Fail("missing column " + name);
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
    }
}