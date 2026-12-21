using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using UnityEngine;

public sealed class MeleeCombatTiming2540EditModeTests
{
    [SetUp]
    public void SetUp()
    {
        CombatDiag.LogToConsole = false;
        CombatDiag.Enabled = true;
    }

    [TearDown]
    public void TearDown()
    {
        CombatDiag.Enabled = false;
        CombatDiag.LogToConsole = true;
    }

    [Test]
    public void ResolvePAtkSpdValues_prefers_live_pAtkSpd_over_stale_char_select_base()
    {
        // Zone V2 updates Stats.PAtkSpd while CharSelectedDto seeds BasePAtkSpeed = 300.
        Assert.That(AttackTimingHelper.ResolvePAtkSpdValues(325, 300f), Is.EqualTo(325f));
        Assert.That(AttackTimingHelper.ResolvePAtkSpdValues(379, 300f), Is.EqualTo(379f));
        Assert.That(AttackTimingHelper.ResolvePAtkSpdValues(433, 300f), Is.EqualTo(433f));
        Assert.That(AttackTimingHelper.ResolvePAtkSpdValues(505, 300f), Is.EqualTo(505f));
    }

    [Test]
    public void ResolvePAtkSpdValues_falls_back_to_base_then_default_333()
    {
        Assert.That(AttackTimingHelper.ResolvePAtkSpdValues(0, 300f), Is.EqualTo(300f));
        Assert.That(AttackTimingHelper.ResolvePAtkSpdValues(1, 280f), Is.EqualTo(280f));
        Assert.That(AttackTimingHelper.ResolvePAtkSpdValues(0, 0f), Is.EqualTo(333f));
    }

    [TestCase(1.75f, 325, 1538.46f, 1.1375f, TestName = "MOrc_DualFist_TrainingGloves_325")]
    [TestCase(1.875f, 379, 1319.26f, 1.42125f, TestName = "MOrc_1HS_ShortSword_379")]
    [TestCase(1.875f, 325, 1538.46f, 1.21875f, TestName = "MOrc_2HS_Sword_325")]
    [TestCase(1.875f, 505, 990.10f, 1.89375f, TestName = "MOrc_1HS_Haste_505")]
    public void ComputeLinearPAtkSpeed_matches_server_cycle_duration(
        float clipLengthSec,
        int serverPAtkSpd,
        float expectedCycleMs,
        float expectedRate)
    {
        float resolvedPAtkSpd = AttackTimingHelper.ResolvePAtkSpdValues(serverPAtkSpd, 300f);
        float cycleMs = CalcBaseParam.CalculateTimeL2j(resolvedPAtkSpd);
        float rate = AttackTimingHelper.ComputeLinearPAtkSpeed(clipLengthSec, cycleMs);
        float effectiveMs = (clipLengthSec / rate) * 1000f;

        Assert.That(cycleMs, Is.EqualTo(expectedCycleMs).Within(0.5f));
        Assert.That(rate, Is.EqualTo(expectedRate).Within(0.002f));
        Assert.That(effectiveMs, Is.EqualTo(cycleMs).Within(0.5f));
    }

