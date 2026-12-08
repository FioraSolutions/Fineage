using System;
using System.Collections.Generic;
using UnityEngine.UIElements;
using System.Collections;
using UnityEngine;

public partial class CharacterInfoWindow
{
    void OpenClanTab()
    {
        SelectMainTab(4, updateTitle: true);
        ShowMainPanel(4);
        RefreshClanTab();
    }

    void OpenQuestTab()
    {
        SelectMainTab(5, updateTitle: true);
        ShowMainPanel(5);
        RefreshQuestTab();
        if (ZoneCommands.IsConnected)
            ZoneCommands.Send(new RequestQuestListCommand());
    }

    void ShowMainPanel(int index)
    {
        _mainTab = index;
        if (_detailStatusWnd != null)
            _detailStatusWnd.style.display = index == 1 ? DisplayStyle.Flex : DisplayStyle.None;
        if (_skillsHost != null)
            _skillsHost.style.display = index == 2 ? DisplayStyle.Flex : DisplayStyle.None;
        if (_actionsHost != null)
            _actionsHost.style.display = index == 3 ? DisplayStyle.Flex : DisplayStyle.None;
        if (_clanHost != null)
            _clanHost.style.display = index == 4 ? DisplayStyle.Flex : DisplayStyle.None;
        if (_questHost != null)
            _questHost.style.display = index == 5 ? DisplayStyle.Flex : DisplayStyle.None;
    }

    void SelectMainTab(int index, bool updateTitle)
    {
        for (int i = 1; i <= 5; i++)
        {
            bool on = i == index;
            string btnPath = on
                ? $"Data/UI/Status/Interlude/Status_Interlude_MainWndTabBtn{i}On"
                : $"Data/UI/Status/Interlude/Status_Interlude_MainWndTabBtn{i}";
            Paint($"MainWndTab{i}", btnPath);
            Button tab = _windowEle?.Q<Button>($"MainWndTab{i}");
            if (tab == null)
                continue;
            if (on)
                tab.AddToClassList("status-mainwnd-tab-active");
            else
                tab.RemoveFromClassList("status-mainwnd-tab-active");
        }

        if (!updateTitle || _windowTitleLabel == null)
            return;
        _windowTitleLabel.text = index switch
        {
            2 => "Skills",
            3 => "Actions",
            4 => "Clan",
            5 => "Quest",
            _ => "Status"
        };
    }

    /// <summary>Quest tab content = <see cref="QuestJournalTabModel"/> over <see cref="QuestJournalState"/>; no dependency on the QuestWindow.</summary>
    void RefreshQuestTab()
    {
        if (_questList == null)
            return;
        _questList.Clear();
        foreach (QuestJournalRow row in QuestJournalTabModel.Build())
            _questList.Add(CreateQuestRow(row));
    }

    static Label CreateQuestRow(QuestJournalRow row)
    {
        var label = new Label(row.Text);
        label.style.marginLeft = 8;
        switch (row.Kind)
        {
            case QuestJournalRowKind.NoQuests:
                label.style.fontSize = 11;
                label.style.color = new Color(149f / 255f, 149f / 255f, 149f / 255f);
                label.style.marginTop = 6;
                break;
            case QuestJournalRowKind.Active:
                label.style.fontSize = 11;
                label.style.color = new Color(223f / 255f, 222f / 255f, 222f / 255f);
                label.style.height = 16;
                label.style.whiteSpace = WhiteSpace.Normal;
                break;
            case QuestJournalRowKind.CompletedHeader:
                label.style.fontSize = 10;
                label.style.color = new Color(0.6f, 0.85f, 0.55f);
                label.style.marginTop = 8;
                break;
            case QuestJournalRowKind.Completed:
                label.style.fontSize = 11;
                label.style.color = new Color(0.7f, 0.7f, 0.7f);
                break;
        }

        return label;
    }
}
