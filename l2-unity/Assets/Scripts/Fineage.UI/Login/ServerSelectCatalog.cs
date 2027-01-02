/// <summary>
/// Interlude NCLoginServerWnd server select layout (l2-unity/docs/ui-original/ServerSelect.json).
/// </summary>
public static class ServerSelectCatalog
{
    public const float WindowWidthPx = 316f;
    public const float WindowHeightPx = 542f;

    public const float ListSectionHeightPx = 330f;
    public const float InfoPanelTopPx = 337f;
    public const float InfoPanelWidthPx = 316f;
    public const float InfoPanelHeightPx = 205f;

    public const float ChromeInsetLeftPx = 8f;
    public const float ChromeInsetTopPx = 10f;
    public const float ChromeWidthPx = 300f;
    public const float ChromeHeightPx = 274f;
    public const float ChromeTitleBandHeightPx = 22f;
    /// <summary>Horizontal inset inside serverselect_back frame art (#3272).</summary>
    public const float ChromeInnerHorizontalInsetPx = 4f;
    public const float ChromeInnerContentWidthPx =
        ChromeWidthPx - (ChromeInnerHorizontalInsetPx * 2f);
    public const float ListVerticalScrollbarWidthPx = 14f;

    public const float ButtonBarTopPx = 297f;
    public const float ButtonWidthPx = 76f;
    public const float ButtonHeightPx = 23f;
    public const float QualityButtonLeftPx = 41f;
    public const float ConfirmButtonLeftPx = 121f;
    public const float CancelButtonLeftPx = 201f;

    public const float RowHeightPx = 18f;

    public const string ListBackTexturePath = "Data/UI/Windows/MISC_DF_SERVERSELECT_BACK";
    /// <summary>Retail L2UI_CH3.ServerselectWnd.serverinfo_back (textures-map.json).</summary>
    public const string InfoBackTexturePath = "Data/UI/Windows/MISC_DF_SERVERINFO_BACK";

    public const int TitleSysstringId = 449;
    public const string TitleKey = "ui.server_select.title";

    public const int InfoTitleSysstringId = 857;
    public const string InfoTitleKey = "ui.server_select.info_title";

    public const int OkSysstringId = 140;
    public const string OkKey = "ui.server_select.ok";

    public const int CancelSysstringId = 141;
    public const string CancelKey = "ui.server_select.cancel";

    public const int QualitySysstringId = 603;
    public const string QualityKey = "ui.server_select.quality";

    public readonly struct Column
    {
        public string L10nKey { get; }
        public float WidthPx { get; }

        public Column(string l10nKey, float widthPx)
        {
            L10nKey = l10nKey;
            WidthPx = widthPx;
        }
    }

    public static readonly string[] ColumnKeys =
    {
        "ui.server_select.col.name",
        "ui.server_select.col.traffic",
        "ui.server_select.col.ping",
        "ui.server_select.col.type",
    };

    /// <summary>
    /// Name / Traffic / Ping / Type — sysstrings 451, 452, 601, 602. nwindow registers 143+59+49+49 inside
    /// 300px chrome; Unity toolkit rows use <see cref="ChromeInnerContentWidthPx"/> after frame insets (#3272).
    /// </summary>
    public static readonly Column[] Columns =
    {
        new Column(ColumnKeys[0], 139f),
        new Column(ColumnKeys[1], 57f),
        new Column(ColumnKeys[2], 48f),
        new Column(ColumnKeys[3], 48f),
    };

    public const float PingRefreshSeconds = 1.5f;
}