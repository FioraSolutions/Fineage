using UnityEngine;
using UnityEngine.UIElements;

public partial class ExitWindow
{
    static bool _exitLocaleHookInstalled;
    bool _showingExitMode;

    void EnsureExitLocaleHook()
    {
        if (_exitLocaleHookInstalled)
            return;
        _exitLocaleHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForExitWindow;
        _windowEle?.RegisterCallback<DetachFromPanelEvent>(_ =>
        {
            FineageLocalization.LanguageChanged -= OnLocaleChangedForExitWindow;
            _exitLocaleHookInstalled = false;
        });
    }

    void OnLocaleChangedForExitWindow()
    {
        if (_windowEle == null || _windowEle.panel == null)
            return;
        ApplyExitWindowStaticLabels(_windowEle);
        ApplyExitWindowTitleForMode(_showingExitMode);
    }

    public void ApplyExitWindowChrome()
    {
        EnsureExitLocaleHook();
        ApplyExitWindowStaticLabels(_windowEle);
    }

    public static void ApplyExitWindowStaticLabels(VisualElement root)
    {
        if (root == null)
            return;

        VisualElement host = root.name == "ExitWnd" ? root : root.Q("ExitWnd") ?? root;

        SetInfoTitle(host);
        SetRowTitle(host.Q("FirstRow"), ExitWindowCatalog.UiKeyExpAcquired);
        SetRowTitle(host.Q("TwoRow"), ExitWindowCatalog.UiKeyAdenaAcquired);
        SetRowTitle(host.Q("TreRow"), ExitWindowCatalog.UiKeyItemAcquired);

        TryApplyInitializeButton(host);
        TryApplyFooterButton(host, "exit-button", ExitWindowCatalog.SysstringExitGame);
        TryApplyFooterButton(host, "restart-button", ExitWindowCatalog.SysstringRestart);
        TryApplyFooterButton(host, "cancel-button", ExitWindowCatalog.SysstringCancel);
    }

    static void SetInfoTitle(VisualElement host)
    {
        Label title = host.Q<VisualElement>("ContentInside")?.Q<Label>(className: "il-native-exit-label");
        if (title == null)
            title = host.Q<Label>(className: "il-native-exit-label");
        if (title == null)
            return;

        string text = L10n.Get(ExitWindowCatalog.UiKeyPlayReportTitle);
        if (string.IsNullOrEmpty(text) || text == ExitWindowCatalog.UiKeyPlayReportTitle)
        {
            Debug.LogError(
                "[ExitWindow] missing UI localization key \""
                + ExitWindowCatalog.UiKeyPlayReportTitle
                + "\" for play report title.");
            return;
        }

        title.text = text;
    }

    static void SetRowTitle(VisualElement row, string uiKey)
    {
        if (row == null)
            return;
        Label label = row.Q<Label>(className: "il-native-exit-info-row-title");
        if (label == null)
            return;

        string text = L10n.Get(uiKey);
        if (string.IsNullOrEmpty(text) || text == uiKey)
        {
            Debug.LogError("[ExitWindow] missing UI key \"" + uiKey + "\" for row title.");
            return;
        }

        label.text = text;
    }

    static void TryApplyInitializeButton(VisualElement host)
    {
        Button button = host.Q<Button>("InitializeButton");
        if (button == null)
            return;
        try
        {
            InterludeButtonLabel.Apply(button, ExitWindowCatalog.SysstringInitialize, "ExitWindow");
        }
        catch (InterludeDataMissingException ex)
        {
            Debug.LogError("[ExitWindow] " + ex.Message);
        }
    }

    static void TryApplyFooterButton(VisualElement host, string ussClass, int sysstringId)
    {
        Button button = host.Q<Button>(className: ussClass);
        if (button == null)
            return;
        try
        {
            InterludeButtonLabel.Apply(button, sysstringId, "ExitWindow");
        }
        catch (InterludeDataMissingException ex)
        {
            Debug.LogError("[ExitWindow] " + ex.Message);
        }
    }

    void ApplyExitWindowTitleForMode(bool exitMode)
    {
        if (_windowEle == null)
            return;
        string key = exitMode ? ExitWindowCatalog.UiKeyExitGameTitle : ExitWindowCatalog.UiKeyRestartGameTitle;
        string title = L10n.Get(key);
        if (string.IsNullOrEmpty(title) || title == key)
        {
            Debug.LogError("[ExitWindow] missing UI localization key \"" + key + "\" for popup title.");
            return;
        }

        InterludeWindowTitleChrome.SetRuntimeWindowTitle(_windowEle, title);
    }
}