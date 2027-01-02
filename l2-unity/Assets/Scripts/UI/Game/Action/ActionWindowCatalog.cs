/// <summary>
/// Layout constants for native <see cref="ActionWindow"/> (Interlude ActionWnd popup + MainWnd embed).
/// </summary>
public static class ActionWindowCatalog
{
    public const string UxmlResource = "Data/UI/_Elements/Game/ActionWindow";
    public const string NativeWindowClass = "il-native-action-window";
    public const string ContentClass = "il-native-action-content";
    public const string EmbedContentClass = "il-native-action-embed";

    public const string InteriorBackResource = "Data/UI/Window/Frame_DF_Large_Bg_Darker_Center_Alpha";

    public const float WindowWidthPx = 315f;
    public const float WindowHeightPx = 545f;

    public const int SlotsPerRow = 6;

    /// <summary>ActionWnd category headers from Interlude <c>sysstring-e</c> (interface.xdat ActionWnd rows).</summary>
    public static readonly (string ControlName, int SysstringId)[] CategorySysstringLabels =
    {
        ("BasicTitle", 103),
        ("PartyTitle", 130),
        ("SocialTitle", 100),
    };
}