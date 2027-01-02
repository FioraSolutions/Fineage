/// <summary>
/// Layout constants for native <see cref="MultiSellWindow"/> (Interlude multi-sell / exchange shop popup).
/// </summary>
public static class MultiSellWindowCatalog
{
    public const string UxmlResource = "Data/UI/_Elements/Game/Merchant/MultiSellWindow";
    public const string NativeWindowClass = "il-native-multisell-window";
    public const string ContentClass = "il-native-multisell-content";

    public const string InteriorBackResource = "Data/UI/Window/Frame_DF_Large_Bg_Darker_Center_Alpha";

    public const float WindowWidthPx = 528f;
    public const float WindowHeightPx = 448f;

    public const string DefaultTitle = "Shop";

    /// <summary>Interlude multi-sell item column header.</summary>
    public const int SysstringPanelItem = 117;

    public const int SysstringButtonExchange = 445;
    public const int SysstringButtonDelete = 159;
    public const int SysstringButtonCancel = DealerWindowCatalog.SysstringButtonCancel;

    public const string PanelNecessaryKey = "ui.multisell.panel.necessary";
    public const string WindowTitleKey = "ui.window.shop";
}