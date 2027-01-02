using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Paints static chrome labels on tooltip UXML templates.</summary>
public static class ToolTipWindowInterludeStrings
{
    public static void ApplyTemplateChrome(VisualElement templateRoot)
    {
        if (templateRoot == null)
            return;

        foreach (ToolTipWindowCatalog.LabelBinding binding in ToolTipWindowCatalog.SharedItemLabels)
            ApplyLabelBinding(templateRoot, binding);
        foreach (ToolTipWindowCatalog.LabelBinding binding in ToolTipWindowCatalog.SkillLabels)
            ApplyLabelBinding(templateRoot, binding);
        foreach (ToolTipWindowCatalog.LabelBinding binding in ToolTipWindowCatalog.SetEffectLabels)
            ApplyLabelBinding(templateRoot, binding);
        foreach (ToolTipWindowCatalog.LabelBinding binding in ToolTipWindowCatalog.AbnormalLabels)
            ApplyLabelBinding(templateRoot, binding);

        // Second skill timing row shares name TimeLabel in UXML.
        Label reuse = templateRoot.Q<Label>("TimeLabel", className: "il-native-tooltip-skill-timelabel-2");
        if (reuse != null)
            PaintLabel(reuse, ToolTipWindowCatalog.UiKeyReuseTime, " :", 0);
    }

    static void ApplyLabelBinding(VisualElement root, ToolTipWindowCatalog.LabelBinding binding)
    {
        Label label = root.Q<Label>(binding.ControlName);
        if (label == null)
            return;
        if (binding.UsesUiKey)
            PaintLabel(label, binding.UiKey, binding.Suffix, sysstringId: 0);
        else
            PaintLabel(label, uiKey: null, binding.Suffix, binding.SysstringId);
    }

    static void PaintLabel(Label label, string uiKey, string suffix, int sysstringId)
    {
        string text;
        if (!string.IsNullOrEmpty(uiKey))
        {
            text = L10n.Get(uiKey);
            if (string.IsNullOrEmpty(text) || text == uiKey)
            {
                Debug.LogError("[ToolTipWindow] missing UI localization key \"" + uiKey + "\".");
                return;
            }
        }
        else
        {
            if (!TryGetSysstring(sysstringId, out text))
                return;
        }

        if (!string.IsNullOrEmpty(suffix))
            text += suffix;
        label.text = text;
    }

    public static bool TryGetSysstring(int sysstringId, out string text)
    {
        SysStringTable table = TablePacketServices.SysStrings;
        if (table == null)
        {
            Debug.LogError("[ToolTipWindow] TablePacketServices.SysStrings is not loaded for id=" + sysstringId);
            text = null;
            return false;
        }

        text = table.Get(sysstringId);
        if (string.IsNullOrEmpty(text) || text.StartsWith("[text ", System.StringComparison.Ordinal))
        {
            Debug.LogError("[ToolTipWindow] missing sysstring id=" + sysstringId);
            return false;
        }

        return true;
    }
}