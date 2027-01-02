/// <summary>
/// Layout constants for native <see cref="HtmlWindow"/> (NPC HTML and community board).
/// </summary>
public static class HtmlWindowCatalog
{
    public const string UxmlResource = "Data/UI/_Elements/Game/HtmlWindow";
    public const string NativeWindowClass = "il-native-html-window";
    public const string ContentClass = "il-native-html-scroll-content";

    public const float NormalWindowWidthPx = 340f;
    public const float NormalWindowHeightPx = 400f;
    public const float CommunityWindowWidthPx = 850f;
    public const float CommunityWindowHeightPx = 650f;

    /// <summary>Placeholder until HTML supplies a title (community board uses <see cref="CommunityBoardTitleKey"/>).</summary>
    public const string DefaultTitle = "";

    public const string CommunityBoardTitleKey = "ui.window.community_board";

    public const string ManufactureBrowseTitleKey = "ui.recipe_shop.manufacture";
}