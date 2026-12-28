using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using static L2Slot;
using static PlayerInventory;


[System.Serializable]
public partial class InventoryTab : L2Tab
{
    private InventorySlot[] _inventorySlots;
    [SerializeField] private int _selectedSlot = -1;
    private VisualElement _contentContainer;
    public List<ItemCategory> _filteredCategories;
    public List<ItemCategory> GetFilterCategories {  get { return _filteredCategories; } }
    public bool MainTab { get; internal set; }

    /// <summary>Quest bag tab (InventoryTab → QuestItem page), not the main Item tab.</summary>
    public bool IsQuestBag =>
        _filteredCategories != null && _filteredCategories.Contains(ItemCategory.Quest);

    public int SlotCapacity =>
        IsQuestBag ? InventoryWindow.QuestItemWindowMax : InventoryWindow.PLAYER_INVENTORY_SIZE;

    public override void Initialize(VisualElement chatWindowEle, VisualElement tabContainer, VisualElement tabHeader, bool initEmpty, bool isSwitchTab)
    {
        base.Initialize(chatWindowEle, tabContainer, tabHeader, initEmpty, isSwitchTab);

        _selectedSlot = -1;
        if (tabContainer == null)
        {
            Debug.LogError("[InventoryTab] Initialize called with null tabContainer.");
            return;
        }

        ScrollView scroll = tabContainer.Q<ScrollView>("ScrollView");
        if (scroll != null)
        {
            L2InterludeScrollView.ApplyRightColumn(scroll);
            _contentContainer = tabContainer.Q<VisualElement>("Content");
            if (_contentContainer == null)
            {
                Debug.LogWarning(
                    "[InventoryTab] ScrollView without Content child under '" + tabContainer.name
                    + "'; slot host is ScrollView.contentContainer (check InventoryTab.uxml).");
                _contentContainer = scroll.contentContainer;
            }
        }
        else
        {
            // Merchant/dealer: flat GroupBox host; CreateEmptyInventory(initEmpty:false) never Clears here.
            _contentContainer = tabContainer;
        }

        CreateEmptyInventory(initEmpty);
    }






    //temporarily disabling




   




   
 


 




   












}
