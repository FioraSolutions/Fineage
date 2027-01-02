/// <summary>Retail Interlude <c>LoadingWnd</c> / zone transition artwork (#2764).</summary>
public static class ZoneLoadingCatalog
{
    /// <summary>Unreal texture bound by <c>LoadingWnd.BackTex</c> for default (free) servers.</summary>
    public const string OriginalBackTextureName = "L2Font.loading02-k";

    /// <summary>Baked PNG path under <c>Resources/</c> (export from <c>systextures/L2Font.utx</c>).</summary>
    public const string BackTextureResource = "Data/UI/Loading/loading02-k";

    public const int BackTextureUSizePx = 1024;
    public const int BackTextureVSizePx = 1024;

    public const string OverlayUxmlResource = "Data/UI/_Elements/Game/WorldLoadingOverlay";
}