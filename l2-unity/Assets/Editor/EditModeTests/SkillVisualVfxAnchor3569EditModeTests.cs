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

    static readonly (int SkillId, string EffectClass, EffectAttachmentPoint Expected)[] AttachNineTaSamples =
    {
        (264, "ph_song_of_earth_ta", EffectAttachmentPoint.TargetCenter),
        (1040, "wh_shield_ta", EffectAttachmentPoint.TargetCenter),
        (3, "p_u002_a", EffectAttachmentPoint.TargetOverHead),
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
    public void Npcgrp_attack_effect_shares_overhead_rule_with_power_strike_puff()
    {
        Assert.AreEqual(
            EffectAttachmentPoint.TargetOverHead,
            NpcgrpAttackEffectPresentationRules.AttachmentPoint);
        Assert.AreEqual(
            SkillVisualAttachOnRules.RetailOverheadAggroPuffClass,
            "p_u002_a");
    }

    [Test]
    public void Generator_and_runtime_attach_nine_trail_agree_on_launch_phases()
    {
        foreach ((string launchPhase, string effectClass, bool onTarget, string socket, EffectAttachmentPoint expected) in new[]
                 {
                     ("ShotAction", "el_wind_strike_pr", true, null, EffectAttachmentPoint.TargetTrail),
                     ("CastingAction", "ph_song_of_earth_ta", true, null, EffectAttachmentPoint.TargetCenter),
                     ("CastingAction", "ph_dance_of_warrior_ta", true, SkillEffectPlacementFineageSockets.WeaponTrail, EffectAttachmentPoint.TargetTrail),
                     ("ExplosionAction", "el_wind_strike_ta", true, null, EffectAttachmentPoint.TargetCenter),
                     ("ShotAction", "wh_shield_ta", false, null, EffectAttachmentPoint.CasterCenter),
                 })
        {
            string runtimePhase = SkillVisualAttachOnRules.NormalizeLaunchPhase(launchPhase);
            EffectAttachmentPoint point = SkillVisualAttachOnRules.ResolveAttachOnNineTrail(
                runtimePhase,
                effectClass,
                onTarget,
                socket);
            Assert.AreEqual(expected, point, launchPhase + " " + effectClass);
        }

        Assert.AreEqual(
            EffectAttachmentPoint.TargetTrail,
            SkillVisualAttachOnRules.ResolveAttachOnNineTrail(
                "casting",
                "ph_dance_of_warrior_ta",
                onTarget: true,
                skillId: 271));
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