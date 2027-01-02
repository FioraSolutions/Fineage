using UnityEngine.UIElements;

public sealed partial class RecipeShopBrowseWindow
{
    bool _localeHookInstalled;

    void EnsureBrowseLocaleHook()
    {
        if (_localeHookInstalled)
            return;
        _localeHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForBrowse;
        _windowEle?.RegisterCallback<DetachFromPanelEvent>(_ =>
        {
            FineageLocalization.LanguageChanged -= OnLocaleChangedForBrowse;
            _localeHookInstalled = false;
        });
    }

    void OnLocaleChangedForBrowse() => ApplyManufactureTitle();

    void ApplyManufactureTitle()
    {
        if (_windowEle == null)
            return;
        string title = L10n.Get(HtmlWindowCatalog.ManufactureBrowseTitleKey);
        if (string.IsNullOrEmpty(title) || title == HtmlWindowCatalog.ManufactureBrowseTitleKey)
            UnityEngine.Debug.LogError(
                "[RecipeShopBrowseWindow] missing UI key \""
                + HtmlWindowCatalog.ManufactureBrowseTitleKey
                + "\".");
        else
            InterludeWindowTitleChrome.SetRuntimeWindowTitle(_windowEle, title);
    }

    public void ApplyBrowseChrome()
    {
        EnsureBrowseLocaleHook();
        ApplyManufactureTitle();
    }
}