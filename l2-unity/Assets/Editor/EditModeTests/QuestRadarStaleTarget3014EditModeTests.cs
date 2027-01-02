using Fineage.Net.Contract;
using NUnit.Framework;

/// <summary>Refs #3014: tutorial RadarControl must not outlive journal quest location targets.</summary>
public sealed class QuestRadarStaleTarget3014EditModeTests
{
    const int TutorialX = 10000;
    const int TutorialY = 20000;
    const int Quest258X = 45000;
    const int Quest258Y = 52000;

    [TearDown]
    public void TearDown() => QuestJournalState.Reset();

    [Test]
    public void SetJournalTarget_with_location_clears_stale_tutorial_server_radar()
    {
        QuestTargetService.ApplyRadarControl(new QuestDirectionNetMsg
        {
            QuestId = 0,
            Show = true,
            X = TutorialX,
            Y = TutorialY,
            Z = 0,
        });
        Assert.IsTrue(QuestTargetService.TryArrowTarget(out QuestTarget stale));
        Assert.AreEqual(TutorialX, stale.X);

        QuestTargetService.SetJournalTarget(new QuestTarget(
            questId: 258, Quest258X, Quest258Y, 0, showInRadar: true, showArrow: true));

        Assert.AreEqual(0, QuestTargetService.ServerRadarTargets.Count);
        Assert.IsTrue(QuestTargetService.TryArrowTarget(out QuestTarget arrow));
        Assert.AreEqual(258, arrow.QuestId);
        Assert.AreEqual(Quest258X, arrow.X);
        Assert.IsTrue(QuestTargetService.TryPrimary(out QuestTarget pin));
        Assert.AreEqual(Quest258X, pin.X);
    }

    [Test]
    public void PurgeServerRadar_removes_inactive_quest_and_anonymous_pins_when_a_real_quest_is_active()
    {
        QuestTargetService.ApplyRadarControl(new QuestDirectionNetMsg
        {
            QuestId = 999,
            Show = true,
            X = TutorialX,
            Y = TutorialY,
            Z = 0,
        });
        QuestTargetService.ApplyRadarControl(new QuestDirectionNetMsg
        {
            QuestId = 0,
            Show = true,
            X = TutorialX + 100,
            Y = TutorialY,
            Z = 0,
        });
        Assert.AreEqual(2, QuestTargetService.ServerRadarTargets.Count);

        var list = new QuestListNetMsg
        {
            Active = new[]
            {
                new QuestJournalEntryNet { QuestId = 258, Name = "Bring Wolf Pelts", Cond = 1 },
            },
            CompletedMask = new byte[QuestMarkResolver.CompletedMaskBytes],
        };
        QuestJournalState.ApplyQuestList(list);

        Assert.AreEqual(0, QuestTargetService.ServerRadarTargets.Count);
    }

    [Test]
    public void TryPrimary_prefers_journal_radar_over_stale_server_arrow_for_map_pin()
    {
        QuestTargetService.ApplyRadarControl(new QuestDirectionNetMsg
        {
            QuestId = 0,
            Show = true,
            X = TutorialX,
            Y = TutorialY,
            Z = 0,
        });
        QuestTargetService.SetJournalTarget(new QuestTarget(
            questId: 258, Quest258X, Quest258Y, 0, showInRadar: true, showArrow: false));

        Assert.IsTrue(QuestTargetService.TryPrimary(out QuestTarget pin));
        Assert.AreEqual(Quest258X, pin.X);
        Assert.AreEqual(Quest258Y, pin.Y);
    }
}