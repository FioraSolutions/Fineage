using System.Collections.Generic;
using UnityEngine.UIElements;

/// <summary>Binds Interlude layout window titles that ship as English static text in WindowLayouts.json.</summary>
public static class InterludeHudWindowTitleL10n
{
    static readonly Dictionary<string, string> LayoutTitleKeys = new Dictionary<string, string>
    {
        ["TradeWnd"] = "ui.window.trade",
        ["InventoryWnd"] = "ui.window.inventory",
        ["SystemMenuWnd"] = "ui.sysmenu.title",
        [MapWindowCatalog.LayoutName] = MapWindowCatalog.UiKeyWindowTitle,
    };

    public static bool TryGetKey(string layoutName, out string key) =>
        LayoutTitleKeys.TryGetValue(layoutName, out key);

    public static void Apply(VisualElement windowHost, string layoutName)
    {
        if (windowHost == null || !TryGetKey(layoutName, out string key))
            return;

        Label titleLabel = windowHost.Q<Label>(InterludeWindowTitleChrome.TitleLabelName);
        if (titleLabel != null)
            L10nUiBinder.SetText(titleLabel, key);
        else
            InterludeWindowTitleChrome.SetRuntimeWindowTitle(windowHost, L10n.Get(key));

        L10nUiBinder.Bind(windowHost);
    }
}