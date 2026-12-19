using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2552 TargetWindow mob property tooltips and Interlude skillgrp icon parity (4410-4413, 4416, 4281, 4276).
/// Sources:
/// - Interlude TargetStatusWnd.uc SetNpcInfoTooltip (lines 555-586): name + optional description from skillname-e
///   by (skillId, level), without a "Lv.N" suffix.
/// - Interlude skillgrp.dat / Icon.utx: 4411 levels 1-10 & 12-21 use icon.skill4411_normal (x3 up) and
///   4413 levels 1-10 & 12-21 use icon.skill4413_normal (x3 up); level 11 uses icon.skill0000; level 22 uses _max.
/// </summary>
public sealed class TargetWindowPropertyTooltips2552EditModeTests
{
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
        string fairiesTip = TargetWindow.BuildPropertyTooltip(fairies, 4416, 13);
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
        Assert.AreEqual("Slightly Weak M. Def.", TargetWindow.BuildPropertyTooltip(weakMDef, 4413, 10));

        var noneDesc = new SkillNameData
        {
            Id = 4411,
            Level = 12,
            Name = "Slightly Strong M. Atk.",
            Desc = "none"
        };
        Assert.AreEqual("Slightly Strong M. Atk.", TargetWindow.BuildPropertyTooltip(noneDesc, 4411, 12));

        Assert.AreEqual("Skill 9999 Lv.2", TargetWindow.BuildPropertyTooltip(null, 9999, 2));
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
        StringAssert.StartsWith("Fairies\n", TargetWindow.BuildPropertyTooltip(race, 4416, 13));

        SkillNameData pAtk = names.GetName(4410, 12);
        Assert.IsNotNull(pAtk);
        Assert.AreEqual("Slightly Strong P. Atk.", TargetWindow.BuildPropertyTooltip(pAtk, 4410, 12));

        SkillNameData mAtk = names.GetName(4411, 12);
        Assert.IsNotNull(mAtk);
        Assert.AreEqual("Slightly Strong M. Atk.", TargetWindow.BuildPropertyTooltip(mAtk, 4411, 12));

        SkillNameData pDef = names.GetName(4412, 10);
        Assert.IsNotNull(pDef);
        Assert.AreEqual("Slightly Weak P. Def.", TargetWindow.BuildPropertyTooltip(pDef, 4412, 10));

        SkillNameData mDef = names.GetName(4413, 10);
        Assert.IsNotNull(mDef);
        Assert.AreEqual("Slightly Weak M. Def.", TargetWindow.BuildPropertyTooltip(mDef, 4413, 10));

        SkillNameData windWeak = names.GetName(4281, 1);
        Assert.IsNotNull(windWeak);
        Assert.AreEqual("Wind Attack Weak Point\nVulnerable to wind attacks.", TargetWindow.BuildPropertyTooltip(windWeak, 4281, 1));

        SkillNameData bowWeak = names.GetName(4276, 1);
        Assert.IsNotNull(bowWeak);
        Assert.AreEqual("Bow Weapon Weak Point\nVulnerable to archery attacks.", TargetWindow.BuildPropertyTooltip(bowWeak, 4276, 1));
    }

    [Test]
    public void InterludeSkillgrpMaps4411And4413ByExactLevel()
    {
        var grps = new SkillgrpTable();
        grps.Initialize();

        // Interlude skillgrp.dat assigns _normal to levels 1-10 and 12-21, skill0000 to level 11, and _max to level 22.
        Assert.AreEqual("icon.skill4411_normal", grps.GetSkill(4411, 10).Icon);
        Assert.AreEqual("icon.skill0000", grps.GetSkill(4411, 11).Icon);
        Assert.AreEqual("icon.skill4411_normal", grps.GetSkill(4411, 12).Icon);
        Assert.AreEqual("icon.skill4411_max", grps.GetSkill(4411, 22).Icon);

        Assert.AreEqual("icon.skill4413_normal", grps.GetSkill(4413, 10).Icon);
        Assert.AreEqual("icon.skill0000", grps.GetSkill(4413, 11).Icon);
        Assert.AreEqual("icon.skill4413_normal", grps.GetSkill(4413, 12).Icon);
        Assert.AreEqual("icon.skill4413_max", grps.GetSkill(4413, 22).Icon);

        // Race skill 4416 resolves per-level icons (level 13 = Fairies -> icon.skill4302).
        Assert.AreEqual("icon.skill4302", grps.GetSkill(4416, 13).Icon);
        Assert.AreEqual("icon.skill4292", grps.GetSkill(4416, 3).Icon);
    }

    [Test]
    public void L2ToolTipFlipsBelowWhenTargetIsNearTopEdgeAndClampsInsideViewport()
    {
        var viewport = new Rect(0f, 0f, 1280f, 720f);

        // TargetWindow sits at TOP_CENTER (y=0), so NpcInfo icons sit at y=40..55.
        // A 70px multi-line tooltip would go to y=-34 if placed above; it must flip below the icon.
        var topIcon = new Rect(580f, 40f, 15f, 15f);
        Vector2 belowPos = L2ToolTip.ComputeTooltipPosition(topIcon, new Vector2(240f, 70f), viewport, gap: 4f);
        Assert.AreEqual(580f, belowPos.x, 0.01f);
        Assert.AreEqual(59f, belowPos.y, 0.01f);

        // When there is plenty of room above, keep the standard above-target placement.
        var midIcon = new Rect(580f, 300f, 15f, 15f);
        Vector2 abovePos = L2ToolTip.ComputeTooltipPosition(midIcon, new Vector2(180f, 40f), viewport, gap: 4f);
        Assert.AreEqual(580f, abovePos.x, 0.01f);
        Assert.AreEqual(256f, abovePos.y, 0.01f);

        // Near right edge: clamp X so tooltip never clips horizontally.
        var rightIcon = new Rect(1200f, 40f, 15f, 15f);
        Vector2 clampedRight = L2ToolTip.ComputeTooltipPosition(rightIcon, new Vector2(240f, 70f), viewport, gap: 4f);
        Assert.AreEqual(1040f, clampedRight.x, 0.01f);
        Assert.AreEqual(59f, clampedRight.y, 0.01f);
    }

    [Test]
    public void TooltipTemplateWrapsLongDescriptionsAndIgnoresPointerPicking()
    {
        string uxml = ReadAsset("Resources/Data/UI/_Elements/Template/Tooltip.uxml");
        StringAssert.Contains("white-space: normal", uxml);
        StringAssert.Contains("max-width: 240px", uxml);
        StringAssert.Contains("name=\"TooltipContent\" picking-mode=\"Ignore\"", uxml);
        StringAssert.Contains("picking-mode=\"Ignore\"", uxml);

        string uiCore = ReadAsset("Scripts/UI/Game/TargetWindow.Ui.Core.cs");
        StringAssert.Contains("_propertiesRow.BringToFront();", uiCore);

        string propHelpers = ReadAsset("Scripts/UI/Game/TargetWindow.Properties.Helpers.cs");
        StringAssert.Contains("pickingMode = PickingMode.Position", propHelpers);
    }
}
