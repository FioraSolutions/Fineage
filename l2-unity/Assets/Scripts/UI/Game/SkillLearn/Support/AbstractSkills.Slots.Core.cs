using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.UIElements;
using static L2Slot;
using UnityEngine;

public partial class AbstractSkills
{
    public SkillSlot GetSlot(int skillId)
    {
        if (_allSlots != null && _allSlots.TryGetValue(skillId, out SkillSlot slot))
            return slot;
        return null;
    }

    /// <summary>Visits every skill slot currently built for this tab (skill id, slot).</summary>
    public void ForEachSlot(System.Action<int, SkillSlot> visit)
    {
        if (_allSlots == null || visit == null)
            return;
        foreach (KeyValuePair<int, SkillSlot> pair in _allSlots)
            visit(pair.Key, pair.Value);
    }

    public void SetAllSlots(Dictionary<int, SkillSlot> allSlots)
    {
        _allSlots = allSlots;
    }

    /// <summary>
    /// Repaint every skill slot's toggle shine. Passive skills never toggle, but the call is cheap and keeps
    /// the active/passive tabs in sync after one abnormal update.
    /// </summary>
    public void RefreshToggleMarks()
    {
        if (_allSlots == null)
            return;
        foreach (KeyValuePair<int, SkillSlot> pair in _allSlots)
            pair.Value?.RefreshToggleMark();
    }

    protected VisualElement GetSkillBar(VisualElement content)
    {
        var childreb = content.Children();
        int i = 0;
        foreach (VisualElement item in childreb)
        {
            if (i > 0)
            {
                return item;
            }
            i++;
        }

        return null;
    }

    protected VisualElement CreateSlots(List<SkillInstance> skillList, VisualTreeAsset templatePanel8x1, VisualTreeAsset templateSlotsSkill, VisualElement boxPanel)
    {
       
        int totalSkills = skillList.Count;
        int panelCount = GetCountPanel(totalSkills, skillsPerPanel);

        int skillIndex = 0;

       // if(_allSlots != null) _allSlots.Clear();

        for (int i = 0; i < panelCount; i++)
        {
            var panel = ToolTipsUtils.CloneOne(templatePanel8x1);
            ApplySkillsRowChrome(panel, skillsPerPanel);
            var rowNameVirtual = panel.Q(_rowNameInnerPanel);

            for (int j = 0; j < skillsPerPanel && skillIndex < totalSkills; j++, skillIndex++)
            {
                SkillInstance instance = skillList[skillIndex];

                if(instance.SkillID != -1)
                {
                    var slotElement = ToolTipsUtils.CloneOne(templateSlotsSkill);
                    var skillSlot = new SkillSlot(slotElement, instance.SkillID, SlotType.SkillWindow);
                    skillSlot.AssignSkill(instance);
                    rowNameVirtual.Add(slotElement);
                    AddSlot(skillSlot);
                }

            }

            boxPanel.Add(panel);
 
        }

        return boxPanel;
    }
}
