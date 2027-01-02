using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2311: skills whose step 3 table row is unresolved build their actions from the H5 LineageSkillEffect.u emitter
/// placement (docs/interlude-ref/skill-effects-h5-placement.tsv) through SkillVisualCatalog.
/// </summary>
public sealed class SkillVisualH5PlacementEditModeTests
{
    static bool Present(string assetKey)
    {
        return true;
    }

    static string Streaming(string file)
    {
        return File.ReadAllText(Path.Combine(Application.dataPath, "StreamingAssets", "Data", "Meta", "SkillVisual", file));
    }

    static string Docs(string file)
    {
        return File.ReadAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "interlude-ref", file)));
    }

    static SkillVisualCatalog Load(string table, string h5)
    {
        string error;
        SkillVisualCatalog catalog;
        bool ok = SkillVisualCatalog.TryParse(Docs("dats/skillgrp.tsv"), Docs("skills/skill-effect-placement.tsv"), table, h5, out catalog, out error);
        Assert.IsTrue(ok, error);
        return catalog;
    }

    static SkillVisualCatalog Load()
    {
        return Load(Streaming("skill-visual-table.txt"), Streaming("skill-effects-h5-placement.txt"));
    }

    static void AssertAction(
        SkillVisualAction a, string phase, string effect, int attachOn, bool onTarget, bool onMulti,
        bool relativeToCylinder, float offsetZ, CompositePartSpawnTiming timing, SkillVisualPartKind kind)
    {
        string at = "skill action " + phase + " " + effect;
        Assert.AreEqual(phase, a.Phase, at);
        Assert.AreEqual(effect, a.AssetKey, at);
        Assert.AreEqual(attachOn, a.AttachOn, at);
        Assert.AreEqual(onTarget, a.OnTarget, at);
        Assert.AreEqual(onMulti, a.OnMultiTarget, at);
        Assert.AreEqual(relativeToCylinder, a.RelativeToCylinder, at);
        Assert.AreEqual(0f, a.OffsetX, at);
        Assert.AreEqual(0f, a.OffsetY, at);
        Assert.AreEqual(offsetZ, a.OffsetZ, at);
        Assert.AreEqual(0f, a.Delay, at);
        Assert.AreEqual(timing, a.Timing, at);
        Assert.AreEqual(kind, a.Kind, at);
    }

    [Test]
    public void Triple_slash_1_plays_its_three_casting_emitters_from_l2_1_skill()
    {
        SkillVisualResolution r = Load().Resolve(1, 1, Present);
        Assert.AreEqual(SkillVisualStatus.Ready, r.Status);
        Assert.AreEqual(SkillVisualCatalog.SourceH5Placement, r.Source);
        Assert.AreEqual("l2_1_skill", r.VisualKey);
        Assert.AreEqual(3, r.Actions.Count);
        AssertAction(r.Actions[0], "casting", "at_fatal_strike_ca", 9, false, false, true, -1f, CompositePartSpawnTiming.Immediate, SkillVisualPartKind.Stationary);
        AssertAction(r.Actions[1], "casting", "s_u010_b", 2, false, false, false, 0f, CompositePartSpawnTiming.Immediate, SkillVisualPartKind.Stationary);
        AssertAction(r.Actions[2], "casting", "s_u010_b", 3, false, false, false, 0f, CompositePartSpawnTiming.Immediate, SkillVisualPartKind.Stationary);
        Assert.AreEqual(EffectAttachmentPoint.WeaponSocket, r.Actions[1].Attachment);
        Assert.AreEqual(EffectAttachmentPoint.LeftWeaponSocket, r.Actions[2].Attachment);
    }

    [Test]
    public void Power_strike_3_casts_on_the_right_hand_and_hits_the_target()
    {
        SkillVisualResolution r = Load().Resolve(3, 1, Present);
        Assert.AreEqual(SkillVisualStatus.Ready, r.Status);
        Assert.AreEqual(SkillVisualCatalog.SourceH5Placement, r.Source);
        Assert.AreEqual(2, r.Actions.Count);
        AssertAction(r.Actions[0], "casting", "s_u002_a", 2, false, false, false, 0f, CompositePartSpawnTiming.Immediate, SkillVisualPartKind.Stationary);
        // bSpawnOnTarget is not serialized on the shot emitter: the L2EffectEmitter default is true.
        AssertAction(r.Actions[1], "shot", "p_u002_a", 9, true, true, true, 0f, CompositePartSpawnTiming.OnAnimationShoot, SkillVisualPartKind.Impact);
        Assert.AreEqual(EffectAttachmentPoint.TargetOverHead, r.Actions[1].Attachment);
    }

    [Test]
    public void Mob_skill_5124_union_target_maps_like_shot_on_target_without_projectile()
    {
        SkillVisualResolution r = Load().Resolve(5124, 1, MobSkillUnresolvedVfx3050EditModeTests.HasPrefab);
        Assert.AreEqual(SkillVisualStatus.Ready, r.Status);
        Assert.AreEqual(SkillVisualCatalog.SourceH5Placement, r.Source);
        Assert.AreEqual("l2_5124_skill", r.VisualKey);
        Assert.AreEqual(1, r.Actions.Count);
        AssertAction(
            r.Actions[0],
            "union_target",
            "su_acumen_ta",
            9,
            true,
            true,
            true,
            0f,
            CompositePartSpawnTiming.OnAnimationShoot,
            SkillVisualPartKind.Impact);
        Assert.AreEqual(EffectAttachmentPoint.TargetCenter, r.Actions[0].Attachment);
    }

    static void AssertFlyingStorm(int skillId, string fly, string explosionSecond, bool secondMulti)
    {
        SkillVisualResolution r = Load().Resolve(skillId, 1, Present);
        Assert.AreEqual(SkillVisualStatus.Ready, r.Status, "skill " + skillId);
        Assert.AreEqual(SkillVisualCatalog.SourceH5Placement, r.Source, "skill " + skillId);
        Assert.AreEqual("l2_" + skillId + "_skill", r.VisualKey, "skill " + skillId);
        Assert.AreEqual(0.4f, r.FlyingTime, "skill " + skillId);
        int expected = explosionSecond == null ? 3 : 4;
        Assert.AreEqual(expected, r.Actions.Count, "skill " + skillId);
        AssertAction(r.Actions[0], "casting", "at_fatal_strike_ca", 9, false, false, true, -1f, CompositePartSpawnTiming.Immediate, SkillVisualPartKind.Stationary);
        AssertAction(r.Actions[1], "shot", fly, 0, false, false, false, 0f, CompositePartSpawnTiming.OnAnimationShoot, SkillVisualPartKind.Projectile);
        AssertAction(r.Actions[2], "explosion", explosionSecond == null ? "at_sonic_blast_ta" : "m_u006_d", 9, true, false, true, 0f, CompositePartSpawnTiming.OnHitCollider, SkillVisualPartKind.Impact);
        if (explosionSecond != null)
            AssertAction(r.Actions[3], "explosion", explosionSecond, 9, true, secondMulti, true, 0f, CompositePartSpawnTiming.OnHitCollider, SkillVisualPartKind.Impact);
        Assert.AreEqual(EffectAttachmentPoint.WorldHitPoint, r.Actions[2].Attachment, "skill " + skillId);
    }

    [Test]
    public void Sonic_storm_7_flies_at_sonic_blast_fl_and_explodes_on_hit()
    {
        AssertFlyingStorm(7, "at_sonic_blast_fl", "at_sonic_blast_ta", true);
    }

    [Test]
    public void Force_storm_35_flies_m_u000_c_and_explodes_m_u006_d_and_m_u006_e()
    {
        AssertFlyingStorm(35, "m_u000_c", "m_u006_e", true);
    }

    [Test]
    public void Force_blaster_54_flies_m_u006_c_and_explodes_at_sonic_blast_ta()
    {
        AssertFlyingStorm(54, "m_u006_c", null, false);
    }

    [Test]
    public void Every_unresolved_row_resolves_from_h5_placement_or_throws_naming_the_skill_and_the_dump()
    {
        SkillVisualCatalog catalog = Load();
        var unresolved = new List<int>();
        foreach (string line in Streaming("skill-visual-table.txt").Split('\n'))
        {
            string[] cols = line.TrimEnd('\r').Split('\t');
            int id;
            if (cols.Length > 1 && cols[1] == "unresolved" && int.TryParse(cols[0], out id))
                unresolved.Add(id);
        }

        int fromH5 = 0;
        var unresolvedMissingH5 = new List<int>();
        foreach (int id in unresolved)
        {
            SkillVisualResolution r = catalog.Resolve(id, 1, Present);
            if (r.Status == SkillVisualStatus.Unresolved)
            {
                unresolvedMissingH5.Add(id);
                Assert.AreEqual(SkillVisualCatalog.SourceTable, r.Source, "skill " + id);
                Assert.Greater(r.MissingAssets.Count, 0, "skill " + id);
                continue;
            }

            if (r.Source == SkillVisualCatalog.SourceH5Placement)
            {
                fromH5++;
                Assert.AreNotEqual(SkillVisualStatus.Unresolved, r.Status, "skill " + id);
                Assert.Greater(r.Actions.Count + r.MissingAssets.Count, 0, "skill " + id);
            }
            else
            {
                // Rows that never reach step 3: the skill has its own skill.usk visual.
                Assert.AreEqual(SkillVisualCatalog.SourceUsk, r.Source, "skill " + id);
            }
        }

        CollectionAssert.AreEquivalent(new[] { 4144, 4159 }, unresolvedMissingH5,
            "H5 desc 4614/4159 classes absent from LineageSkillEffect.u resolve Unresolved, not throw");
        Assert.AreEqual(388, fromH5, "unresolved rows resolved from H5 placement");
    }

    [Test]
    public void Unresolved_row_whose_h5_class_has_no_placement_returns_unresolved_naming_the_skill_and_the_dump()
    {
        string h5 = Streaming("skill-effects-h5-placement.txt");
        var kept = new List<string>();
        foreach (string line in h5.Split('\n'))
        {
            if (!line.StartsWith("l2_7_skill\t", StringComparison.Ordinal))
                kept.Add(line);
        }

        Assert.Less(kept.Count, h5.Split('\n').Length, "precondition: l2_7_skill rows removed");
        SkillVisualCatalog catalog = Load(Streaming("skill-visual-table.txt"), string.Join("\n", kept));
        SkillVisualResolution r = catalog.Resolve(7, 1, Present);
        Assert.AreEqual(SkillVisualStatus.Unresolved, r.Status);
        StringAssert.Contains("l2_7_skill", string.Join(";", r.MissingAssets));
        StringAssert.Contains(SkillVisualCatalog.H5PlacementPath, string.Join(";", r.MissingAssets));

        // Other unresolved rows still resolve from their own class.
        Assert.AreEqual(SkillVisualCatalog.SourceH5Placement, catalog.Resolve(35, 1, Present).Source);
    }

    [Test]
    public void Runtime_h5_placement_copy_matches_the_docs_dump()
    {
        Assert.AreEqual(Docs("skill-effects-h5-placement.tsv").Replace("\r\n", "\n"), Streaming("skill-effects-h5-placement.txt").Replace("\r\n", "\n"));
    }
}
