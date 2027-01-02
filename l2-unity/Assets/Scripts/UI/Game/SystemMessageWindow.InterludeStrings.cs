using UnityEngine.UIElements;

public partial class SystemMessageWindow
{
    static bool _sysMsgLocaleHookInstalled;

    void EnsureSystemMessageLocaleHook()
    {
        if (_sysMsgLocaleHookInstalled)
            return;
        _sysMsgLocaleHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForSystemMessage;
        _windowEle?.RegisterCallback<DetachFromPanelEvent>(_ =>
        {
            FineageLocalization.LanguageChanged -= OnLocaleChangedForSystemMessage;
            _sysMsgLocaleHookInstalled = false;
        });
    }

    void OnLocaleChangedForSystemMessage()
    {
        if (_windowEle == null || _windowEle.panel == null)
            return;
        ApplySystemMessageStaticLabels(_windowEle);
    }

    public void ApplySystemMessageChrome()
    {
        EnsureSystemMessageLocaleHook();
        ApplySystemMessageStaticLabels(_windowEle);
    }

    /// <summary>OK/Cancel on dialog and dropdown templates (header text is dynamic).</summary>
    public static void ApplySystemMessageStaticLabels(VisualElement root)
    {
        if (root == null)
            return;

        Label dropdownTitle = root.Q<Label>("labelText");
        if (dropdownTitle != null
            && string.Equals(dropdownTitle.text, "Select a Unit", System.StringComparison.Ordinal))
        {
            string title = L10n.Get(SystemMessageWindowCatalog.UiKeySelectUnit);
            if (!string.IsNullOrEmpty(title) && title != SystemMessageWindowCatalog.UiKeySelectUnit)
                dropdownTitle.text = title;
        }

        TryApplyButton(root, "OkButton", DealerWindowCatalog.SysstringButtonOk);
        TryApplyButton(root, "CancelButton", DealerWindowCatalog.SysstringButtonCancel);
    }

    static void TryApplyButton(VisualElement root, string buttonName, int sysstringId)
    {
        Button button = root.Q<Button>(buttonName);
        if (button == null)
            return;
        try
        {
            InterludeButtonLabel.Apply(button, sysstringId, "SystemMessageWindow");
        }
        catch (InterludeDataMissingException ex)
        {
            UnityEngine.Debug.LogError("[SystemMessageWindow] " + ex.Message);
        }
    }
}