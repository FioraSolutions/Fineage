/// <summary>
/// Retail Interlude login-startup loading panel (#3518). Not fullscreen <c>LoadingWnd</c> / zone art.
/// </summary>
public static class LoginStartupLoadingCatalog
{
    /// <summary>
    /// Native login builder (<c>nwindow.dll</c> <c>0x1013D810</c>) centered window size —
    /// see <c>docs/ui-original/Login.json</c> gap "Centered 546x425 windows".
    /// </summary>
    public const int PanelWidthPx = 546;

    public const int PanelHeightPx = 425;

    /// <summary>Interlude logo inside the compact panel (<c>L2Font.start_logo-k</c>).</summary>
    public const string OriginalLogoTextureName = "L2Font.start_logo-k";

    public const string LogoTextureResource = "Data/UI/Login/start_logo-EU";

    public const int LogoBoxWidthPx = 256;
    public const int LogoBoxHeightPx = 256;

    public const string OverlayUxmlResource = "Data/UI/_Elements/Login/LoginStartupLoadingOverlay";
}