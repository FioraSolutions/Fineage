using UnityEngine;
using UnityEngine.UIElements;

public partial class TargetWindow
{
    static bool _localeHookInstalled;

    void EnsureTargetLocaleHook()
    {
        if (_localeHookInstalled)
            return;
        _localeHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForTargetWindow;
    }

    void OnLocaleChangedForTargetWindow()
    {
        if (_windowEle == null || _windowEle.panel == null)
            return;

        ApplyPledgeStaticLabels(_windowEle);
        _pledgeSignature = null;
        RefreshPledgeLabels();
    }

    public void ApplyPledgeStaticLabels()
    {
        if (_windowEle == null)
            return;
        ApplyPledgeStaticLabels(_windowEle);
    }

    /// <summary>Paints TargetStatusWnd clan/ally header captions (sysstring table).</summary>
    public static void ApplyPledgeStaticLabels(VisualElement targetWndRoot)
    {
        if (targetWndRoot == null)
            return;

        VisualElement host = targetWndRoot.name == TargetWindowLayoutName
            ? targetWndRoot
            : targetWndRoot.Q(TargetWindowLayoutName);
        if (host == null)
            host = targetWndRoot;

        foreach ((string control, int sysstringId) in TargetWindowCatalog.PledgeHeaderSysstrings)
            ApplySysstringLabel(host, control, sysstringId);
    }

    public static string ResolveNoClanPlaceholder()
    {
        if (!TryGetSysstring(TargetWindowCatalog.SysstringNoClan, out string text))
            return string.Empty;
        return text;
    }

    public static string ResolveNoAlliancePlaceholder()
    {
        string text = L10n.Get(TargetWindowCatalog.UiKeyNoAlliance);
        if (string.IsNullOrEmpty(text) || text == TargetWindowCatalog.UiKeyNoAlliance)
        {
            Debug.LogError(
                "[TargetWindow] missing UI localization key \""
                + TargetWindowCatalog.UiKeyNoAlliance
                + "\" for empty alliance placeholder.");
            return string.Empty;
        }

        return text;
    }

    static void ApplySysstringLabel(VisualElement root, string controlName, int sysstringId)
    {
        Label label = root.Q<Label>(controlName);
        if (label == null)
        {
            Debug.LogError(
                "[TargetWindow] missing label \""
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

    static bool TryGetSysstring(int sysstringId, out string text)
    {
        SysStringTable table = TablePacketServices.SysStrings;
        if (table == null)
        {
            Debug.LogError(
                "[TargetWindow] TablePacketServices.SysStrings is not loaded; sysstring "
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
                "[TargetWindow] missing sysstring id="
                + sysstringId
                + " in table path=\""
                + InterludeButtonLabel.TablePath
                + "\".");
            return false;
        }

        return true;
    }
}