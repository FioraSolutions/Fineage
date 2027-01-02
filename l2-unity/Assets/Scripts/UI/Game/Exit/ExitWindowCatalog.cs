/// <summary>
/// Layout constants for native <see cref="ExitWindow"/> (Interlude Play Report / exit-restart popup).
/// </summary>
public static class ExitWindowCatalog
{
    public const string UxmlResource = "Data/UI/_Elements/Game/ExitWindow";
    public const string NativeWindowClass = "il-native-exit-window";
    public const string ContentClass = "il-native-exit-content";

    public const string InteriorBackResource = "Data/UI/Window/Frame_DF_Large_Bg_Darker_Center_Alpha";

    public const float WindowWidthPx = 240f;
    public const float WindowHeightPx = 336f;

    public const int SysstringInitialize = 479;
    public const int SysstringExitGame = 148;
    public const int SysstringRestart = 147;
    public const int SysstringCancel = 141;

    public const string UiKeyPlayReportTitle = "ui.exit.play_report";
    public const string UiKeyExpAcquired = "ui.exit.exp_acquired";
    public const string UiKeyAdenaAcquired = "ui.exit.adena_acquired";
    public const string UiKeyItemAcquired = "ui.exit.item_acquired";
    public const string UiKeyExitGameTitle = "ui.exit.exit_game_title";
    public const string UiKeyRestartGameTitle = "ui.exit.restart_game_title";
}