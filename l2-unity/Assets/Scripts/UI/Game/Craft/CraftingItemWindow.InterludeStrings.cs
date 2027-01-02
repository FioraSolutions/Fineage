using UnityEngine;
using UnityEngine.UIElements;

public partial class CraftingItemWindow
{
    static bool _localeHookInstalled;

    void EnsureCraftingItemLocaleHook()
    {
        if (_localeHookInstalled)
            return;
        _localeHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForCraftingItem;
        _windowEle?.RegisterCallback<DetachFromPanelEvent>(_ =>
        {
            FineageLocalization.LanguageChanged -= OnLocaleChangedForCraftingItem;
            _localeHookInstalled = false;
        });
    }

    void OnLocaleChangedForCraftingItem()
    {
        if (_windowEle == null || _windowEle.panel == null)
            return;
        ApplyCraftingItemChrome();
    }

    public void ApplyCraftingItemChrome()
    {
        EnsureCraftingItemLocaleHook();
        string title = ResolveCraftingItemTitle();
        if (!string.IsNullOrEmpty(title))
            InterludeWindowTitleChrome.SetRuntimeWindowTitle(_windowEle, title);
        ApplyCraftingItemStaticLabels(_windowEle);
    }

    public static string ResolveCraftingItemTitle() =>
        TryGetSysstring(CraftingItemWindowCatalog.SysstringWindowTitle, out string title) ? title : string.Empty;

    public static void ApplyCraftingItemStaticLabels(VisualElement root)
    {
        if (root == null)
            return;

        VisualElement host = root.name == "CraftingItemWnd" ? root : root.Q("CraftingItemWnd") ?? root;

        SetLabelSysstring(host, "labelMp", CraftingItemWindowCatalog.SysstringMp);
        SetLabelSysstring(host, "labeMp", CraftingItemWindowCatalog.SysstringMp);
        SetLabelSysstring(host, "labelChance", CraftingItemWindowCatalog.SysstringSuccessRate);
        SetLabelUi(host, "labelMaterials", CraftingItemWindowCatalog.UiKeyMaterials);
        SetLabelUi(host, "labelReceive", CraftingItemWindowCatalog.UiKeyReceive);
        SetLabelSysstring(host, "labelResult", CraftingItemWindowCatalog.SysstringResult);
        SetLabelSysstring(host, "labelQuantity", CraftingItemWindowCatalog.SysstringQuantity);

        TryApplyButton(host, "CreateButton", CraftingItemWindowCatalog.SysstringButtonCreate);
        TryApplyButton(host, "CloseButton", CraftingItemWindowCatalog.SysstringButtonClose);
        TryApplyBackButton(host, "BackButton");
    }

    static void TryApplyBackButton(VisualElement root, string buttonName)
    {
        Button button = root.Q<Button>(buttonName);
        if (button == null)
            return;
        string text = L10n.Get(CraftingItemWindowCatalog.UiKeyBack);
        if (string.IsNullOrEmpty(text) || text == CraftingItemWindowCatalog.UiKeyBack)
        {
            Debug.LogError(
                "[CraftingItemWindow] missing UI key \""
                + CraftingItemWindowCatalog.UiKeyBack
                + "\" for "
                + buttonName
                + ".");
            return;
        }

        Label label = button.Q<Label>("ButtonLabel");
        if (label != null)
            label.text = text;
        button.text = text;
    }

    static void SetLabelSysstring(VisualElement root, string control, int sysstringId)
    {
        Label label = root.Q<Label>(control);
        if (label == null)
            return;
        if (!TryGetSysstring(sysstringId, out string text))
            return;
        label.text = text;
    }

    static void SetLabelUi(VisualElement root, string control, string uiKey)
    {
        Label label = root.Q<Label>(control);
        if (label == null)
            return;
        string text = L10n.Get(uiKey);
        if (string.IsNullOrEmpty(text) || text == uiKey)
        {
            Debug.LogError("[CraftingItemWindow] missing UI key \"" + uiKey + "\" for " + control + ".");
            return;
        }

        label.text = text;
    }

    static void TryApplyButton(VisualElement root, string buttonName, int sysstringId)
    {
        Button button = root.Q<Button>(buttonName);
        if (button == null)
            return;
        try
        {
            InterludeButtonLabel.Apply(button, sysstringId, "CraftingItemWindow");
        }
        catch (InterludeDataMissingException ex)
        {
            Debug.LogError("[CraftingItemWindow] " + ex.Message);
        }
    }

    static bool TryGetSysstring(int sysstringId, out string text)
    {
        SysStringTable table = TablePacketServices.SysStrings;
        if (table == null)
        {
            Debug.LogError(
                "[CraftingItemWindow] TablePacketServices.SysStrings is not loaded for id="
                + sysstringId
                + ".");
            text = null;
            return false;
        }

        text = table.Get(sysstringId);
        if (string.IsNullOrEmpty(text) || text.StartsWith("[text ", System.StringComparison.Ordinal))
        {
            Debug.LogError("[CraftingItemWindow] missing sysstring id=" + sysstringId + ".");
            return false;
        }

        return true;
    }
}