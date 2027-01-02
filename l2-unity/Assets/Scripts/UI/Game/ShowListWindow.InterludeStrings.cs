using UnityEngine;
using UnityEngine.UIElements;

public partial class ShowListWindow
{
    static bool _showListLocaleHookInstalled;

    void EnsureShowListLocaleHook()
    {
        if (_showListLocaleHookInstalled)
            return;
        _showListLocaleHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForShowList;
        _windowEle?.RegisterCallback<DetachFromPanelEvent>(_ =>
        {
            FineageLocalization.LanguageChanged -= OnLocaleChangedForShowList;
            _showListLocaleHookInstalled = false;
        });
    }

    void OnLocaleChangedForShowList()
    {
        if (_windowEle == null || _windowEle.panel == null)
            return;
        ApplyShowListStaticLabels(_windowEle);
        ApplyShowListTitle();
    }

    public void ApplyShowListChrome()
    {
        EnsureShowListLocaleHook();
        ApplyShowListStaticLabels(_windowEle);
        ApplyShowListTitle();
    }

    void ApplyShowListTitle()
    {
        if (_windowEle == null)
            return;
        string title = ResolveShowListTitle();
        if (!string.IsNullOrEmpty(title))
            InterludeWindowTitleChrome.SetRuntimeWindowTitle(_windowEle, title);
    }

    public static string ResolveShowListTitle()
    {
        if (ShowListWindowCatalog.SysstringTitle > 0
            && TryGetShowListSysstring(ShowListWindowCatalog.SysstringTitle, out string sys))
            return sys;

        string fromCatalog = L10n.Get(ShowListWindowCatalog.UiKeyTitle);
        return fromCatalog == ShowListWindowCatalog.UiKeyTitle ? string.Empty : fromCatalog;
    }

    /// <summary>Paints prompt and footer buttons on ShowList UXML.</summary>
    public static void ApplyShowListStaticLabels(VisualElement root)
    {
        if (root == null)
            return;

        VisualElement host = root.name == "ShowListWnd" ? root : root.Q("ShowListWnd") ?? root;

        Label prompt = host.Q<Label>("textLabel");
        if (prompt != null)
        {
            string text = L10n.Get(ShowListWindowCatalog.UiKeyPrompt);
            if (string.IsNullOrEmpty(text) || text == ShowListWindowCatalog.UiKeyPrompt)
                Debug.LogError("[ShowListWindow] missing UI key \"" + ShowListWindowCatalog.UiKeyPrompt + "\".");
            else
                prompt.text = text;
        }

        TryApplyButtonLabel(host, "StartButton", ShowListWindowCatalog.SysstringStart);
        TryApplyButtonLabel(host, "CancelButton", DealerWindowCatalog.SysstringButtonCancel);
    }

    static void TryApplyButtonLabel(VisualElement root, string buttonName, int sysstringId)
    {
        Button button = root.Q<Button>(buttonName);
        if (button == null)
            return;
        try
        {
            InterludeButtonLabel.Apply(button, sysstringId, "ShowListWindow");
        }
        catch (InterludeDataMissingException ex)
        {
            Debug.LogError("[ShowListWindow] " + ex.Message);
        }
    }

    public static bool TryGetShowListSysstring(int sysstringId, out string text)
    {
        SysStringTable table = TablePacketServices.SysStrings;
        if (table == null)
        {
            Debug.LogError("[ShowListWindow] TablePacketServices.SysStrings is not loaded for id=" + sysstringId);
            text = null;
            return false;
        }

        text = table.Get(sysstringId);
        if (string.IsNullOrEmpty(text) || text.StartsWith("[text ", System.StringComparison.Ordinal))
        {
            Debug.LogError("[ShowListWindow] missing sysstring id=" + sysstringId);
            return false;
        }

        return true;
    }
}