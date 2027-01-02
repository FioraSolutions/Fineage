using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

public partial class SeedInfoWindow
{
    static bool _seedInfoLocaleHookInstalled;

    void EnsureSeedInfoLocaleHook()
    {
        if (_seedInfoLocaleHookInstalled)
            return;
        _seedInfoLocaleHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForSeedInfo;
        _windowEle?.RegisterCallback<DetachFromPanelEvent>(_ =>
        {
            FineageLocalization.LanguageChanged -= OnLocaleChangedForSeedInfo;
            _seedInfoLocaleHookInstalled = false;
        });
    }

    void OnLocaleChangedForSeedInfo()
    {
        if (_windowEle == null || _windowEle.panel == null)
            return;
        ApplySeedInfoChrome();
    }

    public void ApplySeedInfoChrome()
    {
        EnsureSeedInfoLocaleHook();
        ApplySeedInfoTitle();
        ApplySeedInfoFooterLabels();
        RefreshSeedInfoColumnTitles();
    }

    void ApplySeedInfoTitle()
    {
        if (_windowEle == null)
            return;
        if (!TryGetManorSysstring(ManorWindowCatalog.SysstringPossessionTitle, out string title, "SeedInfoWindow"))
            return;
        InterludeWindowTitleChrome.SetRuntimeWindowTitle(_windowEle, title);
    }

    void ApplySeedInfoFooterLabels()
    {
        ApplyFooterButtonLabel(_buttonSeeds, ManorWindowCatalog.SysstringSeedPurchase);
        ApplyFooterButtonLabel(_buttonHarvst, ManorWindowCatalog.SysstringCropSale);
        ApplyFooterButtonLabel(_buttonAll1, ManorWindowCatalog.SysstringSeedPurchase);
        ApplyFooterButtonLabel(_buttonAll2, ManorWindowCatalog.SysstringCropSale);
    }

    static void ApplyFooterButtonLabel(Button button, int sysstringId)
    {
        if (button == null)
            return;
        Label label = button.Q<Label>("ButtonLabel");
        if (label == null)
            return;
        if (!TryGetManorSysstring(sysstringId, out string text, "SeedInfoWindow"))
            return;
        label.text = text;
    }

    void RefreshSeedInfoColumnTitles()
    {
        ApplyColumnTitles(_defaultColumns0, ManorWindowCatalog.ColumnSetSeedStock);
        ApplyColumnTitles(_defaultColumns1, ManorWindowCatalog.ColumnSetCropStock);
        ApplyColumnTitles(_defaultColumns2, ManorWindowCatalog.ColumnSetCropBasic);
        if (_creatorWindow == null || _creatorTable == null)
            return;

        int tab = _activeManorTab;
        if (tab == 0)
            _creatorWindow.RefreshDataColumns(_defaultColumns0);
        else if (tab == 1)
            _creatorWindow.RefreshDataColumns(_defaultColumns1);
        else if (tab == 2)
            _creatorWindow.RefreshDataColumns(_defaultColumns2);
    }

    static void ApplyColumnTitles(List<TableColumn> columns, ManorWindowCatalog.ManorColumnHeader[] headers)
    {
        if (columns == null || headers == null)
            return;
        int count = headers.Length < columns.Count ? headers.Length : columns.Count;
        for (int i = 0; i < count; i++)
        {
            string title = ManorWindowCatalog.ResolveColumnHeader(headers[i]);
            if (!string.IsNullOrEmpty(title))
                columns[i].NameColumn = title;
        }
    }

    public static bool TryGetManorSysstring(int sysstringId, out string text, string logPrefix = "ManorWindow")
    {
        SysStringTable table = TablePacketServices.SysStrings;
        if (table == null)
        {
            Debug.LogError("[" + logPrefix + "] TablePacketServices.SysStrings is not loaded for id=" + sysstringId);
            text = null;
            return false;
        }

        text = table.Get(sysstringId);
        if (string.IsNullOrEmpty(text) || text.StartsWith("[text ", System.StringComparison.Ordinal))
        {
            Debug.LogError("[" + logPrefix + "] missing sysstring id=" + sysstringId);
            return false;
        }

        return true;
    }
}