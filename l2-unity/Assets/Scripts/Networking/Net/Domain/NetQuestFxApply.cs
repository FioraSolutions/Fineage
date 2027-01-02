using Fineage.Net.Contract;
using UnityEngine;

public static class NetQuestFxApply
{
    public static void ApplyQuestDirection(QuestDirectionNetMsg msg)
    {
        if (msg == null)
            return;
        QuestTargetService.ApplyRadarControl(msg);
    }

    /// <summary>
    /// Mobius <c>ExShowQuestMark</c> → retail Interface event 1520 (HUD <c>QuestBtnWnd</c>) and event 730
    /// (<c>QuestTreeWnd.HandleQuestSetCurrentID</c>: expand the quest root and its active step). Step expansion on
    /// <see cref="QuestJournalState.Changed"/> still reconciles when <c>StepProg</c> advances; this mirrors the
    /// engine path that fires 730 on the packet itself (see quest-marks-engine.md).
    /// </summary>
    public static void ApplyShowQuestMark(ShowQuestMarkNetMsg msg)
    {
        if (msg == null || msg.QuestId <= 0)
        {
            Debug.LogError($"[Quest] ShowQuestMark without a quest id (id={msg?.QuestId}).");
            return;
        }

        int questId = msg.QuestId;
        if (QuestJournalState.IsActive(questId))
            QuestJournalState.SelectCurrent(questId);

        HudNotificationButtons buttons = TutorialPacketServices.Buttons;
        if (buttons == null)
        {
            Debug.LogError("[Quest] ShowQuestMark but HudNotificationButtons is not bound.");
            return;
        }

        buttons.ShowQuestMark(questId);
    }

    public static void ApplyPlaySound(PlaySoundNetMsg msg)
    {
        if (msg == null || string.IsNullOrWhiteSpace(msg.File))
        {
            Debug.LogError("[PlaySound] missing File on quest/tutorial sound packet.");
            return;
        }

        QuestInterludeSound.Play(msg.File, msg.Type);
    }

    public static void ApplyTutorial(TutorialUiNetMsg msg)
    {
        if (msg == null)
            return;
        TutorialPacketServices.Overlay?.Apply(msg);
    }
}