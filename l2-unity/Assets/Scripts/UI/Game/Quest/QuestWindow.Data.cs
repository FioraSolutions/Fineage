using System;
using System.Collections.Generic;
using System.Linq;
using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

public partial class QuestWindow
{
    public void AddData(List<QuestInstance> quests)
    {
        //if (_questsList != null) _questsList.Clear();

        repeatQuests = quests ?? new List<QuestInstance>();
        nonRepeatQuests = quests ?? new List<QuestInstance>();
        PartitionActiveQuests(quests ?? new List<QuestInstance>());
        RefreshCompletedTab();

        _questTabPanelSingle.AddElementsToContent(_tabSingle);
        _questTabPanelRepeat.AddElementsToContent(_tabRepeat);
        _questTabPanelEpic.AddElementsToContent(_tabEpic);
        _questTabPanelTransfer.AddElementsToContent(_tabTransfer);
        _questTabPanelSpecial.AddElementsToContent(_tabSpecial);
        _questTabPanelCompleted.AddElementsToContent(_tabCompleted);
        if (!IsSuccess())
        {
            HideDetailedInfo();
        } 
    }

    private void ToggleDetailedInfo(List<QuestInstance> list)
    {
        if (list == null || list.Count == 0)
        {
            _detailedInfoElement.style.display = DisplayStyle.None;
        }
    }

}
