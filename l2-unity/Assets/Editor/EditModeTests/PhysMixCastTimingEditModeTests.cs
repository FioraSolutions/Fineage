using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Targeted PHYS Mix and self skills share MagicCastData. A missing SpAtk take is an error,
/// not a Player_Basic SpAtk01 swing.
/// </summary>
public sealed class PhysMixCastTimingEditModeTests
{
    [OneTimeSetUp]
    public void LoadAnimCatalog()
    {
        AnimTweenTable.Instance.Initialize();
        InterludeAnimResourceTakeTable.EnsureLoaded();
    }

    [Test]
    public void Sonic_blaster_mix_pins_shot_to_server_hit()
    {
        var cast = new MagicCastData();
        cast.SkillId = 6;
        // style 10 is Mix06 (skillgrp). Shot time is inside the loaded clip; the pin
        // moves that frame onto HitTime when nothing is flying.
        var timing = new SkillPlanTiming(1596, 0f, SkillPlanPhaseLength.Clips(new[] { 0.8f }), 0.44f, 10, true, 99, 0);
        cast.Setup(timing, false);

        Assert.AreEqual(6, cast.SkillId);
        Assert.AreEqual(1.596f, cast.HitTime, 0.001f);
        Assert.AreEqual(1.596f, cast.serverTimeToShoot, 0.001f);
        Assert.AreEqual(1.596f, cast.AnimationShotAtSeconds, 0.05f);
        Assert.Greater(timing.Cast.Speeds.Mid, 0f);
        Assert.AreEqual(timing.Cast.Speeds.Mid, timing.Cast.Speeds.ForState(0), 0.0001f);
    }

    [Test]
    public void Three_phase_mix_maps_each_swing_onto_its_cast_speed()
    {
        var cast = new MagicCastData();
        cast.SkillId = 1;
        var timing = new SkillPlanTiming(1733, 0f, SkillPlanPhaseLength.Clips(new[] { 0.7f, 0.65f, 0.8f }), 0.4f, 9, true, 50, 0);
        cast.Setup(timing, false);
        CastPhaseSpeeds speeds = timing.Cast.Speeds;

        Assert.AreEqual(1.733f, cast.HitTime, 0.001f);
        Assert.AreEqual(1.733f, cast.AnimationShotAtSeconds, 0.05f);
        Assert.AreEqual(speeds.Mid, speeds.ForState(0), 0.0001f);
        Assert.AreEqual(speeds.End, speeds.ForState(1), 0.0001f);
        Assert.AreEqual(speeds.Shot, speeds.ForState(2), 0.0001f);
        Assert.AreNotEqual(speeds.Mid, speeds.Shot);
    }

    [Test]
    public void Catalog_loads_skill6_SpAtk18_and_skill5_phases_for_MFighter_dual()
    {
        var table = new SkillgrpTable();
        table.Initialize();
        SkillgrpTable.Bind(table);

        AssertCatalogClip(6, "SpAtk18_Dual_MFighter");
        AssertCatalogClip(5, "SpAtk07_Dual_MFighter", "SpAtk12_Dual_MFighter", "SpAtk21_Dual_MFighter");
    }

    static void AssertCatalogClip(int skillId, params string[] takes)
    {
        string[] stems = SkillAnimationResolver.GetSpAtkPhaseStems(skillId, 1);
        Assert.IsNotNull(stems, "skillId=" + skillId);
        Assert.AreEqual(takes.Length, stems.Length, "skillId=" + skillId);

        for (int i = 0; i < takes.Length; i++)
        {
            string state = stems[i] + "_dual";
            Assert.IsTrue(
                SkillAnimationDatabase.TryGetSpAtkCombatResourcePath(state, "MFighter", out string resourcesPath),
                state);
            Assert.That(resourcesPath, Does.Contain("MFighter_m000_b.ao_" + takes[i]));

            string query = InterludeAnimationClipResolver.BuildPlayerSpAtkQuery(
                int.Parse(stems[i].Substring(5), System.Globalization.CultureInfo.InvariantCulture),
                "dual",
                "MFighter");
            Assert.IsTrue(
                AnimTweenTable.Instance.TryResolveExactSequence("MFighter_anim", query, out string sequence),
                query);
            string catalogTake = InterludeAnimResourceTakeTable.ResourcesTakeName("MFighter_anim", sequence);
            Assert.AreEqual(takes[i], catalogTake, "skillId=" + skillId + " " + query);

            AnimationClip clip = SkillAnimationDatabase.GetSpAtkCombatClip(state, "MFighter");
            Assert.IsNotNull(clip, resourcesPath);
            Assert.That(clip.name, Does.Contain(takes[i]));
            Assert.IsFalse(clip.name.IndexOf("SpAtk01", StringComparison.OrdinalIgnoreCase) >= 0, clip.name);
        }
    }

