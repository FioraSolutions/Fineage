using Fineage.Net.Contract;
using UnityEngine;

public static class NetQuestFxApply
{
    public static void ApplyQuestDirection(QuestDirectionNetMsg msg)
    {
        if (msg == null)
            return;
        QuestJournalState.ApplyDirection(msg);
        if (msg.Show && msg.X == 0 && msg.Y == 0)
            Debug.LogError($"[QuestRadar] show flag without coordinates quest id={msg.QuestId}.");
    }

    /// <summary>Mobius <c>ExShowQuestMark</c>: the quest whose step just changed becomes the journal's current quest (retail QuestTreeWnd event 730).</summary>
    public static void ApplyShowQuestMark(ShowQuestMarkNetMsg msg)
    {
        if (msg == null || msg.QuestId <= 0)
        {
            Debug.LogError($"[Quest] ShowQuestMark without a quest id (id={msg?.QuestId}).");
            return;
        }

        QuestJournalState.SelectCurrent(msg.QuestId);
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