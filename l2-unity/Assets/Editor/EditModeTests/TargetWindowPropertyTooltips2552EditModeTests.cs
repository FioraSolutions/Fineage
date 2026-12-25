using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2552 TargetWindow mob property tooltips and Interlude skillgrp icon parity (4410-4413, 4416, 4281, 4276).
/// </summary>
public sealed class TargetWindowPropertyTooltips2552EditModeTests
{
    const int SampleNpcId = 20433;

    static string ReadAsset(string relative)
    {
        string path = Path.Combine(Application.dataPath, relative);
        Assert.IsTrue(File.Exists(path), "missing " + path);
        return File.ReadAllText(path);
    }

    [Test]
    public void BuildPropertyTooltipMatchesInterludeSetNpcInfoTooltipFormat()
    {
        var fairies = new SkillNameData
        {
            Id = 4416,
            Level = 13,
            Name = "Fairies",
            Desc = "Many members of this ancient race left our world as it changed to become more hostile."
        };
        string fairiesTip = TargetWindow.BuildPropertyTooltip(fairies, 4416, 13, SampleNpcId);
        Assert.AreEqual(
            "Fairies\nMany members of this ancient race left our world as it changed to become more hostile.",
            fairiesTip);
        StringAssert.DoesNotContain("Lv.13", fairiesTip);

        var weakMDef = new SkillNameData
        {
            Id = 4413,
            Level = 10,
            Name = "Slightly Weak M. Def.",
            Desc = ""
        };
        Assert.AreEqual("Slightly Weak M. Def.", TargetWindow.BuildPropertyTooltip(weakMDef, 4413, 10, SampleNpcId));

        var noneDesc = new SkillNameData
        {
            Id = 4411,
            Level = 12,
            Name = "Slightly Strong M. Atk.",
            Desc = "none"
        };
        Assert.AreEqual("Slightly Strong M. Atk.", TargetWindow.BuildPropertyTooltip(noneDesc, 4411, 12, SampleNpcId));

        LogAssert.Expect(LogType.Error, "[TargetWindow] skillname missing for npc property skillId=9999 level=2 npcId=0");
        Assert.AreEqual(string.Empty, TargetWindow.BuildPropertyTooltip(null, 9999, 2, 0));
    }

    [Test]
    public void InterludeSkillNameTableProvidesRakeclawImpHunterTraitTooltips()
    {
        var names = new SkillNameTable();
        names.Initialize();

        SkillNameData race = names.GetName(4416, 13);
        Assert.IsNotNull(race);
        Assert.AreEqual("Fairies", race.Name);
        StringAssert.Contains("ancient race", race.Desc);
        StringAssert.StartsWith("Fairies\n", TargetWindow.BuildPropertyTooltip(race, 4416, 13, SampleNpcId));

        SkillNameData pAtk = names.GetName(4410, 12);
        Assert.IsNotNull(pAtk);
        Assert.AreEqual("Slightly Strong P. Atk.", TargetWindow.BuildPropertyTooltip(pAtk, 4410, 12, SampleNpcId));

        SkillNameData mAtk = names.GetName(4411, 12);
        Assert.IsNotNull(mAtk);
        Assert.AreEqual("Slightly Strong M. Atk.", TargetWindow.BuildPropertyTooltip(mAtk, 4411, 12, SampleNpcId));

        SkillNameData pDef = names.GetName(4412, 10);
        Assert.IsNotNull(pDef);
        Assert.AreEqual("Slightly Weak P. Def.", TargetWindow.BuildPropertyTooltip(pDef, 4412, 10, SampleNpcId));

        SkillNameData mDef = names.GetName(4413, 10);
        Assert.IsNotNull(mDef);
        Assert.AreEqual("Slightly Weak M. Def.", TargetWindow.BuildPropertyTooltip(mDef, 4413, 10, SampleNpcId));

        SkillNameData windWeak = names.GetName(4281, 1);
        Assert.IsNotNull(windWeak);
        Assert.AreEqual("Wind Attack Weak Point\nVulnerable to wind attacks.", TargetWindow.BuildPropertyTooltip(windWeak, 4281, 1, SampleNpcId));

        SkillNameData bowWeak = names.GetName(4276, 1);
        Assert.IsNotNull(bowWeak);
        Assert.AreEqual("Bow Weapon Weak Point\nVulnerable to archery attacks.", TargetWindow.BuildPropertyTooltip(bowWeak, 4276, 1, SampleNpcId));
    }

