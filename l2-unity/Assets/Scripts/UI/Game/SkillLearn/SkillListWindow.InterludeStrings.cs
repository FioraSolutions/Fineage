using System;
using UnityEngine;
using UnityEngine.UIElements;

public partial class SkillListWindow
{
    static bool _skillListLocaleHookInstalled;

    void EnsureSkillListLocaleHook()
    {
        if (_skillListLocaleHookInstalled)
            return;
        _skillListLocaleHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForSkillListWindow;
    }

    void OnLocaleChangedForSkillListWindow()
    {
        if (_windowEle == null || _windowEle.panel == null)
            return;

        ApplySkillListTabHeaderLabels();
        VisualElement titleLabel = _windowEle.Q<Label>(InterludeWindowTitleChrome.TitleLabelName);
        if (titleLabel != null)
            L10nUiBinder.SetText(titleLabel, "ui.window.skills");
    }

    public void ApplySkillListStaticLabels()
    {
        EnsureSkillListLocaleHook();
        ApplySkillListTabHeaderLabels();
    }

    public static string ResolveTabHeaderText(string tabKey)
    {
        if (!TryGetTabSysstring(tabKey, out string text))
            return tabKey;
        return text;
    }

    void ApplySkillListTabHeaderLabels()
    {
        if (_builderTabs == null || _skillsPanelRoot == null)
            return;

        VisualElement tabView = _skillsPanelRoot.Q("InventoryTabView");
        if (tabView == null)
            return;

        VisualElement headerContainer = tabView.Q("tab-header-container");
        if (headerContainer == null)
            return;

        ApplyTabHeaderLabel(headerContainer, _activeName);
        ApplyTabHeaderLabel(headerContainer, _passiveName);
    }

    static void ApplyTabHeaderLabel(VisualElement headerContainer, string tabKey)
    {
        VisualElement header = headerContainer.Q(tabKey);
        if (header == null)
            return;

        Label label = header.Q<Label>();
        if (label == null)
            return;

        if (!TryGetTabSysstring(tabKey, out string text))
            return;
        label.text = text;
    }

    static bool TryGetTabSysstring(string tabKey, out string text)
    {
        text = null;
        if (string.IsNullOrEmpty(tabKey))
            return false;

        int sysstringId = tabKey switch
        {
            "Active" => SkillListWindowCatalog.SysstringTabActive,
            "Passive" => SkillListWindowCatalog.SysstringTabPassive,
            _ => -1,
        };

        if (sysstringId < 0)
        {
            Debug.LogError(
                "[SkillListWindow] unknown tab key \""
                + tabKey
                + "\"; no sysstring mapping for tab header.");
            return false;
        }

        return TryGetSysstring(sysstringId, out text);
    }

    static bool TryGetSysstring(int sysstringId, out string text)
    {
        SysStringTable table = TablePacketServices.SysStrings;
        if (table == null)
        {
            Debug.LogError(
                "[SkillListWindow] TablePacketServices.SysStrings is not loaded; sysstring "
                + sysstringId
                + " cannot be painted (table path=\""
                + InterludeButtonLabel.TablePath
                + "\").");
            text = null;
            return false;
        }

        text = table.Get(sysstringId);
        if (string.IsNullOrEmpty(text) || text.StartsWith("[text ", StringComparison.Ordinal))
        {
            Debug.LogError(
                "[SkillListWindow] missing sysstring id="
                + sysstringId
                + " in table path=\""
                + InterludeButtonLabel.TablePath
                + "\".");
            return false;
        }

        return true;
    }
}