using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// The release instant of a magic cast is the original AnimNotify_AttackShot of the MagicShot sequence
/// (about a third into the clip for every body). It used to resolve to 0 for every non-SpAtk clip, so the
/// shot was planned at the END of the clip and the body went idle before the cast completed.
/// </summary>
public sealed class MagicShotEventEditModeTests
{
    static void LoadProductionNotifyTable()
    {
        // The production load path: the shipped notify table from StreamingAssets, through LoadFrom (which replaces the table).
        string path = Path.Combine(Application.streamingAssetsPath, AnimNotifyTable.RelativePath);
        AnimNotifyTable.TextOverride = null;
        AnimNotifyTable.ErrorLogged = null;
        AnimNotifyTable.LoadFrom(File.ReadAllText(path), path);
        Assert.IsTrue(AnimNotifyTable.IsLoaded, AnimNotifyTable.LoadError);
    }

    [SetUp]
    public void LoadTable() => LoadProductionNotifyTable();

    [Test]
    public void MagicShot_AttackShot_comes_from_the_original_notify_table_for_every_body()
    {
        // MMagic_anim / MagicShot_MMagic: AnimNotify_AttackShot at 0.326086968 of the sequence.
        Assert.AreEqual(0.326086968f * 1.875f,
            SkillAnimationDatabase.OfficialAttackShotSeconds("MagicShot", "MMagic", 1.875f), 0.0005f);
        // MShaman_anim / MagicShot_Mshaman (case differs in the original): 0.447826087.
        Assert.AreEqual(0.447826087f * 2f,
            SkillAnimationDatabase.OfficialAttackShotSeconds("MagicShot", "MShaman", 2f), 0.0005f);
        // FFighter CastMid carries its own AttackShot at 0.836363614.
        Assert.AreEqual(0.836363614f * 1.5f,
            SkillAnimationDatabase.OfficialAttackShotSeconds("CastMid", "FFighter", 1.5f), 0.0005f);
    }

    [Test]
    public void A_sequence_without_AttackShot_or_an_unknown_state_is_zero()
    {
        Assert.AreEqual(0f, SkillAnimationDatabase.OfficialAttackShotSeconds("CastEnd", "MMagic", 1f));
        Assert.AreEqual(0f, SkillAnimationDatabase.OfficialAttackShotSeconds("NoSuchState", "MMagic", 1f));
        Assert.AreEqual(0f, SkillAnimationDatabase.OfficialAttackShotSeconds("MagicShot", "MMagic", 0f));
    }

    [Test]
    public void Release_is_pinned_to_hit_minus_flight_and_the_follow_through_plays_after_it()
    {
        // Wind Strike trace: hit 4000 ms, flight 400 ms, MMagic CastMid/CastEnd/MagicShot = 2.25/0.125/1.875 s.
        float shotEvent = SkillAnimationDatabase.OfficialAttackShotSeconds("MagicShot", "MMagic", 1.875f);
        var cast = new MagicCastData();
        cast.SkillId = 1177;
        SkillPlanTiming timing = new SkillPlanTiming(4000, 400f, SkillPlanPhaseLength.Clips(new[] { 2.25f, 0.125f, 1.875f }), shotEvent, 2, false, 99, 0);
        cast.Setup(timing, false);

        Assert.AreEqual(3.6f, cast.AnimationShotAtSeconds, 0.02f);
        // Everything after the AttackShot frame (about two thirds of the clip) is follow-through.
        // The shot wall lives on the plan timing (#2178): MagicCastData no longer carries a copy of it.
        float followThrough = timing.Cast.PhaseWallShotSeconds - cast.AnimationShotAtSeconds;
        Assert.Greater(followThrough, 0.5f);
        Assert.Less(followThrough, 1.5f);
    }
}