    [Test]
    public void InterludeSkillgrpMaps4411And4413ByExactLevel()
    {
        var grps = new SkillgrpTable();
        grps.Initialize();

        Assert.AreEqual("icon.skill4411_normal", grps.GetSkill(4411, 10).Icon);
        Assert.AreEqual("icon.skill0000", grps.GetSkill(4411, 11).Icon);
        Assert.AreEqual("icon.skill4411_normal", grps.GetSkill(4411, 12).Icon);
        Assert.AreEqual("icon.skill4411_max", grps.GetSkill(4411, 22).Icon);

        Assert.AreEqual("icon.skill4413_normal", grps.GetSkill(4413, 10).Icon);
        Assert.AreEqual("icon.skill0000", grps.GetSkill(4413, 11).Icon);
        Assert.AreEqual("icon.skill4413_normal", grps.GetSkill(4413, 12).Icon);
        Assert.AreEqual("icon.skill4413_max", grps.GetSkill(4413, 22).Icon);

        Assert.AreEqual("icon.skill4302", grps.GetSkill(4416, 13).Icon);
        Assert.AreEqual("icon.skill4292", grps.GetSkill(4416, 3).Icon);
    }

    [Test]
    public void L2ToolTipFlipsBelowWhenTargetIsNearTopEdgeAndClampsInsideViewport()
    {
        var viewport = new Rect(0f, 0f, 1280f, 720f);

        var topIcon = new Rect(580f, 40f, 15f, 15f);
        Vector2 belowPos = L2ToolTip.ComputeTooltipPosition(topIcon, new Vector2(240f, 70f), viewport, gap: 4f);
        Assert.AreEqual(580f, belowPos.x, 0.01f);
        Assert.AreEqual(59f, belowPos.y, 0.01f);

        var midIcon = new Rect(580f, 300f, 15f, 15f);
        Vector2 abovePos = L2ToolTip.ComputeTooltipPosition(midIcon, new Vector2(180f, 40f), viewport, gap: 4f);
        Assert.AreEqual(580f, abovePos.x, 0.01f);
        Assert.AreEqual(256f, abovePos.y, 0.01f);

        var rightIcon = new Rect(1200f, 40f, 15f, 15f);
        Vector2 clampedRight = L2ToolTip.ComputeTooltipPosition(rightIcon, new Vector2(240f, 70f), viewport, gap: 4f);
        Assert.AreEqual(1040f, clampedRight.x, 0.01f);
        Assert.AreEqual(59f, clampedRight.y, 0.01f);
    }

    [Test]
    public void TooltipTemplateWrapsLongDescriptionsAnd_property_icons_pick_pointer()
    {
        string uxml = ReadAsset("Resources/Data/UI/_Elements/Template/Tooltip.uxml");
        StringAssert.Contains("white-space: normal", uxml);
        StringAssert.Contains("max-width: 240px", uxml);
        StringAssert.Contains("name=\"TooltipContent\" picking-mode=\"Ignore\"", uxml);

        string uiCore = ReadAsset("Scripts/UI/Game/TargetWindow.Ui.Core.cs");
        StringAssert.DoesNotContain("BringToFront", uiCore);
        StringAssert.DoesNotContain("InterludeWindowLayout.", uiCore);

        string propHelpers = ReadAsset("Scripts/UI/Game/TargetWindow.Properties.Helpers.cs");
        StringAssert.Contains("pickingMode = PickingMode.Position", propHelpers);
    }
}