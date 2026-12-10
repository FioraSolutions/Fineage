public static class TutorialPacketServices
{
    private static TutorialQuestOverlay _overlay;
    private static HudNotificationButtons _buttons;

    /// <summary>HUD notification buttons (TutorialBtnWnd / QuestBtnWnd) bound by <see cref="HudNotificationButtons"/>.</summary>
    public static HudNotificationButtons Buttons => _buttons;

    public static void Bind(TutorialQuestOverlay overlay = null)
    {
        if (overlay != null)
            _overlay = overlay;
    }

    public static void Bind(HudNotificationButtons buttons, HudNotificationButtons previous = null)
    {
        if (previous != null && !ReferenceEquals(_buttons, previous))
            return;
        _buttons = buttons;
    }

    public static TutorialQuestOverlay Overlay => _overlay;
}
