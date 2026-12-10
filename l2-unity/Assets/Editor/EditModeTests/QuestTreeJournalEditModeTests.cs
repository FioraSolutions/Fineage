using System;
using System.Collections.Generic;
using NUnit.Framework;

/// <summary>QuestTreeWnd.uc rules ported in <see cref="QuestTreeJournal"/>.</summary>
public sealed class QuestTreeJournalEditModeTests
{
    static readonly Dictionary<int, string> SysTable = new()
    {
        [858] = "No Limit",
        [859] = "or more",
        [866] = "No Limit",
        [898] = "Complete",
        [922] = "Level",
    };

    static string Sys(int id) => SysTable.TryGetValue(id, out string s) ? s : "";

    [Test]
    public void Steps_PlainCond_AreOneToCond()
    {
        CollectionAssert.AreEqual(new[] { 1, 2, 3 }, QuestTreeJournal.Steps(3, 255));
    }

    [Test]
    public void Steps_StateFlags_FollowBits()
    {
        int flags = unchecked((int)0x80000000) | 0b1011; // steps 1, 2, 4
        CollectionAssert.AreEqual(new[] { 1, 2, 4 }, QuestTreeJournal.Steps(flags, 255));
    }

    [Test]
    public void Steps_ZeroOrEmptyFlags_Throw()
    {
        Assert.Throws<ArgumentException>(() => QuestTreeJournal.Steps(0, 1));
        Assert.Throws<ArgumentException>(() => QuestTreeJournal.Steps(unchecked((int)0x80000000), 1));
    }

    [Test]
    public void LevelLine_MatchesRetailBranches()
    {
        Assert.AreEqual("(Level:10~20)", QuestTreeJournal.LevelLine(10, 20, Sys));
        Assert.AreEqual("(Level:10 or more)", QuestTreeJournal.LevelLine(10, 0, Sys));
        Assert.AreEqual("(Level:No Limit)", QuestTreeJournal.LevelLine(0, 0, Sys));
    }

    [Test]
    public void LevelLine_MissingSysString_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => QuestTreeJournal.LevelLine(1, 2, _ => ""));
    }

    [Test]
    public void ItemCount_TemplatesAndFill()
    {
        Assert.AreEqual("(%s/10)", QuestTreeJournal.ItemCountTemplate(10, false, Sys));
        Assert.AreEqual("(%s/No Limit)", QuestTreeJournal.ItemCountTemplate(0, false, Sys));
        Assert.AreEqual("(%s/5or more)", QuestTreeJournal.ItemCountTemplate(-5, false, Sys));
        Assert.AreEqual("(Complete/10)", QuestTreeJournal.ItemCountTemplate(10, true, Sys));
        Assert.AreEqual("(3/10)", QuestTreeJournal.ItemCountText("(%s/10)", 3));
    }

    [Test]
    public void TypeIcons_MapQuestType()
    {
        Assert.AreEqual((4, 1), QuestTreeJournal.TypeIcons(0, 1));
        Assert.AreEqual((4, 2), QuestTreeJournal.TypeIcons(1, 1));
        Assert.AreEqual((3, 1), QuestTreeJournal.TypeIcons(2, 1));
        Assert.AreEqual((3, 2), QuestTreeJournal.TypeIcons(3, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => QuestTreeJournal.TypeIcons(4, 1));
    }

    [Test]
    public void Target_NoName_IsOff_MinimapOnly_HidesRadarAndArrow()
    {
        var step = new QuestName { EntityName = "", QuestWorldX = 1, QuestWorldY = 2, QuestWorldZ = 3 };
        Assert.IsNull(QuestTreeJournal.Target(7, step));

        step.EntityName = "Gallint";
        QuestTreeTargetInfo? full = QuestTreeJournal.Target(7, step);
        Assert.IsTrue(full.HasValue);
        Assert.IsTrue(full.Value.ShowInRadar);
        Assert.IsTrue(full.Value.ShowArrow);
        Assert.AreEqual(1, full.Value.X);

        step.MinimapOnly = true;
        QuestTreeTargetInfo? mini = QuestTreeJournal.Target(7, step);
        Assert.IsFalse(mini.Value.ShowInRadar);
        Assert.IsFalse(mini.Value.ShowArrow);
    }
}
