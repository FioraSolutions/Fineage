using UnityEngine;
using UnityEngine.UIElements;

public partial class MapWindow
{
    static bool _mapLocaleHookInstalled;

    void EnsureMapLocaleHook()
    {
        if (_mapLocaleHookInstalled)
            return;
        _mapLocaleHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForMapWindow;
        _windowEle?.RegisterCallback<DetachFromPanelEvent>(_ =>
        {
            FineageLocalization.LanguageChanged -= OnLocaleChangedForMapWindow;
            _mapLocaleHookInstalled = false;
        });
    }

    void OnLocaleChangedForMapWindow()
    {
        if (_windowEle == null || _windowEle.panel == null)
            return;
        ApplyMapStaticLabels(_windowEle);
        _detailedMap?.RefreshHotspotTooltips();
    }

    public void ApplyMapChrome()
    {
        EnsureMapLocaleHook();
        ApplyMapStaticLabels(_windowEle);
    }

    /// <summary>Paints MinimapWnd chrome labels from sysstrings / UI catalog (EditMode + runtime).</summary>
    public static void ApplyMapStaticLabels(VisualElement minimapRoot)
    {
        if (minimapRoot == null)
            return;

        string title = L10n.Get(MapWindowCatalog.UiKeyWindowTitle);
        if (string.IsNullOrEmpty(title) || title == MapWindowCatalog.UiKeyWindowTitle)
        {
            if (TryGetMapSysstring(MapWindowCatalog.SysstringTitle, out string sysTitle, "MapWindow"))
                title = sysTitle;
        }

        if (!string.IsNullOrEmpty(title))
            InterludeWindowTitleChrome.SetRuntimeWindowTitle(minimapRoot, title);

        foreach ((string control, int sysstringId) in MapWindowCatalog.LocButtonLabels)
        {
            if (minimapRoot.Q<Button>(control) is not { } button)
                continue;
            if (!TryGetMapSysstring(sysstringId, out string text, "MapWindow"))
                continue;
            button.text = text;
        }
    }

    public static bool TryGetMapSysstring(int sysstringId, out string text, string logPrefix = "MapWindow")
    {
        SysStringTable table = TablePacketServices.SysStrings;
        if (table == null)
        {
            Debug.LogError(
                "[" + logPrefix + "] TablePacketServices.SysStrings is not loaded; sysstring "
                + sysstringId
                + " cannot be painted.");
            text = null;
            return false;
        }

        text = table.Get(sysstringId);
        if (string.IsNullOrEmpty(text) || text.StartsWith("[text ", System.StringComparison.Ordinal))
        {
            Debug.LogError(
                "[" + logPrefix + "] missing sysstring id="
                + sysstringId
                + ".");
            return false;
        }

        return true;
    }
}