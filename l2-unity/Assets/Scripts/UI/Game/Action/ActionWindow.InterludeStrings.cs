using UnityEngine;
using UnityEngine.UIElements;

public partial class ActionWindow
{
    static bool _localeHookInstalled;

    void EnsureActionLocaleHook()
    {
        if (_localeHookInstalled)
            return;
        _localeHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForActionWindow;
    }

    void OnLocaleChangedForActionWindow()
    {
        if (_windowEle == null || _windowEle.panel == null)
            return;

        ApplyCategoryStaticLabels(_windowEle);
    }

    public void ApplyCategoryStaticLabels()
    {
        if (_windowEle == null)
            return;
        ApplyCategoryStaticLabels(_windowEle);
    }

    /// <summary>Paints ActionWnd section titles (sysstring table). Used at runtime and in EditMode tests.</summary>
    public static void ApplyCategoryStaticLabels(VisualElement actionWndRoot)
    {
        if (actionWndRoot == null)
            return;

        VisualElement host = actionWndRoot.name == "ActionWnd" ? actionWndRoot : actionWndRoot.Q("ActionWnd");
        if (host == null)
            host = actionWndRoot;

        foreach ((string control, int sysstringId) in ActionWindowCatalog.CategorySysstringLabels)
            ApplySysstringLabel(host, control, sysstringId);
    }

    static void ApplySysstringLabel(VisualElement root, string controlName, int sysstringId)
    {
        Label label = root.Q<Label>(controlName);
        if (label == null)
        {
            Debug.LogError(
                "[ActionWindow] missing label \""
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
                "[ActionWindow] TablePacketServices.SysStrings is not loaded; sysstring "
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
                "[ActionWindow] missing sysstring id="
                + sysstringId
                + " in table path=\""
                + InterludeButtonLabel.TablePath
                + "\".");
            return false;
        }

        return true;
    }
}