    [Test]
    public void Missing_dual_spatk_does_not_substitute_1hs()
    {
        const string state = "SpAtk18_dual";
        const string race = "MFighter";
        bool clipOnDisk = File.Exists(Path.Combine(
            Application.dataPath,
            "Resources/Data/Animations/Fighter/MFighter/Clips/MFighter_m000_b.ao_SpAtk18_Dual_MFighter.anim"));
        if (!clipOnDisk)
        {
            LogAssert.Expect(
                LogType.Error,
                new Regex("skillId=1801.*race=MFighter.*weapon=dual.*expectedClipStem=SpAtk18_Dual.*path=Resources/"));
        }

        string resolved = SkillAnimationResolver.ResolveCombatPhase(state,
            race,
            1801,
            hasState => hasState.EndsWith("_1HS", StringComparison.Ordinal), new SkillAnimationMissLog(new UnityConsoleMissSink())).StateName;

        Assert.AreEqual(state, resolved);
        Assert.IsFalse(resolved.EndsWith("_1HS", StringComparison.Ordinal));
        Assert.IsTrue(SkillAnimationResolver.IsCombatBodyState(state));
        Assert.IsFalse(SkillAnimationResolver.IsCombatBodyState("CastMid"));
    }

    [Test]
    public void SpAtk06_hand_mapping_is_logged_when_the_gesture_clip_exists()
    {
        string hand = Path.Combine(
            Application.dataPath,
            "Resources/Data/Animations/Fighter/MFighter/Clips/MFighter_m000_b.ao_SpAtk06_Hand_MFighter.anim");
        if (!File.Exists(hand))
        {
            Assert.Ignore("SpAtk06_Hand clip is not in this tree");
            return;
        }

        LogAssert.Expect(
            LogType.Log,
            new Regex("shared hand gesture skillId=8.*from=SpAtk06_dual.*to=SpAtk06_hand"));
        string resolved = SkillAnimationResolver.ResolveCombatPhase("SpAtk06_dual",
            "MFighter",
            8,
            _ => false, new SkillAnimationMissLog(new UnityConsoleMissSink())).StateName;
        Assert.AreEqual("SpAtk06_hand", resolved);
    }

    [Test]
    public void Skillsoundgrp_columns_match_the_interlude_dat()
    {
        string tsvPath = Path.GetFullPath(Path.Combine(
            Application.dataPath, "..", "docs", "interlude-ref", "dats", "skillsoundgrp.tsv"));
        string jsonPath = Path.Combine(Application.dataPath, "Resources/Data/SkillSoundGrp.json");
        Assert.IsTrue(File.Exists(tsvPath), tsvPath);
        Assert.IsTrue(File.Exists(jsonPath), jsonPath);
        string tsv = File.ReadAllText(tsvPath);
        string json = File.ReadAllText(jsonPath);
        int[] ids = { 1, 5, 6, 8, 261, 1177 };
        for (int i = 0; i < ids.Length; i++)
        {
            string row = FindSoundRow(tsv, ids[i]);
            string[] cols = row.Split('\t');
            Assert.GreaterOrEqual(cols.Length, 5, row);
            string slice = JsonSlice(json, ids[i]);
            Assert.That(slice, Does.Contain("\"cast\":\"" + Stem(cols[2]) + "\""));
            Assert.That(slice, Does.Contain("\"shot\":\"" + Stem(cols[3]) + "\""));
            string explode = Stem(cols[4]);
            if (explode.Length > 0)
                Assert.That(slice, Does.Contain("\"explode\":\"" + explode + "\""));
        }
    }

