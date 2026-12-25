using System;
using UnityEngine.UIElements;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

public partial class ChatWindow
{
    public const string HiddenPageClass = "il-native-chat-page-hidden";

    static string LayoutTarget(ChatType type)
    {
        if (type == ChatType.GENERAL)
            return "NormalChat";
        if (type == ChatType.TRADE)
            return "TradeChat";
        if (type == ChatType.PARTY)
            return "PartyChat";
        if (type == ChatType.CLAN)
            return "ClanChat";
        if (type == ChatType.ALLIANCE)
            return "AllyChat";
        return null;
    }

    private void CreateTabs()
    {
        if (_tabs == null || _tabs.Count == 0)
        {
            Debug.LogError("[ChatWindow] no chat tabs are assigned.");
            return;
        }

        VisualElement tabCtrl = GetElementById("ChatTabCtrl");
        if (tabCtrl == null)
        {
            Debug.LogError("[ChatWindow] ChatTabCtrl is missing from ChatWindow.uxml.");
            return;
        }

        ChatTab first = null;
        for (int i = 0; i < _tabs.Count; i++)
        {
            string target = LayoutTarget(_tabs[i].ChatType);
            if (string.IsNullOrEmpty(target))
            {
                Debug.LogError("[ChatWindow] no chat page for chat type " + _tabs[i].ChatType + ".");
                continue;
            }

            Button header = tabCtrl.Q<Button>("ChatTabCtrl_" + target);
            VisualElement page = GetElementById(target);
            if (header == null || page == null)
            {
                Debug.LogError("[ChatWindow] chat tab '" + target + "' is missing from ChatWindow.uxml.");
                continue;
            }

            _tabs[i].SetMessageTemplate(_messageLabelTemplate);
            _tabs[i].Initialize(_windowEle, page, header);
            if (first == null)
                first = _tabs[i];
        }

        if (first == null)
            return;

        SwitchTab(first);
        Ready = true;
        NetChatFeed.Flush();
    }

    public bool SwitchTab(ChatTab switchTo)
    {
        if (switchTo == null || switchTo.TabContainer == null || switchTo.TabHeader == null)
            return false;

        if (_activeTab != switchTo)
        {
            if (_activeTab != null && _activeTab.TabContainer != null)
            {
                _activeTab.TabContainer.AddToClassList(HiddenPageClass);
                _activeTab.TabHeader.RemoveFromClassList("active");
                InterludeWindowLayout.SetPressed(_activeTab.TabHeader, "ChatWnd", _activeTab.TabHeader.name, false);
            }

            switchTo.TabContainer.RemoveFromClassList(HiddenPageClass);
            switchTo.TabHeader.AddToClassList("active");
            InterludeWindowLayout.SetPressed(switchTo.TabHeader, "ChatWnd", switchTo.TabHeader.name, true);

            _activeTab = switchTo;

            // The page was display:none, so its ScrollView range is stale until layout runs again.
            switchTo.ScrollToBottomAfterLayout();
            return true;
        }

        return false;
    }
}
