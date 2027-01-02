/// <summary>
/// Layout constants for native <see cref="SkillListWindow"/> (Interlude MagicSkillWnd popup + MainWnd embed).
/// </summary>
public static class SkillListWindowCatalog
{
    public const string UxmlResource = "Data/UI/_Elements/Game/SkillLearn/SkillListWindow";
    public const string NativeWindowClass = "il-native-skill-list-window";
    public const string ContentClass = "il-native-skill-list-content";
    public const string EmbedContentClass = "il-native-skill-list-embed";

    public const string InteriorBackResource = "Data/UI/Window/Frame_DF_Large_Bg_Darker_Center_Alpha";

    /// <summary>Interlude MagicSkillWnd popup — same retail frame class as InventoryWnd (258×400 legacy template).</summary>
    public const float WindowWidthPx = 256f;
    public const float WindowHeightPx = 401f;

    public const int SysstringTabActive = 311;
    public const int SysstringTabPassive = 312;
}