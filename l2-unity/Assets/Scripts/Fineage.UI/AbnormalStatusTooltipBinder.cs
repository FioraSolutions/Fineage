using System;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Binds <see cref="ReturnTooltip_NTT_ABNORMALSTATUS"/> layout (Interlude ToolTip.uc) onto <c>ToolTipAbnormalStatus</c> UXML.
/// </summary>
public static class AbnormalStatusTooltipBinder
{
    public const int SysStringLevel = 88;
    public const int SysStringRemaining = 1199;

    public const string AbnormalTooltipClass = "il-abnormal-tooltip";

    public static void Bind(
        TemplateContainer template,
        int skillId,
        int wireLevel,
        float remainingSeconds,
        Func<int, string> resolveSysString,
        ISkillNameTable skillNames,
        string secondsSuffix = "s")
    {
        if (template == null || skillId <= 0)
            return;

        var root = template.Q<VisualElement>(className: AbnormalTooltipClass)
                   ?? template.Q<VisualElement>(className: "content");
        if (root == null)
            return;

        int level = AbnormalEffectTooltipBuilder.ResolveSkillLevel(skillId, wireLevel);
        SkillNameData nameData = skillNames?.GetName(skillId, level);
        _ = skillGrps;

        var nameLabel = template.Q<Label>("abnormalName");
        if (nameLabel != null)
        {
            nameLabel.text = !string.IsNullOrEmpty(nameData?.Name) ? nameData.Name : "Skill " + skillId;
            nameLabel.style.whiteSpace = WhiteSpace.Normal;
        }

        var additional = template.Q<Label>("abnormalAdditional");
        if (additional != null)
            additional.style.display = DisplayStyle.None;

        var levelPrefix = template.Q<Label>("levelPrefix");
        var levelValue = template.Q<Label>("levelValue");
        if (levelPrefix != null)
            levelPrefix.text = resolveSysString(SysStringLevel);
        if (levelValue != null)
            levelValue.text = " " + level;

        var remainRow = template.Q<VisualElement>("remainRow");
        var remainPrefix = template.Q<Label>("remainPrefix");
        var remainValue = template.Q<Label>("remainValue");
        bool showRemain = remainingSeconds > 0f;
        if (remainRow != null)
            remainRow.style.display = showRemain ? DisplayStyle.Flex : DisplayStyle.None;
        if (showRemain)
        {
            if (remainPrefix != null)
                remainPrefix.text = resolveSysString(SysStringRemaining);
            if (remainValue != null)
            {
                remainValue.text = BuffRemainingTimeFormatter.FormatCeil(
                    remainingSeconds,
                    resolveSysString,
                    secondsSuffix);
            }
        }

        var desc = template.Q<Label>("abnormalDesc");
        if (desc != null)
        {
            string description = nameData?.Desc;
            bool showDesc = !string.IsNullOrEmpty(description);
            desc.style.display = showDesc ? DisplayStyle.Flex : DisplayStyle.None;
            desc.style.whiteSpace = WhiteSpace.Normal;
            if (showDesc)
                desc.text = description;
        }

        root.style.minWidth = 144;
    }

    public static void UpdateRemainingSeconds(
        TemplateContainer template,
        float remainingSeconds,
        Func<int, string> resolveSysString,
        string secondsSuffix = "s")
    {
        var remainRow = template.Q<VisualElement>("remainRow");
        var remainValue = template.Q<Label>("remainValue");
        bool showRemain = remainingSeconds > 0f;
        if (remainRow != null)
            remainRow.style.display = showRemain ? DisplayStyle.Flex : DisplayStyle.None;
        if (!showRemain || remainValue == null)
            return;
        remainValue.text = BuffRemainingTimeFormatter.FormatCeil(
            remainingSeconds,
            resolveSysString,
            secondsSuffix);
    }
}