using UnityEngine;
using UnityEngine.UIElements;

public partial class DescriptionSkillWindow
{
    static bool _skillDescLocaleHookInstalled;

    void EnsureDescriptionSkillLocaleHook()
    {
        if (_skillDescLocaleHookInstalled)
            return;
        _skillDescLocaleHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForDescriptionSkill;
        _windowEle?.RegisterCallback<DetachFromPanelEvent>(_ =>
        {
            FineageLocalization.LanguageChanged -= OnLocaleChangedForDescriptionSkill;
            _skillDescLocaleHookInstalled = false;
        });
    }

    void OnLocaleChangedForDescriptionSkill()
    {
        if (_windowEle == null || _windowEle.panel == null)
            return;
        ApplyDescriptionSkillChrome();
    }

    public void ApplyDescriptionSkillChrome()
    {
        EnsureDescriptionSkillLocaleHook();
        string title = ResolveDescriptionSkillTitle();
        if (!string.IsNullOrEmpty(title))
            InterludeWindowTitleChrome.SetRuntimeWindowTitle(_windowEle, title);
        ApplyDescriptionSkillStaticLabels(_windowEle);
    }

    public static string ResolveDescriptionSkillTitle() =>
        TryGetSysstring(DescriptionSkillWindowCatalog.SysstringWindowTitle, out string title) ? title : string.Empty;

    public static void ApplyDescriptionSkillStaticLabels(VisualElement root)
    {
        if (root == null)
            return;

        VisualElement host = root.name == "DescriptionSkillWnd" ? root : root.Q("DescriptionSkillWnd") ?? root;

        SetLabelUi(host.Q<VisualElement>("Head"), "labelNameWindow", DescriptionSkillWindowCatalog.UiKeyDescriptionTitle);
        SetLabelWithColon(host, "lvlHeader", DescriptionSkillWindowCatalog.SysstringLevel);
        SetLabelUi(host, "reqHeader", DescriptionSkillWindowCatalog.UiKeyRequiresMp);
        SetLabelWithColon(host, "rangeHeader", DescriptionSkillWindowCatalog.SysstringRange);
        SetLabelSysstring(host.Q<VisualElement>("Conditions"), "labelNameWindow", DescriptionSkillWindowCatalog.SysstringLearningCondition);
        SetLabelWithColon(host, "spHeader", DescriptionSkillWindowCatalog.SysstringRequiredSp);
        SetSpCaption(host, "labelSpName");

        TryApplyButton(host, "LearnButton", DescriptionSkillWindowCatalog.SysstringButtonLearn);
        TryApplyBackButton(host, "BackButton");
    }

    static void SetLabelUi(VisualElement scope, string control, string uiKey)
    {
        if (scope == null)
            return;
        Label label = scope.Q<Label>(control);
        if (label == null)
            return;

        string text = L10n.Get(uiKey);
        if (string.IsNullOrEmpty(text) || text == uiKey)
        {
            Debug.LogError("[DescriptionSkillWindow] missing UI key \"" + uiKey + "\" for " + control + ".");
            return;
        }

        label.text = text;
    }

    static void SetLabelSysstring(VisualElement scope, string control, int sysstringId)
    {
        if (scope == null)
            return;
        Label label = scope.Q<Label>(control);
        if (label == null)
            return;
        if (!TryGetSysstring(sysstringId, out string text))
            return;
        label.text = text;
    }

    static void SetLabelWithColon(VisualElement root, string control, int sysstringId)
    {
        Label label = root.Q<Label>(control);
        if (label == null)
            return;
        if (!TryGetSysstring(sysstringId, out string text))
            return;
        label.text = text + " :";
    }

    static void SetSpCaption(VisualElement root, string control)
    {
        Label label = root.Q<Label>(control);
        if (label == null)
            return;
        if (!TryGetSysstring(DescriptionSkillWindowCatalog.SysstringSp, out string sp))
            return;
        label.text = sp + ":";
    }

    static void TryApplyButton(VisualElement root, string buttonName, int sysstringId)
    {
        Button button = root.Q<Button>(buttonName);
        if (button == null)
            return;
        try
        {
            InterludeButtonLabel.Apply(button, sysstringId, "DescriptionSkillWindow");
        }
        catch (InterludeDataMissingException ex)
        {
            Debug.LogError("[DescriptionSkillWindow] " + ex.Message);
        }
    }

    static void TryApplyBackButton(VisualElement root, string buttonName)
    {
        Button button = root.Q<Button>(buttonName);
        if (button == null)
            return;
        string text = L10n.Get(DescriptionSkillWindowCatalog.UiKeyBack);
        if (string.IsNullOrEmpty(text) || text == DescriptionSkillWindowCatalog.UiKeyBack)
        {
            Debug.LogError(
                "[DescriptionSkillWindow] missing UI key \""
                + DescriptionSkillWindowCatalog.UiKeyBack
                + "\" for "
                + buttonName
                + ".");
            return;
        }

        Label label = button.Q<Label>("ButtonLabel");
        if (label != null)
            label.text = text;
    }

    static bool TryGetSysstring(int sysstringId, out string text)
    {
        SysStringTable table = TablePacketServices.SysStrings;
        if (table == null)
        {
            Debug.LogError(
                "[DescriptionSkillWindow] TablePacketServices.SysStrings is not loaded for id="
                + sysstringId);
            text = null;
            return false;
        }

        text = table.Get(sysstringId);
        if (string.IsNullOrEmpty(text) || text.StartsWith("[text ", System.StringComparison.Ordinal))
        {
            Debug.LogError("[DescriptionSkillWindow] missing sysstring id=" + sysstringId + ".");
            return false;
        }

        return true;
    }
}