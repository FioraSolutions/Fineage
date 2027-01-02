using UnityEngine.UIElements;

public partial class SellCropListWindow
{
    static bool _sellCropLocaleHookInstalled;

    void EnsureSellCropLocaleHook()
    {
        if (_sellCropLocaleHookInstalled)
            return;
        _sellCropLocaleHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForSellCrop;
        _windowEle?.RegisterCallback<DetachFromPanelEvent>(_ =>
        {
            FineageLocalization.LanguageChanged -= OnLocaleChangedForSellCrop;
            _sellCropLocaleHookInstalled = false;
        });
    }

    void OnLocaleChangedForSellCrop()
    {
        if (_windowEle == null || _windowEle.panel == null)
            return;
        ApplySellCropTitle();
    }

    public void ApplySellCropChrome()
    {
        EnsureSellCropLocaleHook();
        ApplySellCropTitle();
    }

    void ApplySellCropTitle()
    {
        if (_windowEle == null)
            return;
        if (!SeedInfoWindow.TryGetManorSysstring(ManorWindowCatalog.SysstringCropSaleTitle, out string title, "SellCropListWindow"))
            return;
        InterludeWindowTitleChrome.SetRuntimeWindowTitle(_windowEle, title);
    }
}