using UnityEngine;
using UnityEngine.UIElements;

public partial class SkillLearnWindow
{
    static bool _skillLearnLocaleHookInstalled;

    void EnsureSkillLearnLocaleHook()
    {
        if (_skillLearnLocaleHookInstalled)
            return;
        _skillLearnLocaleHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForSkillLearnWindow;
        _windowEle?.RegisterCallback<DetachFromPanelEvent>(_ =>
        {
            FineageLocalization.LanguageChanged -= OnLocaleChangedForSkillLearnWindow;
            _skillLearnLocaleHookInstalled = false;
        });
    }

    void OnLocaleChangedForSkillLearnWindow()
    {
        if (_windowEle == null || _windowEle.panel == null)
            return;
        ApplySkillLearnChrome();
    }

    public void ApplySkillLearnChrome()
    {
        EnsureSkillLearnLocaleHook();
        string title = ResolveSkillLearnTitle();
        if (!string.IsNullOrEmpty(title))
            InterludeWindowTitleChrome.SetRuntimeWindowTitle(_windowEle, title);
        ApplySkillLearnListStaticLabels(_windowEle);
    }

    public static string ResolveSkillLearnTitle() =>
        TryGetSysstring(SkillLearnWindowCatalog.SysstringWindowTitle, out string title) ? title : string.Empty;

    public static void ApplySkillLearnListStaticLabels(VisualElement root)
    {
        if (root == null)
            return;

        VisualElement host = root.name == "SkillLearnWnd" ? root : root.Q("SkillLearnWnd") ?? root;
        SetLabelUi(host, "labelNameWindow", SkillLearnWindowCatalog.UiKeySkillsSection);
        SetSpCaption(host, "labelSpName");
    }

    static void SetSpCaption(VisualElement root, string control)
    {
        Label label = root.Q<Label>(control);
        if (label == null)
            return;
        if (!TryGetSysstring(SkillLearnWindowCatalog.SysstringSp, out string sp))
            return;
        label.text = sp + ":";
    }

    static void SetLabelUi(VisualElement root, string control, string uiKey)
    {
        Label label = root.Q<Label>(control);
        if (label == null)
            return;
        string text = L10n.Get(uiKey);
        if (string.IsNullOrEmpty(text) || text == uiKey)
        {
            Debug.LogError("[SkillLearnWindow] missing UI key \"" + uiKey + "\" for " + control + ".");
            return;
        }

        label.text = text;
    }

    static bool TryGetSysstring(int sysstringId, out string text)
    {
        SysStringTable table = TablePacketServices.SysStrings;
        if (table == null)
        {
            Debug.LogError("[SkillLearnWindow] TablePacketServices.SysStrings is not loaded for id=" + sysstringId);
            text = null;
            return false;
        }

        text = table.Get(sysstringId);
        if (string.IsNullOrEmpty(text) || text.StartsWith("[text ", System.StringComparison.Ordinal))
        {
            Debug.LogError("[SkillLearnWindow] missing sysstring id=" + sysstringId + ".");
            return false;
        }

        return true;
    }
}