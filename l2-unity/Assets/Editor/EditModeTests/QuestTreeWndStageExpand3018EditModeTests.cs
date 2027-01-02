using System.Collections.Generic;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine.TestTools;

/// <summary>#3018: QuestTreeWnd collapses completed stages and expands the new active stage when StepProg advances.</summary>
public sealed class QuestTreeWndStageExpand3018EditModeTests
{
    const int WolfPelts = 258;
    const int OtherQuest = 151;

    [Test]
    public void Q258_WolfPelts_StepAdvance_CollapsesCollectStageAndExpandsReturn()
    {
        var expandedQuests = new List<int> { WolfPelts };
        var expandedSteps = new HashSet<long> { QuestTreeJournal.StepKey(WolfPelts, 1) };

        Assert.IsTrue(QuestTreeJournal.TryApplyStepProgressExpansion(
            WolfPelts, previousStepProg: 1, newStepProg: 2, expandedQuests, expandedSteps));

        Assert.IsFalse(expandedSteps.Contains(QuestTreeJournal.StepKey(WolfPelts, 1)));
        Assert.IsTrue(expandedSteps.Contains(QuestTreeJournal.StepKey(WolfPelts, 2)));
    }

    [Test]
    public void StepProgress_OnOneQuest_DoesNotChangeOtherQuestExpansion()
    {
        var expandedQuests = new List<int> { WolfPelts, OtherQuest };
        var expandedSteps = new HashSet<long>
        {
            QuestTreeJournal.StepKey(OtherQuest, 1),
            QuestTreeJournal.StepKey(OtherQuest, 2),
        };

        bool changed = QuestTreeJournal.TryApplyStepProgressExpansion(
            WolfPelts, previousStepProg: 1, newStepProg: 2, expandedQuests, expandedSteps);

        Assert.IsTrue(changed);
        Assert.IsTrue(expandedQuests.Contains(WolfPelts));
        Assert.IsTrue(expandedQuests.Contains(OtherQuest));
        Assert.IsTrue(expandedSteps.Contains(QuestTreeJournal.StepKey(OtherQuest, 1)));
        Assert.IsTrue(expandedSteps.Contains(QuestTreeJournal.StepKey(OtherQuest, 2)));
        Assert.IsFalse(expandedSteps.Contains(QuestTreeJournal.StepKey(WolfPelts, 1)));
        Assert.IsTrue(expandedSteps.Contains(QuestTreeJournal.StepKey(WolfPelts, 2)));
    }

    [Test]
    public void AbandonedQuest_ClearsRootAndStepExpansion()
    {
        var expandedQuests = new List<int> { WolfPelts };
        var expandedSteps = new HashSet<long>
        {
            QuestTreeJournal.StepKey(WolfPelts, 1),
            QuestTreeJournal.StepKey(WolfPelts, 2),
        };

        QuestTreeJournal.ClearQuestExpansion(WolfPelts, expandedQuests, expandedSteps);

        Assert.IsFalse(expandedQuests.Contains(WolfPelts));
        foreach (long key in expandedSteps)
            Assert.AreNotEqual(WolfPelts, (int)(key >> 32));
    }

    [Test]
    public void RelogResync_PreservesManualExpansionUntilStepProgAdvances()
    {
        var expandedQuests = new List<int> { WolfPelts };
        var expandedSteps = new HashSet<long> { QuestTreeJournal.StepKey(WolfPelts, 1) };
        var knownStepProg = new Dictionary<int, int>();

        int stepProg = 1;
        SyncQuest(WolfPelts, stepProg, knownStepProg, expandedQuests, expandedSteps);
        Assert.AreEqual(1, expandedSteps.Count);
        Assert.IsTrue(expandedSteps.Contains(QuestTreeJournal.StepKey(WolfPelts, 1)));

        // QuestList refresh without cond change (rebuild only) must not override manual collapse/expand.
        expandedSteps.Clear();
        expandedSteps.Add(QuestTreeJournal.StepKey(WolfPelts, 1));
        SyncQuest(WolfPelts, stepProg, knownStepProg, expandedQuests, expandedSteps);
        Assert.IsTrue(expandedSteps.Contains(QuestTreeJournal.StepKey(WolfPelts, 1)));
        Assert.IsFalse(expandedSteps.Contains(QuestTreeJournal.StepKey(WolfPelts, 2)));

        stepProg = 2;
        SyncQuest(WolfPelts, stepProg, knownStepProg, expandedQuests, expandedSteps);
        Assert.IsFalse(expandedSteps.Contains(QuestTreeJournal.StepKey(WolfPelts, 1)));
        Assert.IsTrue(expandedSteps.Contains(QuestTreeJournal.StepKey(WolfPelts, 2)));
    }

    [Test]
    public void TryApplyStepProgressExpansion_NoChangeWhenStepProgUnchanged()
    {
        var expandedQuests = new List<int> { WolfPelts };
        var expandedSteps = new HashSet<long> { QuestTreeJournal.StepKey(WolfPelts, 1) };

        bool changed = QuestTreeJournal.TryApplyStepProgressExpansion(
            WolfPelts, 2, 2, expandedQuests, expandedSteps);

        Assert.IsFalse(changed);
        Assert.AreEqual(1, expandedSteps.Count);
        Assert.IsTrue(expandedSteps.Contains(QuestTreeJournal.StepKey(WolfPelts, 1)));
    }

    [Test]
    public void ShowQuestMark_RaisesCurrentQuestSelected_ForActiveQuest()
    {
        var mask = new byte[QuestMarkResolver.CompletedMaskBytes];
        QuestJournalState.Reset();
        QuestJournalState.ApplyQuestList(new QuestListNetMsg
        {
            Active = new[]
            {
                new QuestJournalEntryNet { QuestId = WolfPelts, Cond = 2, State = 1 },
            },
            CompletedMask = mask,
        });

        int selected = -1;
        void OnSelected(int questId) => selected = questId;
        QuestJournalState.CurrentQuestSelected += OnSelected;
        try
        {
            LogAssert.Expect(UnityEngine.LogType.Error, "[Quest] ShowQuestMark but HudNotificationButtons is not bound.");
            NetQuestFxApply.ApplyShowQuestMark(new ShowQuestMarkNetMsg { QuestId = WolfPelts });
            Assert.AreEqual(WolfPelts, selected);
        }
        finally
        {
            QuestJournalState.CurrentQuestSelected -= OnSelected;
            QuestJournalState.Reset();
        }
    }

    static void SyncQuest(
        int questId,
        int stepProg,
        Dictionary<int, int> knownStepProg,
        List<int> expandedQuests,
        HashSet<long> expandedSteps)
    {
        if (knownStepProg.TryGetValue(questId, out int previous) && stepProg != previous)
            QuestTreeJournal.TryApplyStepProgressExpansion(questId, previous, stepProg, expandedQuests, expandedSteps);
        knownStepProg[questId] = stepProg;
    }
}