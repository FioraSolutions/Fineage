using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

public partial class InventoryGearTab : L2Tab
{
    public InventoryGearTab()
    {
        _gearAnchors = new Dictionary<ItemSlot, GearItem> ();
        _gearCellIds = new Dictionary<int, ItemSlot>();
        _equip = new EquipGear();
    }

    public override void Initialize(VisualElement chatWindowEle, VisualElement tabContainer, VisualElement tabHeader , bool initEmpty, bool isSwitchTab)
    {
        base.Initialize(chatWindowEle, tabContainer, tabHeader , initEmpty, isSwitchTab);

        _selectedSlot = -1;

        _gearAnchors?.Clear();
        InitEmptyGear();
        _equip.Initializing(_gearAnchors);

    }

    private void InitEmptyGear()
    {
        // Interlude InventoryWnd paper doll only — no Agathion / Belt / Pendant.
        _gearAnchors = new Dictionary<ItemSlot, GearItem>();
        TryAddGearAnchor(ItemSlot.hat1, "EquipItem_Hair");
        TryAddGearAnchor(ItemSlot.head, "EquipItem_Head");
        TryAddGearAnchor(ItemSlot.hat2, "EquipItem_Hair2");
        TryAddGearAnchor(ItemSlot.underwear, "EquipItem_Underwear");
        TryAddGearAnchor(ItemSlot.neck, "EquipItem_Neck");
        TryAddGearAnchor(ItemSlot.rhand, "EquipItem_RHand");
        TryAddGearAnchor(ItemSlot.chest, "EquipItem_Chest");
        TryAddGearAnchor(ItemSlot.lhand, "EquipItem_LHand");
        TryAddGearAnchor(ItemSlot.rear, "EquipItem_REar");
        TryAddGearAnchor(ItemSlot.lear, "EquipItem_LEar");
        TryAddGearAnchor(ItemSlot.gloves, "EquipItem_Gloves");
        TryAddGearAnchor(ItemSlot.legs, "EquipItem_Legs");
        TryAddGearAnchor(ItemSlot.feet, "EquipItem_Feet");
        TryAddGearAnchor(ItemSlot.boots, "EquipItem_Feet");
        TryAddGearAnchor(ItemSlot.rfinger, "EquipItem_RFinger");
        TryAddGearAnchor(ItemSlot.lfinger, "EquipItem_LFinger");

        CreateGearSlot(_gearAnchors);
    }
}