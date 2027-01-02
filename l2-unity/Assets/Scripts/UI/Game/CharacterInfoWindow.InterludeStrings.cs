using UnityEngine;
using UnityEngine.UIElements;

public partial class CharacterInfoWindow
{
    static bool _localeHookInstalled;

    void EnsureDetailStatusLocaleHook()
    {
        if (_localeHookInstalled)
            return;
        _localeHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForDetailStatus;
    }

    void OnLocaleChangedForDetailStatus()
    {
        if (_windowEle == null || _windowEle.panel == null)
            return;

        ApplyDetailStatusStaticLabels();
        SelectMainTab(_mainTab, updateTitle: true);
        if (_windowTitleLabel != null && _mainTab == 1)
            L10nUiBinder.SetText(_windowTitleLabel, "ui.window.status");

        UpdateValues();
    }

    public void ApplyDetailStatusStaticLabels()
    {
        VisualElement root = _detailStatusWnd ?? _windowEle?.Q("DetailStatusWnd");
        if (root == null)
        {
            Debug.LogError(
                "[CharacterInfoWindow] DetailStatusWnd missing; static status labels were not localized.");
            return;
        }

        ApplyDetailStatusStaticLabels(root);
    }

    /// <summary>Applies DetailStatusWnd header labels (sysstring + UI catalog). Used at runtime and in EditMode tests.</summary>
    public static void ApplyDetailStatusStaticLabels(VisualElement detailStatusRoot)
    {
        if (detailStatusRoot == null)
            return;

        foreach ((string control, int sysstringId) in CharacterInfoWindowCatalog.DetailStatusSysstringLabels)
            ApplySysstringLabel(detailStatusRoot, control, sysstringId);

        foreach ((string control, string uiKey) in CharacterInfoWindowCatalog.DetailStatusUiKeys)
            ApplyUiCatalogLabel(detailStatusRoot, control, uiKey);
    }

    static void ApplySysstringLabel(VisualElement root, string controlName, int sysstringId)
    {
        Label label = root.Q<Label>(controlName);
        if (label == null)
        {
            Debug.LogError(
                "[CharacterInfoWindow] missing label \""
                + controlName
                + "\"; cannot paint sysstring "
                + sysstringId
                + ".");
            return;
        }

        if (!TryGetSysstring(sysstringId, out string text))
            return;
        label.text = text;
    }

    static void ApplyUiCatalogLabel(VisualElement root, string controlName, string uiKey)
    {
        Label label = root.Q<Label>(controlName);
        if (label == null)
        {
            Debug.LogError(
                "[CharacterInfoWindow] missing label \""
                + controlName
                + "\"; cannot paint UI key "
                + uiKey
                + ".");
            return;
        }

        string text = L10n.Get(uiKey);
        if (string.IsNullOrEmpty(text) || text == uiKey)
        {
            Debug.LogError(
                "[CharacterInfoWindow] missing UI localization key \""
                + uiKey
                + "\" for control \""
                + controlName
                + "\".");
            return;
        }

        label.text = text;
    }

    static bool TryGetSysstring(int sysstringId, out string text)
    {
        SysStringTable table = TablePacketServices.SysStrings;
        if (table == null)
        {
            Debug.LogError(
                "[CharacterInfoWindow] TablePacketServices.SysStrings is not loaded; sysstring "
                + sysstringId
                + " cannot be painted (table path=\""
                + InterludeButtonLabel.TablePath
                + "\").");
            text = null;
            return false;
        }

        text = table.Get(sysstringId);
        if (string.IsNullOrEmpty(text) || text.StartsWith("[text ", System.StringComparison.Ordinal))
        {
            Debug.LogError(
                "[CharacterInfoWindow] missing sysstring id="
                + sysstringId
                + " in table path=\""
                + InterludeButtonLabel.TablePath
                + "\".");
            return false;
        }

        return true;
    }

    static bool TryGetDefaultClanName(out string text) =>
        TryGetSysstring(CharacterInfoWindowCatalog.SysstringNoClan, out text);

    static bool TryGetDefaultRankName(out string text) =>
        TryGetSysstring(CharacterInfoWindowCatalog.SysstringDefaultRank, out text);
}