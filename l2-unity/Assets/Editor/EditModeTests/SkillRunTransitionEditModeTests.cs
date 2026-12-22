using System;
using NUnit.Framework;

/// <summary>#2291: skill-run crossfade durations are data-backed and never zero for stance exit.</summary>
public sealed class SkillRunTransitionEditModeTests
{
    [OneTimeSetUp]
    public void BindTables()
    {
        EditModeSkillgrp.Bind();
        AnimTweenTable.Instance.Initialize();
    }

    [Test]
    public void SkillRunBlend_throws_when_anim_tween_table_is_not_loaded()
    {
        var fake = new SkillAnimationUnplayablePhaseEditModeTests.FakeAnimationController("MFighter");
        AnimTweenTable restore = TablePacketServices.AnimTweens;
        TablePacketServices.Bind(animTweens: new AnimTweenTable());
        try
        {
            InvalidOperationException ex = Assert.Throws<InvalidOperationException>(
                () => SkillRunBlend.ResolveCombatEntrySeconds(42, "SpAtk08_dual", fake));
            StringAssert.Contains("skill=42", ex.Message);
            StringAssert.Contains("AnimTween", ex.Message);
        }
        finally
        {
            restore.Initialize();
            TablePacketServices.Bind(animTweens: restore);
        }
    }

    [Test]
    public void Combat_entry_and_stance_exit_use_positive_crossfade_seconds()
    {
        using SkillPlanRealTiming fixture = new SkillPlanRealTiming(9002292, "MFighter");
        IAnimationController controller = fixture.Manager.GetRegisteredController(fixture.ObjectId);
        const int skillId = 1;
        string combat = "SpAtk08_dual";
        string stance = fixture.Manager.ResolveSkillRunStanceState(fixture.ObjectId);

        float entry = SkillRunBlend.ResolveCombatEntrySeconds(skillId, combat, controller);
        float exit = SkillRunBlend.ResolveStanceExitSeconds(skillId, stance, controller);
        float castEntry = SkillRunBlend.ResolveCastClipEntrySeconds(skillId, "CastMid");

        Assert.Greater(entry, 0.05f, "idle → combat entry must crossfade");
        Assert.AreEqual(0.20f, exit, 0.03f, "retail MFighter wait tween (AnimTween.txt)");
        Assert.Greater(castEntry, 0.05f, "cast overlay entry uses retail BlendChangeTime when tween col is empty");
    }
}