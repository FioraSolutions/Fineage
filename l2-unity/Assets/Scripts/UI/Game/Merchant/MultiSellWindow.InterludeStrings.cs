using UnityEngine;
using UnityEngine.UIElements;

public partial class MultiSellWindow
{
    static bool _localeHookInstalled;
    string _cachedWindowTitleKey = MultiSellWindowCatalog.WindowTitleKey;

    void EnsureLocaleRefreshHook()
    {
        if (_localeHookInstalled)
            return;
        _localeHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForMultiSell;
        _windowEle?.RegisterCallback<DetachFromPanelEvent>(_ =>
        {
            FineageLocalization.LanguageChanged -= OnLocaleChangedForMultiSell;
            _localeHookInstalled = false;
        });
    }

    void OnLocaleChangedForMultiSell()
    {
        if (_windowEle == null || _windowEle.panel == null)
            return;
        ApplyInterludeStaticLabels(_windowEle);
        ApplyWindowTitleFromCatalog();
    }

    void ApplyWindowTitleFromCatalog()
    {
        string title = L10n.Get(_cachedWindowTitleKey);
        if (string.IsNullOrEmpty(title) || title == _cachedWindowTitleKey)
        {
            Debug.LogError(
                "[MultiSellWindow] missing UI localization key \""
                + _cachedWindowTitleKey
                + "\" for window title.");
            return;
        }

        InterludeWindowTitleChrome.SetRuntimeWindowTitle(_windowEle, title);
    }

    public void ApplyInterludeChrome()
    {
        EnsureLocaleRefreshHook();
        ApplyInterludeStaticLabels(_windowEle);
        ApplyWindowTitleFromCatalog();
    }

    /// <summary>Paints MultiSellWnd labels and button faces (sysstring + UI catalog). Used at runtime and in EditMode tests.</summary>
    public static void ApplyInterludeStaticLabels(VisualElement multiSellRoot)
    {
        if (multiSellRoot == null)
            return;

        VisualElement host = multiSellRoot.name == "MultiSellWnd" ? multiSellRoot : multiSellRoot.Q("MultiSellWnd");
        if (host == null)
            host = multiSellRoot;

        ApplySysstringLabel(host, "labelItem", MultiSellWindowCatalog.SysstringPanelItem, "labelItem");
        Label necessary = host.Q<Label>("labelNecessary");
        if (necessary == null)
            Debug.LogError("[MultiSellWindow] missing label \"labelNecessary\" in MultiSellWnd layout.");
        else
            L10nUiBinder.SetText(necessary, MultiSellWindowCatalog.PanelNecessaryKey);

        TryApplyButtonLabel(host, "DeleteButton", MultiSellWindowCatalog.SysstringButtonDelete);
        TryApplyButtonLabel(host, "ExchangeButton", MultiSellWindowCatalog.SysstringButtonExchange);
        TryApplyButtonLabel(host, "CloseButton", MultiSellWindowCatalog.SysstringButtonCancel);
    }

    static void ApplySysstringLabel(VisualElement root, string controlName, int sysstringId, string logName)
    {
        Label label = root.Q<Label>(controlName);
        if (label == null)
        {
            Debug.LogError(
                "[MultiSellWindow] missing label \""
                + logName
                + "\"; cannot paint sysstring "
                + sysstringId
                + ".");
            return;
        }

        if (!DealerWindow.TryGetSysstring(sysstringId, out string text))
            return;
        label.text = text;
    }

    static void TryApplyButtonLabel(VisualElement root, string buttonName, int sysstringId)
    {
        var button = root.Q<Button>(buttonName);
        if (button == null)
        {
            Debug.LogError("[MultiSellWindow] missing button \"" + buttonName + "\" in MultiSellWnd layout.");
            return;
        }

        try
        {
            InterludeButtonLabel.Apply(button, sysstringId, "MultiSellWindow");
        }
        catch (InterludeDataMissingException ex)
        {
            Debug.LogError("[MultiSellWindow] " + ex.Message);
        }
    }
}