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

    /// <summary>Alt+U: MainWnd on the quest tab (QuestTreeWnd); a second press while the quest tab is open hides MainWnd.</summary>
    public void ToggleQuestJournal()
    {
        if (IsWindowVisible && _mainTab == 5)
        {
            HideWindow();
            return;
        }

        if (!IsWindowVisible)
            ShowWindow();
        OpenQuestTab();
    }

    /// <summary>
    /// MainWnd opened directly on its 5th tab (QuestTreeWnd): the QuestBtnWnd click path
    /// (Interface QuestBtnWnd.OnClickButton → MainWnd tab 5 + event 730), never a toggle.
    /// </summary>
    public void OpenQuestJournal()
    {
        if (!IsWindowVisible)
            ShowWindow();
        OpenQuestTab();
    }

    void OpenQuestTab()
    {
        SelectMainTab(5, updateTitle: true);
        ShowMainPanel(5);
        _questTree.OnShow();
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
        const string activeClass = "il-native-charinfo-tab-active";
        for (int i = 1; i <= 5; i++)
        {
            Button tab = _windowEle?.Q<Button>($"MainWndTab{i}");
            if (tab == null)
                continue;
            if (i == index)
                tab.AddToClassList(activeClass);
            else
                tab.RemoveFromClassList(activeClass);
        }

        if (!updateTitle)
            return;

        string titleKey = index switch
        {
            2 => "ui.window.skills",
            3 => "ui.window.actions",
            4 => "ui.window.clan",
            5 => "ui.window.quest",
            _ => "ui.window.status"
        };
        string title = L10n.Get(titleKey);
        InterludeWindowTitleChrome.SetRuntimeWindowTitle(_windowEle, title);
        if (_windowTitleLabel != null)
            L10nUiBinder.SetText(_windowTitleLabel, titleKey);
    }
}
