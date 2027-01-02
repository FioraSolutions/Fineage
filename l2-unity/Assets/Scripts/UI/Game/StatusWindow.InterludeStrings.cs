using UnityEngine;

public partial class StatusWindow
{
    static bool _localeHookInstalled;

    void EnsureStatusLocaleHook()
    {
        if (_localeHookInstalled)
            return;
        _localeHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForStatusWindow;
    }

    void OnLocaleChangedForStatusWindow()
    {
        if (_windowEle == null || _windowEle.panel == null)
            return;
        // Gauge readouts refresh on the next FixedUpdate via localized ResourceReadout titles.
    }

    internal static string ResolveGaugeTitle(string barControlName)
    {
        string key = barControlName switch
        {
            "CPBar" => StatusWindowCatalog.UiKeyGaugeCp,
            "HPBar" => StatusWindowCatalog.UiKeyGaugeHp,
            "MPBar" => StatusWindowCatalog.UiKeyGaugeMp,
            _ => null,
        };

        if (string.IsNullOrEmpty(key))
            return string.Empty;

        string text = L10n.Get(key);
        if (string.IsNullOrEmpty(text) || text == key)
        {
            Debug.LogError(
                "[StatusWindow] missing UI localization key \""
                + key
                + "\" for gauge \""
                + barControlName
                + "\".");
            return string.Empty;
        }

        return text;
    }

    void WireStatusGaugeLocalization()
    {
        EnsureStatusLocaleHook();
    }
}