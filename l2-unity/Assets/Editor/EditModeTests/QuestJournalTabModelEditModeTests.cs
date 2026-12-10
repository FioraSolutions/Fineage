using System.Text.RegularExpressions;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class QuestJournalTabModelEditModeTests
{
    [SetUp]
    public void SetUp()
    {
        TablePacketServices.Bind(questNames: new QuestNameTable());
        QuestJournalState.Reset();
    }

    [TearDown]
    public void TearDown() => QuestJournalState.Reset();

    static QuestListNetMsg List(int[] done, params QuestJournalEntryNet[] active) =>
        new QuestListNetMsg { Active = active, CompletedQuestIds = done, CompletedMask = new byte[QuestMarkResolver.CompletedMaskBytes] };

    static QuestJournalEntryNet Entry(int id, string name) =>
        new QuestJournalEntryNet { QuestId = id, Name = name, Cond = 1, JournalWord = 1, State = 1 };

    [Test]
    public void Empty_journal_has_single_no_quests_row()
    {
        var rows = QuestJournalTabModel.Build();
        Assert.AreEqual(1, rows.Count);
        Assert.AreEqual(QuestJournalRowKind.NoQuests, rows[0].Kind);
    }

    [Test]
    public void Accepted_quest_from_zone_list_becomes_active_row_without_any_window()
    {
        QuestJournalState.ApplyQuestList(List(new int[0], Entry(101, "Letters of Love")));
        LogAssert.Expect(LogType.Error, new Regex(@"\[QuestJournal\] missing questname row quest id=101 "));

        var rows = QuestJournalTabModel.Build();

        Assert.AreEqual(1, rows.Count);
        Assert.AreEqual(QuestJournalRowKind.Active, rows[0].Kind);
        Assert.AreEqual(101, rows[0].QuestId);
        StringAssert.Contains("Letters of Love", rows[0].Text);
    }

    [Test]
    public void Completed_ids_get_header_and_rows_even_with_no_active_quests()
    {
        QuestJournalState.ApplyQuestList(List(new[] { 7 }));
        LogAssert.Expect(LogType.Error, new Regex(@"\[QuestJournal\] missing questname for completed quest id=7"));

        var rows = QuestJournalTabModel.Build();

        Assert.AreEqual(3, rows.Count);
        Assert.AreEqual(QuestJournalRowKind.NoQuests, rows[0].Kind);
        Assert.AreEqual(QuestJournalRowKind.CompletedHeader, rows[1].Kind);
        Assert.AreEqual(QuestJournalRowKind.Completed, rows[2].Kind);
        Assert.AreEqual(7, rows[2].QuestId);
    }

    [Test]
    public void ApplyQuestList_raises_Changed_after_replacing_the_mirror()
    {
        int calls = 0;
        int activeAtEvent = -1;
        void Handler()
        {
            calls++;
            activeAtEvent = QuestJournalState.Active.Count;
        }

        QuestJournalState.Changed += Handler;
        try
        {
            QuestJournalState.ApplyQuestList(List(new int[0], Entry(1, "A"), Entry(2, "B")));
            Assert.AreEqual(1, calls);
            Assert.AreEqual(2, activeAtEvent);

            QuestJournalState.ApplyQuestList(List(new int[0]));
            Assert.AreEqual(2, calls);
            Assert.AreEqual(0, activeAtEvent);
        }
        finally
        {
            QuestJournalState.Changed -= Handler;
        }
    }

    [Test]
    public void Throwing_Changed_handler_is_logged_and_does_not_block_other_handlers()
    {
        int calls = 0;
        void Bad() => throw new System.InvalidOperationException("boom");
        void Good() => calls++;

        QuestJournalState.Changed += Bad;
        QuestJournalState.Changed += Good;
        try
        {
            LogAssert.Expect(LogType.Exception, new Regex("boom"));
            QuestJournalState.ApplyQuestList(List(new int[0]));
            Assert.AreEqual(1, calls);
        }
        finally
        {
            QuestJournalState.Changed -= Bad;
            QuestJournalState.Changed -= Good;
        }
    }

    [Test]
    public void Build_throws_on_null_inputs()
    {
        Assert.Throws<System.ArgumentNullException>(() => QuestJournalTabModel.Build(null, new int[0]));
        Assert.Throws<System.ArgumentNullException>(
            () => QuestJournalTabModel.Build(new System.Collections.Generic.List<QuestInstance>(), null));
    }
}
