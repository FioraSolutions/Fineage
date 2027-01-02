using System.Text;
using UnityEngine;
using UnityEngine.UIElements;
using System;
using System.Collections;

public partial class TargetWindow
{
    // TargetStatusWnd.uc UpdateNpcInfoTree: each property icon is 15x15 (lines 543-544).
    bool TryAddPropertyIcon(int skillId, int level)
    {
        Skillgrp skill = SkillGrps != null
            ? SkillGrps.GetSkill(skillId, level)
            : null;
        SkillNameData nameData = SkillNames != null
            ? SkillNames.GetName(skillId, level)
            : null;

        var icon = new VisualElement { pickingMode = PickingMode.Position };
        icon.AddToClassList("l2-abnormal-icon");
        icon.AddToClassList("target-property-icon");

        bool painted = skill != null && L2SlotIconView.TrySetNamedIcon(icon, skill.Icon);
        if (!painted)
            painted = L2SlotIconView.TrySetNamedIcon(icon, "icon.skill" + skillId);
        if (!painted)
            painted = L2SlotIconView.TrySetNamedIcon(icon, "skill" + skillId);

        // Skip property rows that would only show NO IMAGE.
        if (!painted)
            return false;

        string tip = BuildPropertyTooltip(nameData, skillId, level, _boundNpcId);
        if (!string.IsNullOrEmpty(tip))
        {
            var manipulator = new TooltipManipulator(icon, tip);
            icon.AddManipulator(manipulator);
            _propertyTooltipManipulators.Add(manipulator);
        }

        _propertiesRow.Add(icon);
        return true;
    }

    /// <summary>
    /// Interlude TargetStatusWnd.uc SetNpcInfoTooltip (lines 555-586):
    /// shows the skill's name from skillname-e for (skillId, level) without a "Lv.N" suffix
    /// (mob property levels are tier/race enum indices, not spell levels), followed by the
    /// description on a new line when non-empty.
    /// </summary>
    public static string BuildPropertyTooltip(SkillNameData nameData, int skillId, int level, int npcId)
    {
        if (nameData == null)
        {
            Debug.LogError(
                "[TargetWindow] skillname missing for npc property skillId=" + skillId +
                " level=" + level + " npcId=" + npcId);
            return string.Empty;
        }

        var sb = new StringBuilder();
        string name = nameData.Name != null ? nameData.Name.Trim() : string.Empty;
        string desc = nameData.Desc != null ? nameData.Desc.Trim() : string.Empty;
        if (string.Equals(desc, "none", StringComparison.OrdinalIgnoreCase))
            desc = string.Empty;

        if (!string.IsNullOrEmpty(name))
            sb.Append(name);
        if (!string.IsNullOrEmpty(desc))
        {
            if (sb.Length > 0)
                sb.Append('\n');
            sb.Append(desc);
        }

        if (sb.Length == 0)
        {
            Debug.LogError(
                "[TargetWindow] skillname missing for npc property skillId=" + skillId +
                " level=" + level + " npcId=" + npcId);
            return string.Empty;
        }

        return sb.ToString();
    }

    void ClearProperties()
    {
        DismissNpcInfoTooltips();
        _boundObjectId = -1;
        _boundNpcId = -1;
        if (_propertiesRow != null)
            _propertiesRow.Clear();
        ResetPropertyRowPointerState();
    }

    void DismissNpcInfoTooltips()
    {
        for (int i = _propertyTooltipManipulators.Count - 1; i >= 0; i--)
            _propertyTooltipManipulators[i]?.Clear();
        _propertyTooltipManipulators.Clear();

        L2ToolTip tip = HudCorePacketServices.ToolTip;
        if (tip != null && _propertiesRow != null)
            tip.ForceHideIfTargetWithin(_propertiesRow);
    }

    /// <summary>
    /// Interlude pledge rows and the NpcInfo tree share <c>ExpandedBody</c>; pledge chrome is
    /// absolutely positioned over the same band as NpcInfo (y=40..73). Keep the property row on
    /// top so hover tooltips receive pointer events (Refs #2552 / #2936).
    /// </summary>
    void EnsurePropertyRowReceivesPointerHover()
    {
        if (_propertiesRow == null)
            return;

        _propertiesRow.pickingMode = PickingMode.Position;
        _propertiesRow.BringToFront();
    }

    void ResetPropertyRowPointerState()
    {
        if (_propertiesRow == null)
            return;

        _propertiesRow.pickingMode = PickingMode.Ignore;
        if (_propertiesRow.childCount == 0 && _propertiesRow.parent != null)
            _propertiesRow.SendToBack();
    }
}