    [Test]
    public void MOrc_interlude_attack_notifies_match_dualfist_two_hit_and_sword_one_hit_timing()
    {
        string tsvPath = Path.Combine(
            Application.streamingAssetsPath,
            "Data", "Meta", "AnimNotifies", "anim-sequence-notifies.tsv");
        Assert.That(File.Exists(tsvPath), Is.True, "Missing anim-sequence-notifies.tsv at " + tsvPath);

        var shotsBySeq = new Dictionary<string, List<float>>(StringComparer.Ordinal);
        string[] lines = File.ReadAllLines(tsvPath);
        for (int i = 1; i < lines.Length; i++)
        {
            string[] cols = lines[i].Split('	');
            if (cols.Length < 5)
                continue;
            if (cols[0] != "Orc" || cols[1] != "MOrc_anim")
                continue;
            if (cols[4] != MeleeHitClockRules.AttackShotClass)
                continue;

            string seq = cols[2];
            if (!float.TryParse(cols[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float t))
                continue;

            if (!shotsBySeq.TryGetValue(seq, out List<float> list))
            {
                list = new List<float>();
                shotsBySeq[seq] = list;
            }
            list.Add(t);
        }

        string[] handSeqs = { "Atk01_Hand_MOrc", "Atk02_Hand_MOrc", "Atk03_Hand_MOrc" };
        for (int i = 0; i < handSeqs.Length; i++)
        {
            string seq = handSeqs[i];
            Assert.That(shotsBySeq.ContainsKey(seq), Is.True, "Missing AttackShot rows for " + seq);
            List<float> times = shotsBySeq[seq];
            times.Sort();
            Assert.That(times.Count, Is.EqualTo(2), seq + " must have 2 AttackShot notifies for DualFist 2-hit swings");
            Assert.That(times[0], Is.InRange(0.20f, 0.35f), seq + " first hit notify out of DualFist window");
            Assert.That(times[1], Is.InRange(0.55f, 0.65f), seq + " second hit notify out of DualFist window");
        }

        string[] swordSeqs =
        {
            "Atk01_1HS_MOrc", "Atk02_1HS_MOrc", "Atk03_1HS_MOrc",
            "Atk01_2HS_MOrc", "Atk02_2HS_MOrc", "Atk03_2HS_MOrc"
        };
        for (int i = 0; i < swordSeqs.Length; i++)
        {
            string seq = swordSeqs[i];
            Assert.That(shotsBySeq.ContainsKey(seq), Is.True, "Missing AttackShot row for " + seq);
            List<float> times = shotsBySeq[seq];
            Assert.That(times.Count, Is.EqualTo(1), seq + " must have 1 AttackShot notify for single-hit sword swings");
            Assert.That(times[0], Is.InRange(0.40f, 0.55f), seq + " hit notify out of sword window");
        }
    }

    [Test]
    public void FormatMeleeAttackPacketFields_includes_patkspd_sources_and_weapon_type()
    {
        string fields = CombatDiag.FormatMeleeAttackPacketFields(
            swing: 3,
            targetId: 777,
            hitCount: 2,
            soulshot: true,
            pAtkSpd: 379f,
            cycleMs: 1319f,
            weaponSuffix: "1HS",
            handness: 1,
            statsPAtkSpd: 379,
            basePAtkSpd: 300f,
            weaponType: "sword");

        Assert.That(fields, Does.Contain("weapon=1HS"));
        Assert.That(fields, Does.Contain("handness=1"));
        Assert.That(fields, Does.Contain("weaponType=sword"));
        Assert.That(fields, Does.Contain("swing=3"));
        Assert.That(fields, Does.Contain("tgt=777"));
        Assert.That(fields, Does.Contain("hits=2"));
        Assert.That(fields, Does.Contain("ss=1"));
        Assert.That(fields, Does.Contain("pAtkSpd=379"));
        Assert.That(fields, Does.Contain("statsPAtkSpd=379"));
        Assert.That(fields, Does.Contain("basePAtkSpd=300"));
        Assert.That(fields, Does.Contain("cycleMs=1319"));
        Assert.That(fields, Does.Contain("dPktMs=0.0"));
    }

    [Test]
    public void FormatMeleeAnimEndFields_includes_drift_and_norm()
    {
        string fields = CombatDiag.FormatMeleeAnimEndFields(
            animName: "jatk01_hand",
            elapsedMs: 1542.5f,
            cycleMs: 1538.5f,
            animNorm: 0.992f,
            reason: "cycle-end",
            weaponSuffix: "hand",
            handness: 7);

        Assert.That(fields, Does.Contain("weapon=hand"));
        Assert.That(fields, Does.Contain("handness=7"));
        Assert.That(fields, Does.Contain("anim=jatk01_hand"));
        Assert.That(fields, Does.Contain("elapsedMs=1542.5"));
        Assert.That(fields, Does.Contain("cycleMs=1538.5"));
        Assert.That(fields, Does.Contain("driftMs=4.0"));
        Assert.That(fields, Does.Contain("animNorm=0.992"));
        Assert.That(fields, Does.Contain("reason=cycle-end"));
    }

    [Test]
    public void Diag_move_to_attack_and_anim_end_do_not_throw()
    {
        Assert.DoesNotThrow(() =>
        {
            CombatDiag.MeleeChaseHalt(101, "halt-for-attack", "hand", 7, fromState: "RUNNING");
            CombatDiag.MeleeAnimEnd(101, "jatk01_hand", 1540f, 1538f, 0.99f, "cycle-end", "hand", 7);
        });
    }
}
