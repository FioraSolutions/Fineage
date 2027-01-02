using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using System.Collections;
using System.Collections.Generic;
using VContainer;

public partial class InventoryWindow
{
    private void CreateTabs()
    {
        _inventoryTabView = GetElementById("InventoryTab");

        VisualElement tabHeaderHost = _inventoryTabView.Q<VisualElement>("tab-headers");
        VisualElement tabContainer = GetElementById("tab-content-container");

        for (int i = 0; i < _tabs.Count; i++)
        {
            VisualElement tabElement = _tabTemplate.CloneTree()[0];
            tabElement.name = ResolveTabPageName(_tabs[i]);
            tabElement.AddToClassList("unselected-tab");

            VisualElement tabHeaderElement = _tabHeaderTemplate.CloneTree()[0];
            tabHeaderElement.name = _tabs[i].TabName;
            tabHeaderElement.Q<Label>().text = InventoryWindow.ResolveTabHeaderText(_tabs[i].TabName);

            tabHeaderHost.Add(tabHeaderElement);
            tabContainer.Add(tabElement);

            _tabs[i].Initialize(_windowEle, tabElement, tabHeaderElement , true , true);
        }

        if (_tabs.Count > 0)
        {
            SwitchTab(_tabs[0]);
        }

        _tabs[0].MainTab = true;

        _gearTab = new InventoryGearTab();
        _gearTab.Initialize(_windowEle, null, null , true , true);
        _itemSurfaceReady = true;

        if (InventoryPacketServices.Inventory != null)
            InventoryPacketServices.Inventory.RefreshWindow();
        RefreshWeightFromPlayer();
        RefreshHennaSlots();
        ApplyInventoryStaticLabels();
    }

    static string ResolveTabPageName(InventoryTab tab)
    {
        if (tab.MainTab || string.Equals(tab.TabName, "Items", StringComparison.Ordinal))
            return "InventoryItem";
        if (string.Equals(tab.TabName, "Quest", StringComparison.Ordinal)
            || string.Equals(tab.TabName, "Quests", StringComparison.Ordinal))
            return "QuestItem";
        return tab.TabName;
    }

    public bool SwitchTab(InventoryTab switchTo)
    {
        if (_activeTab != switchTo)
        {
            L2SlotManager slots = HudCorePacketServices.Slots;
            if (slots != null)
                slots.CancelInventoryDragIfAny();

            if (_activeTab != null)
            {
                _activeTab.TabContainer.AddToClassList("unselected-tab");
                _activeTab.TabHeader.RemoveFromClassList("active");
            }

            switchTo.TabContainer.RemoveFromClassList("unselected-tab");
            switchTo.TabHeader.AddToClassList("active");
            SwitchItemList(switchTo);
            _activeTab = switchTo;
            return true;
        }

        return false;
    }
}