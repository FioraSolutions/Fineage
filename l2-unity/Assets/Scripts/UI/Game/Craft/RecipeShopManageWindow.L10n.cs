using UnityEngine.UIElements;

public sealed partial class RecipeShopManageWindow
{
    bool _localeHookInstalled;
    bool _dwarvenManufacture;

    void EnsureManageLocaleHook()
    {
        if (_localeHookInstalled)
            return;
        _localeHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForRecipeShopManage;
        _windowEle?.RegisterCallback<DetachFromPanelEvent>(_ =>
        {
            FineageLocalization.LanguageChanged -= OnLocaleChangedForRecipeShopManage;
            _localeHookInstalled = false;
        });
    }

    void OnLocaleChangedForRecipeShopManage()
    {
        ApplyRecipeShopManageChrome();
        ShowListWindow.ApplyShowListStaticLabels(_windowEle);
    }

    public void ApplyRecipeShopManageChrome()
    {
        EnsureManageLocaleHook();
        if (_windowEle == null)
            return;
        string title = ResolveManageTitle();
        if (!string.IsNullOrEmpty(title))
            InterludeWindowTitleChrome.SetRuntimeWindowTitle(_windowEle, title);
        ShowListWindow.ApplyShowListStaticLabels(_windowEle);
    }

    string ResolveManageTitle()
    {
        int id = _dwarvenManufacture
            ? RecipeShopManageWindowCatalog.SysstringDwarfManufacture
            : RecipeShopManageWindowCatalog.SysstringGeneralManufacture;
        return ShowListWindow.TryGetShowListSysstring(id, out string text) ? text : string.Empty;
    }
}