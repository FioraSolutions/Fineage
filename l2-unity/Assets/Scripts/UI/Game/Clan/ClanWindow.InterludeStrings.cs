using UnityEngine;
using UnityEngine.UIElements;

public partial class ClanWindow
{
    static bool _clanLocaleHookInstalled;

    void EnsureClanLocaleHook()
    {
        if (_clanLocaleHookInstalled)
            return;
        _clanLocaleHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForClanWindow;
    }

    void OnLocaleChangedForClanWindow()
    {
        if (_windowEle == null || _windowEle.panel == null)
            return;

        VisualElement masterClanWnd = _windowEle.Q("MasterClanWnd");
        if (masterClanWnd != null)
        {
            ApplyMasterClanStaticLabels(masterClanWnd);
            Label title = masterClanWnd.Q<Label>(InterludeWindowTitleChrome.TitleLabelName);
            if (title != null)
                L10nUiBinder.SetText(title, "ui.window.clan");
        }

        if (_detailedInfoElement != null)
            ApplyDetailedClanSubtreeStaticLabels(_detailedInfoElement);
    }

    public void ApplyClanWindowStaticLabels()
    {
        EnsureClanLocaleHook();
        VisualElement masterClanWnd = _windowEle?.Q("MasterClanWnd");
        if (masterClanWnd != null)
            ApplyMasterClanStaticLabels(masterClanWnd);
    }

    /// <summary>Paints MasterClanWnd labels (sysstring + UI catalog). Used at runtime and in EditMode tests.</summary>
    public static void ApplyMasterClanStaticLabels(VisualElement masterClanRoot)
    {
        if (masterClanRoot == null)
            return;

        VisualElement host = masterClanRoot.name == "MasterClanWnd"
            ? masterClanRoot
            : masterClanRoot.Q("MasterClanWnd") ?? masterClanRoot;

        foreach ((string control, int sysstringId) in ClanWindowCatalog.MasterClanSysstringLabels)
            ApplySysstringLabel(host, control, sysstringId, "MasterClanWnd");

        foreach ((string control, string uiKey) in ClanWindowCatalog.MasterClanUiKeys)
            ApplyUiCatalogLabel(host, control, uiKey, "MasterClanWnd");
    }

    /// <summary>Paints static labels on any mounted detailed-clan panel under <paramref name="root"/>.</summary>
    public static void ApplyDetailedClanSubtreeStaticLabels(VisualElement root)
    {
        if (root == null)
            return;

        foreach ((string control, int sysstringId) in ClanWindowCatalog.DetailedClanSysstringLabels)
            ApplySysstringLabel(root, control, sysstringId, "ClanDetailed");

        foreach ((string control, string uiKey) in ClanWindowCatalog.DetailedClanUiKeys)
        {
            if (control == "DelTitleButton")
            {
                ApplyUiCatalogButtonLabel(root, control, uiKey, "ClanDetailed");
                continue;
            }

            ApplyUiCatalogLabel(root, control, uiKey, "ClanDetailed");
        }

        ApplySysstringButtonLabel(root, "NotificationButton", ClanWindowCatalog.SysstringInvite, "ClanDetailed");

        foreach ((string control, int sysstringId) in ClanWindowCatalog.DetailedClanOkButtonSysstrings)
        {
            Button button = root.Q<Button>(control);
            if (button == null)
                continue;
            Label label = button.Q<Label>("ButtonLabel");
            if (label == null)
                continue;
            if (!TryGetSysstring(sysstringId, out string text, "ClanDetailed"))
                continue;
            label.text = text;
        }
    }

    public static string ResolvePrivilegePanelHeader(int index)
    {
        if (index < 0 || index >= ClanWindowCatalog.PrivilegePanelHeaderSysstrings.Length)
        {
            Debug.LogError(
                "[ClanWindow] privilege panel header index "
                + index
                + " is out of range.");
            return string.Empty;
        }

        if (index == 2)
        {
            string castle = L10n.Get(ClanWindowCatalog.UiKeyCastleFortressPrivileges);
            return string.IsNullOrEmpty(castle) || castle == ClanWindowCatalog.UiKeyCastleFortressPrivileges
                ? string.Empty
                : castle;
        }

        int sysstringId = ClanWindowCatalog.PrivilegePanelHeaderSysstrings[index];
        return TryGetSysstring(sysstringId, out string text, "ClanWindow") ? text : string.Empty;
    }

    static void ApplySysstringLabel(VisualElement root, string controlName, int sysstringId, string logPrefix)
    {
        Label label = root.Q<Label>(controlName);
        if (label == null)
            return;

        if (!TryGetSysstring(sysstringId, out string text, logPrefix))
            return;
        label.text = text;
    }

    static void ApplySysstringButtonLabel(VisualElement root, string buttonName, int sysstringId, string logPrefix)
    {
        Button button = root.Q<Button>(buttonName);
        if (button == null)
            return;
        try
        {
            InterludeButtonLabel.Apply(button, sysstringId, logPrefix);
        }
        catch (InterludeDataMissingException ex)
        {
            Debug.LogError("[" + logPrefix + "] " + ex.Message);
        }
    }

    static void ApplyUiCatalogButtonLabel(VisualElement root, string buttonName, string uiKey, string logPrefix)
    {
        Button button = root.Q<Button>(buttonName);
        if (button == null)
            return;

        Label label = button.Q<Label>("ButtonLabel") ?? button.Q<Label>();
        if (label == null)
            return;

        string text = L10n.Get(uiKey);
        if (string.IsNullOrEmpty(text) || text == uiKey)
        {
            Debug.LogError(
                "[" + logPrefix + "] missing UI localization key \""
                + uiKey
                + "\" for button \""
                + buttonName
                + "\".");
            return;
        }

        label.text = text;
    }

    static void ApplyUiCatalogLabel(VisualElement root, string controlName, string uiKey, string logPrefix)
    {
        Label label = root.Q<Label>(controlName);
        if (label == null)
            return;

        string text = L10n.Get(uiKey);
        if (string.IsNullOrEmpty(text) || text == uiKey)
        {
            Debug.LogError(
                "[" + logPrefix + "] missing UI localization key \""
                + uiKey
                + "\" for control \""
                + controlName
                + "\".");
            return;
        }

        label.text = text;
    }

    static bool TryGetSysstring(int sysstringId, out string text, string logPrefix)
    {
        SysStringTable table = TablePacketServices.SysStrings;
        if (table == null)
        {
            Debug.LogError(
                "[" + logPrefix + "] TablePacketServices.SysStrings is not loaded; sysstring "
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
                "[" + logPrefix + "] missing sysstring id="
                + sysstringId
                + " in table path=\""
                + InterludeButtonLabel.TablePath
                + "\".");
            return false;
        }

        return true;
    }
}