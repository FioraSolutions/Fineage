using System;
using UnityEngine;
using UnityEngine.UIElements;

public partial class InventoryWindow
{
    static bool _localeHookInstalled;
    TooltipManipulator _crystallizeTooltip;
    TooltipManipulator _trashTooltip;

    void EnsureInventoryLocaleHook()
    {
        if (_localeHookInstalled)
            return;
        _localeHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForInventoryWindow;
    }

    void OnLocaleChangedForInventoryWindow()
    {
        if (_windowEle == null || _windowEle.panel == null)
            return;

        ApplyTabHeaderLabels();
        ApplyInventoryChromeTooltips();
        Label titleLabel = _windowEle.Q<Label>(InterludeWindowTitleChrome.TitleLabelName);
        if (titleLabel != null)
            L10nUiBinder.SetText(titleLabel, "ui.window.inventory");
    }

    public void ApplyInventoryStaticLabels()
    {
        EnsureInventoryLocaleHook();
        ApplyTabHeaderLabels();
        ApplyInventoryChromeTooltips();
    }

    public void RegisterInventoryChromeTooltips(TooltipManipulator crystallize, TooltipManipulator trash)
    {
        _crystallizeTooltip = crystallize;
        _trashTooltip = trash;
        EnsureInventoryLocaleHook();
        ApplyInventoryChromeTooltips();
    }

    void ApplyTabHeaderLabels()
    {
        if (_tabs == null)
            return;

        for (int i = 0; i < _tabs.Count; i++)
        {
            InventoryTab tab = _tabs[i];
            if (tab?.TabHeader == null)
                continue;

            Label label = tab.TabHeader.Q<Label>();
            if (label == null)
                continue;

            if (!TryGetTabSysstring(tab.TabName, out string text))
                continue;
            label.text = text;
        }
    }

    void ApplyInventoryChromeTooltips()
    {
        if (TryGetSysstring(InventoryWindowCatalog.SysstringCrystallizeTooltip, out string crystallize))
            _crystallizeTooltip?.SetText(crystallize);
        else
            _crystallizeTooltip?.SetText(string.Empty);

        string trash = L10n.Get(InventoryWindowCatalog.UiKeyTrashTooltip);
        if (string.IsNullOrEmpty(trash) || trash == InventoryWindowCatalog.UiKeyTrashTooltip)
        {
            Debug.LogError(
                "[InventoryWnd] missing UI localization key \""
                + InventoryWindowCatalog.UiKeyTrashTooltip
                + "\" for TrashButton tooltip.");
            trash = string.Empty;
        }

        _trashTooltip?.SetText(trash);
    }

    public static string ResolveTabHeaderText(string tabName)
    {
        if (!TryGetTabSysstring(tabName, out string text))
            return tabName;
        return text;
    }

    static bool TryGetTabSysstring(string tabName, out string text)
    {
        text = null;
        if (string.IsNullOrEmpty(tabName))
            return false;

        foreach ((string key, int sysstringId) in InventoryWindowCatalog.TabSysstrings)
        {
            if (string.Equals(tabName, key, StringComparison.Ordinal)
                || (string.Equals(key, "Items", StringComparison.Ordinal)
                    && string.Equals(tabName, "All", StringComparison.Ordinal)))
            {
                return TryGetSysstring(sysstringId, out text);
            }
        }

        Debug.LogError(
            "[InventoryWnd] unknown inventory tab name \""
            + tabName
            + "\"; no sysstring mapping for tab header.");
        return false;
    }

    static bool TryGetSysstring(int sysstringId, out string text)
    {
        SysStringTable table = TablePacketServices.SysStrings;
        if (table == null)
        {
            Debug.LogError(
                "[InventoryWnd] TablePacketServices.SysStrings is not loaded; sysstring "
                + sysstringId
                + " cannot be painted (table path=\""
                + InterludeButtonLabel.TablePath
                + "\").");
            text = null;
            return false;
        }

        text = table.Get(sysstringId);
        if (string.IsNullOrEmpty(text) || text.StartsWith("[text ", StringComparison.Ordinal))
        {
            Debug.LogError(
                "[InventoryWnd] missing sysstring id="
                + sysstringId
                + " in table path=\""
                + InterludeButtonLabel.TablePath
                + "\".");
            return false;
        }

        return true;
    }
}