    [Test]
    public void Zero_flying_time_on_a_flying_shot_is_a_missing_field()
    {
        const string desc =
            "skill_id\tlevel\tdesc\n" +
            "6\t1\t\n" +
            "99\t1\t\n" +
            "1177\t1\tskill.el.1177\n";
        const string usk =
            "skill_id\tclass\tflying\tphase\teffect\n" +
            "99\tskill.xx.99\t0\tshot\tat_example_fl\n" +
            "1177\tskill.el.1177\t0.4\tshot\tel_wind_strike_fl\n";

        string error;
        Assert.IsTrue(SkillVisualCatalog.TryParse(
            desc,
            usk,
            "skill_id\tbinding\tvisual_key\th5_effects\tsource\n" +
            "6\tnone\t\t\tSkillgrp.dat:desc=(empty)\n" +
            "99\tnone\t\t\tSkillgrp.dat:desc=(empty)\n",
            "class\tflying_time\tphase\teffect_class\tattach_on\tattach_bone_name\tb_spawn_on_target\t" +
            "b_on_multi_target\tb_relative_to_cylinder\toffset_x\toffset_y\toffset_z\tscale_size\tspawn_delay\tb_absolute\teffect_super\n" +
            "l2_0_skill\t\t\t\t\t\t\t\t\t\t\t\t\t\t\t\n",
            out SkillVisualCatalog catalog,
            out error), error);

        SkillVisualResolution blaster = catalog.Resolve(6, 1, _ => true);
        Assert.AreEqual(SkillVisualStatus.None, blaster.Status);
        Assert.IsFalse(catalog.HasOfficialFlyingPart(6));

        SkillVisualResolution broken = catalog.Resolve(99, 1, _ => true);
        Assert.AreEqual(SkillVisualStatus.Missing, broken.Status);
        Assert.IsTrue(catalog.HasOfficialFlyingPart(99));
        Assert.AreEqual(0, broken.Actions.Count);
        CollectionAssert.Contains(broken.MissingAssets, "phase:shot missing field=FlyingTime effect=at_example_fl");

        SkillVisualResolution wind = catalog.Resolve(1177, 1, _ => true);
        Assert.AreEqual(SkillVisualStatus.Ready, wind.Status);
        Assert.AreEqual(0.4f, wind.FlyingTime, 0.0001f);
        Assert.AreEqual(1, wind.Actions.Count);
        Assert.AreEqual(SkillVisualPartKind.Projectile, wind.Actions[0].Kind);
    }

    static string FindSoundRow(string tsv, int skillId)
    {
        string prefix = skillId + "\t1\t";
        int at = tsv.IndexOf("\n" + prefix, StringComparison.Ordinal);
        if (at < 0 && tsv.StartsWith(prefix, StringComparison.Ordinal))
            at = -1;
        else if (at >= 0)
            at += 1;
        Assert.GreaterOrEqual(at, 0, "skillsoundgrp row " + skillId);
        int end = tsv.IndexOf('\n', at);
        return end < 0 ? tsv.Substring(at) : tsv.Substring(at, end - at);
    }

    static string JsonSlice(string json, int skillId)
    {
        string key = "\"skillId\":" + skillId + ",\"level\":1,";
        int at = json.IndexOf(key, StringComparison.Ordinal);
        Assert.GreaterOrEqual(at, 0, key);
        int len = Math.Min(480, json.Length - at);
        return json.Substring(at, len);
    }

    static string Stem(string token)
    {
        if (string.IsNullOrEmpty(token))
            return string.Empty;
        int dot = token.LastIndexOf('.');
        return dot >= 0 ? token.Substring(dot + 1) : token;
    }
}
