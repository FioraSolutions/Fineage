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
    /// Mobius <c>ExShowQuestMark</c> → Interface event 1520: flash the HUD <c>QuestBtnWnd</c>. The journal's current
    /// quest (QuestTreeWnd event 730) is set by the button's click, exactly as retail does it — selecting it here as
    /// well would be a second, parallel path through the same packet.
    /// </summary>
    public static void ApplyShowQuestMark(ShowQuestMarkNetMsg msg)
    {
        if (msg == null || msg.QuestId <= 0)
        {
            Debug.LogError($"[Quest] ShowQuestMark without a quest id (id={msg?.QuestId}).");
            return;
        }

        HudNotificationButtons buttons = TutorialPacketServices.Buttons;
        if (buttons == null)
        {
            Debug.LogError("[Quest] ShowQuestMark but HudNotificationButtons is not bound.");
            return;
        }
        buttons.ShowQuestMark(msg.QuestId);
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