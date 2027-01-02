using UnityEngine;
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

    public static string ResolveRecipeShopDefaultMessage()
    {
        string text = L10n.Get("ui.recipe_shop.manufacture");
        if (string.IsNullOrEmpty(text) || text == "ui.recipe_shop.manufacture")
        {
            Debug.LogError("[RecipeShopManageWindow] missing UI key \"ui.recipe_shop.manufacture\" for shop message default.");
            return string.Empty;
        }

        return text;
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