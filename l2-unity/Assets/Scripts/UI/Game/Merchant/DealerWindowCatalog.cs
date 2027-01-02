/// <summary>
/// Layout constants from Interlude <c>ShopWnd.json</c> / <c>WarehouseWnd.json</c> (256×401, shared store plate).
/// </summary>
public static class DealerWindowCatalog
{
    public const string UxmlResource = "Data/UI/_Elements/Game/Merchant/DealerWindow";
    public const string NativeWindowClass = "il-native-dealer-window";
    public const string BackTextureResource = "Data/UI/Merchant/Interlude/Store1_back";

    public const float WindowWidth = 256f;
    public const float WindowHeight = 401f;

    /// <summary>Interlude titled windows: xdat controls use window Y; interior lives below the 20px title bar.</summary>
    public const float InteriorTopInset = 20f;

    public static float WindowYToInterior(float windowY) => windowY - InteriorTopInset;

    public const float FooterWeightLeft = 28f;
    public const float FooterWeightTop = 331f;
    public const float FooterWeightWidth = 70f;
    public const float FooterWeightHeight = 12f;

    public const float FooterPriceLabelLeft = 100f;
    public const float FooterPriceLabelWidth = 60f;
    public const float FooterPriceValueLeft = 158f;
    public const float FooterPriceValueWidth = 89f;
    public const float FooterPriceRowTop = 332f;
    public const float FooterAdenaRowTop = 351f;
    public const float FooterRowHeight = 17f;
    public const float FooterButtonsTop = 372f;
    public const float FooterButtonsHeight = 23f;

    public const float ItemWindowWidth = 239f;
    public const int ItemWindowColumns = 6;
    public const float ItemIconSize = 32f;
    public const float ItemGapX = 5f;
    public const float ItemGapY = 3f;

    public const int SysstringPrivateWarehouseTitle = 1216;
    public const int SysstringClanWarehouseTitle = 1217;
    public const int SysstringCastleWarehouseTitle = 1218;
    public const int SysstringFreightWarehouseTitle = 131;
    public const int SysstringShopTitle = 136;
    public const int SysstringAdenaLabel = 134;
    public const int SysstringFeeLabel = 135;

    public const int SysstringButtonOk = 140;
    public const int SysstringButtonCancel = 141;

    /// <summary>Interlude <c>PrivateShopWnd.json</c> (interface.xdat ct0).</summary>
    public const int SysstringPrivateStoreTitle = 498;
    public const int SysstringPrivateStoreSellMode = 1157;
    public const int SysstringPrivateStoreBuyMode = 1434;
    public const int SysstringPackageSale = 1198;
    public const int SysstringPrivateStoreStart = 428;
    public const int SysstringPrivateStoreAbort = 385;
    public const int SysstringPrivateStoreMessageBtn = 1096;

    public const float PrivateShopCheckBulkLeft = 11f;
    public const float PrivateShopCheckBulkTop = 350f;
    public const float PrivateShopCheckBulkWidth = 100f;
    public const float PrivateShopCheckBulkHeight = 23f;

    public const float PrivateShopStopButtonLeft = 10f;
    public const float PrivateShopMessageButtonLeft = 87f;
    public const float PrivateShopOkButtonLeft = 164f;
    public const float PrivateShopManageButtonTop = 372f;
    public const float PrivateShopManageButtonWidth = 76f;
    public const float PrivateShopManageButtonHeight = 23f;

    public const float PrivateShopBottomCountRight = 10f;
    public const float PrivateShopBottomCountTop = 198f;
    public const float PrivateShopBottomCountWidth = 100f;
    public const float PrivateShopBottomCountHeight = 19f;

    public const int PrivateStoreMessageMaxLength = 29;
}