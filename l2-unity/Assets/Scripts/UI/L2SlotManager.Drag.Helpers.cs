using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

public partial class L2SlotManager
{
    private void HandleGearDrag()
    {
        if (_hoverSlot != null && _hoverSlot.Type == SlotType.Enchant)
        {
            AddItemToEnchant();
            return;
        }

        if (_hoverSlot.Type == SlotType.Inventory || _hoverSlot.Type == SlotType.InventoryBis)
        {
            Unequip();
        }
        else if (_hoverSlot.Type == SlotType.Trash)
        {
            //QuantityInputPacketServices.Window.ShowWindow(this, source, type, listServer, position);
            DestroyItem();
        }
        else if (_hoverSlot.Type == SlotType.Crystallize)
        {
            CrystallizeItem();
        }
    }

    private void HandleInventoryDrag()
    {
        var inventorySlot = (InventorySlot)_draggedSlot;

        if (_hoverSlot == null)
        {
            if (!SystemUIPacketServices.Ui.MouseOverUI)
            {
                DropItem();
            }

            return;
        }

        switch (_hoverSlot.Type)
        {
            case SlotType.Gear when IsItemGear(inventorySlot.ItemCategory):
                Equip();
                break;
            case SlotType.Inventory:
                if (_hoverSlot is InventorySlot hoverBag
                    && InventoryBagDragRules.BlocksCrossTab(inventorySlot, hoverBag))
                    return;
                ChangeItemOrder();
                break;
            case SlotType.Trash:
                DestroyItem();
                break;
            case SlotType.Crystallize:
                CrystallizeItem();
                break;
            case SlotType.SkillBar:
                AddItemToSkillbar();
                break;
            case SlotType.Enchant:
                AddItemToEnchant();
                break;
            case SlotType.Trade:
                // The bag window's own cell dropped on TradeWnd.MyList. The offer goes through the same
                // RequestAddTradeItem the Move button and the double click use, so the stack count question
                // is not duplicated.
                OfferToTrade(inventorySlot, _hoverSlot);
                break;
            case SlotType.PetInventory:
                PetWindowPacketServices.RequestGiveFromBag(inventorySlot.ItemInstance);
                break;
            default:
                if (!SystemUIPacketServices.Ui.MouseOverUI)
                {
                    DropItem();
                }
                break;
        }
    }

    /// <summary>
    /// <c>TradeWnd.uc OnDropItem</c>: a row dragged from <c>TradeWnd.InventoryList</c> onto
    /// <c>TradeWnd.MyList</c>. The offer goes through the window's own
    /// <c>RequestAddTradeItem</c>, so a drag asks the same stack-count question as the Move button and the
    /// double click, and sends the same <c>AddTradeItem</c>. A drop anywhere else does nothing — the original
    /// only matches that one pair of control names.
    /// </summary>
    private void HandleTradeDrag()
    {
        TradeWindow.TradeListSlot source = _draggedSlot as TradeWindow.TradeListSlot;
        TradeWindow.TradeListSlot target = _hoverSlot as TradeWindow.TradeListSlot;
        if (source == null || target == null)
            return;

        if (source.ListName != TradeWindow.InventoryListName)
            return;
        if (target.ListName != TradeWindow.MyListName)
            return;

        TradeWindow trade = TradePacketServices.Trade;
        if (trade == null || !trade.IsWindowVisible)
        {
            throw new InterludeDataMissingException(
                "window", TradeWindow.LayoutName, "TradeWnd.OnDropItem",
                "A row was dropped on " + target.ListName + " but TradeWnd is not open.");
        }

        trade.RequestAddTradeItem(source.Item);
    }

    /// <summary>
    /// <c>TradeWnd.uc OnDropItem</c> for a bag cell dragged onto <c>TradeWnd.MyList</c>: the offer goes through
    /// the window's own <c>RequestAddTradeItem</c>, so a drag asks the same stack-count question (DialogBox
    /// style 6) as the Move button and the double click, and sends the same <c>AddTradeItem</c>.
    /// </summary>
    private static void OfferToTrade(InventorySlot inventorySlot, L2Slot hoverSlot)
    {
        // TradeWnd.uc OnDropItem only accepts the pair InventoryList -> MyList: a bag cell dropped on
        // OtherList or on InventoryList itself offers nothing, exactly like a drop on empty space does nothing.
        if (!(hoverSlot is TradeWindow.TradeListSlot target) || target.ListName != TradeWindow.MyListName)
            return;

        if (inventorySlot == null || inventorySlot.ItemInstance == null)
        {
            throw new InterludeDataMissingException(
                "item", "null", "TradeWnd.OnDropItem",
                "The dragged inventory cell has no item to offer.");
        }

        TradeWindow trade = TradePacketServices.Trade;
        if (trade == null || !trade.IsWindowVisible)
        {
            throw new InterludeDataMissingException(
                "window", TradeWindow.LayoutName, "TradeWnd.OnDropItem",
                "objectId " + inventorySlot.ItemInstance.ObjectId
                + " was dropped on a trade cell but TradeWnd is not open.");
        }

        trade.RequestAddTradeItem(inventorySlot.ItemInstance);
    }

    private void HandleSkillWindowDrag()
    {
        if (_hoverSlot == null || SkillbarPacketServices.Skillbar == null || SkillbarPacketServices.Skillbar.Locked)
            return;

        if (_hoverSlot.Type != SlotType.SkillBar)
            return;

        int position = _hoverSlot.Position;
        SkillSlot sourceSlot = (SkillSlot)_draggedSlot;
        if (sourceSlot == null || sourceSlot.Id <= 0)
            return;

        ShortcutPacketServices.Shortcuts.AddShortcut(position, sourceSlot.Id, Shortcut.TYPE_SKILL, sourceSlot.Level);
    }

    /// <summary>InventoryWnd.uc: drag from PetInvenWnd onto the bag → RequestGetItemFromPet.</summary>
    private void HandlePetInventoryDrag()
    {
        if (_hoverSlot == null)
            return;

        if (!PetInventoryDragRules.TryResolveTakeToBag(_draggedSlot.Type, _hoverSlot.Type, out _))
            return;

        if (_draggedSlot is not PetInventorySlot petSlot || petSlot.IsEmpty)
            return;

        PetWindowPacketServices.RequestTakeFromPet(petSlot);
    }
}
