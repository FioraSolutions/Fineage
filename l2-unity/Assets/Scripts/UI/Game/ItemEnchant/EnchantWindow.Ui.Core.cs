using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static L2Slot;

public partial class EnchantWindow : L2PopupWindow
{
    private static readonly Color SelectedBorderColor = new Color32(235, 200, 95, 255);
    private static readonly Color SelectedTintColor = new Color32(235, 200, 95, 42);

    /// <summary>
    /// One cell of Interlude <c>ItemEnchantWnd.ItemWnd</c> (6x9, 32x32, gapX=5, gapY=3).
    /// Supports left-click selection, double-click confirm, and drag-and-drop targets from Inventory.
    /// </summary>
    private sealed class ItemEnchantListSlot : L2DraggableSlot
    {
        private readonly Action<ItemEnchantListSlot> _onSelected;
        private readonly Action<ItemEnchantListSlot> _onDoubleClick;
        private ItemInstance _item;
        private const float DoubleClickThreshold = 0.3f;
        private float _lastClickTime = -1f;

        public ItemEnchantListSlot(
            int index,
            VisualElement cell,
            Action<ItemEnchantListSlot> onSelected,
            Action<ItemEnchantListSlot> onDoubleClick)
            : base(index, cell, SlotType.Enchant, false)
        {
            _onSelected = onSelected;
            _onDoubleClick = onDoubleClick;

            if (_slotElement != null)
            {
                _slotElement.AddManipulator(new SlotClickSoundManipulator(_slotElement));
                _slotElement.RegisterCallback<MouseDownEvent>(OnCellMouseDown, TrickleDown.TrickleDown);
            }
        }

        public ItemInstance Item
        {
            get { return _item; }
        }

        public bool IsEmpty
        {
            get { return _item == null; }
        }

        public void AssignEmpty()
        {
            _item = null;
            _id = 0;
            _name = "";
            _description = "";
            _icon = "";
            _enchantLevel = 0;
            SetHighlighted(false);

            if (_slotElement == null)
                return;

            _slotElement.AddToClassList("empty");
            _slotElement.RemoveFromClassList("item");
            L2SlotIconView.Clear(_slotElement);
            if (_tooltipManipulator != null)
                _tooltipManipulator.SetText("");
        }

        public void AssignItem(ItemInstance item)
        {
            if (item == null)
            {
                AssignEmpty();
                return;
            }

            _item = item;
            _id = item.ItemId;
            _enchantLevel = item.EnchantLevel;
            _name = NetEnchant.WithLevel(item.GetName(), item.EnchantLevel);

            if (_slotElement == null)
                return;

            _slotElement.RemoveFromClassList("empty");
            _slotElement.AddToClassList("item");
            L2SlotIconView.SetItemIcon(_slotElement, _id);

            string tooltip = L2ItemSlotTooltip.Format(_name, item.Count, item.Category);
            if (_tooltipManipulator == null)
            {
                _tooltipManipulator = new TooltipManipulator(_slotElement, tooltip);
                _slotElement.AddManipulator(_tooltipManipulator);
            }
            else
            {
                _tooltipManipulator.SetText(tooltip);
            }
        }

        public void SetHighlighted(bool selected)
        {
            if (_slotElement == null)
                return;

            float width = selected ? 1.5f : 0f;
            Color border = selected ? SelectedBorderColor : Color.clear;
            _slotElement.style.borderTopWidth = width;
            _slotElement.style.borderBottomWidth = width;
            _slotElement.style.borderLeftWidth = width;
            _slotElement.style.borderRightWidth = width;
            _slotElement.style.borderTopColor = border;
            _slotElement.style.borderBottomColor = border;
            _slotElement.style.borderLeftColor = border;
            _slotElement.style.borderRightColor = border;
            _slotElement.style.backgroundColor = selected ? SelectedTintColor : Color.clear;
        }

        private void OnCellMouseDown(MouseDownEvent evt)
        {
            if (evt.button != 0 || IsEmpty)
                return;

            float now = Time.unscaledTime;
            bool doubleClick = _lastClickTime >= 0f && now - _lastClickTime < DoubleClickThreshold;
            _lastClickTime = doubleClick ? -1f : now;

            _onSelected?.Invoke(this);
            if (doubleClick)
            {
                evt.StopPropagation();
                _onDoubleClick?.Invoke(this);
            }
        }
    }

    private void BindItemGrid(VisualElement host)
    {
        _slots.Clear();
        for (int i = 0; ; i++)
        {
            VisualElement cell = host.Q<VisualElement>(InterludeItemGrid.CellName(i));
            if (cell == null)
                break;

            var slot = new ItemEnchantListSlot(i, cell, OnSlotSelected, OnSlotDoubleClicked);
            slot.AssignEmpty();
            cell.userData = slot;
            _slots.Add(slot);
        }

        if (_slots.Count == 0)
        {
            throw new InterludeDataMissingException(
                "control", ItemWndName, LayoutName + " layout",
                "ItemEnchantWnd.ItemWnd has no InterludeItemGrid cells to bind.");
        }
    }

    private void ClearGrid()
    {
        _listedItems.Clear();
        _selectItem = null;
        _session.ClearSelection();
        for (int i = 0; i < _slots.Count; i++)
            _slots[i].AssignEmpty();
    }

    private void PopulateEligibleItems(ItemInstance scroll)
    {
        ClearGrid();
        if (scroll == null)
        {
            Debug.LogError("[ItemEnchantWnd] Cannot populate eligible items: scroll instance is null.");
            return;
        }

        if (scroll.ItemData == null)
        {
            Debug.LogError(
                "[ItemEnchantWnd] Cannot populate eligible items: missing ItemData for scroll itemId=" +
                scroll.ItemId + " objectId=" + scroll.ObjectId + ".");
            return;
        }

        PlayerInventory inventory = InventoryPacketServices.Inventory;
        if (inventory == null)
        {
            Debug.LogError("[ItemEnchantWnd] Cannot populate eligible items: PlayerInventory is null.");
            return;
        }

        string scrollEtcType = null;
        EtcItem etcItem = scroll.ItemData as EtcItem;
        if (etcItem != null && etcItem.EtcItemgrp != null)
            scrollEtcType = etcItem.EtcItemgrp.EtcItemType;
        if (string.IsNullOrEmpty(scrollEtcType))
        {
            Debug.LogError(
                "[ItemEnchantWnd] Cannot populate eligible items: unknown enchant scroll etcitem_type for itemId=" +
                scroll.ItemId + " objectId=" + scroll.ObjectId + ".");
            return;
        }

        string scrollIcon = etcItem.EtcItemgrp != null ? etcItem.EtcItemgrp.Icon : null;
        ItemGrade scrollGrade = ItemEnchantSessionState.ResolveEnchantScrollGrade(
            scroll.ItemId,
            scroll.GetItemGrade(),
            scrollIcon);
        if (scrollGrade == ItemGrade.none)
        {
            Debug.LogError(
                "[ItemEnchantWnd] Cannot populate eligible items: unresolved enchant scroll grade for itemId=" +
                scroll.ItemId + " objectId=" + scroll.ObjectId + " icon=\"" + (scrollIcon ?? "") +
                "\" name=\"" + scroll.GetName() +
                "\" (missing from Interlude enchant scroll table and icon suffix ambiguous or absent).");
            return;
        }

        int rejectedIneligible = 0;
        int rejectedDuplicate = 0;
        var seen = new HashSet<int>();
        CollectEligible(
            inventory.GetPlayerEquipInventory(),
            scrollEtcType,
            scrollGrade,
            scroll.ObjectId,
            seen,
            ref rejectedIneligible,
            ref rejectedDuplicate);
        CollectEligible(
            inventory.GetPlayerInventory(),
            scrollEtcType,
            scrollGrade,
            scroll.ObjectId,
            seen,
            ref rejectedIneligible,
            ref rejectedDuplicate);

        int count = Mathf.Min(_listedItems.Count, _slots.Count);
        for (int i = 0; i < count; i++)
            _slots[i].AssignItem(_listedItems[i]);

        Debug.Log(
            "[ItemEnchantWnd] PopulateEligibleItems scrollObjectId=" + scroll.ObjectId +
            " scrollItemId=" + scroll.ItemId + " scrollGrade=" + scrollGrade + " etcType=" + scrollEtcType +
            ": eligible=" + _listedItems.Count + " filledSlots=" + count +
            " rejected_ineligible=" + rejectedIneligible +
            " rejected_duplicate=" + rejectedDuplicate + ".");
    }

    private void CollectEligible(
        Dictionary<int, ItemInstance> source,
        string scrollEtcType,
        ItemGrade scrollGrade,
        int scrollObjectId,
        HashSet<int> seen,
        ref int rejectedIneligible,
        ref int rejectedDuplicate)
    {
        if (source == null)
            return;

        foreach (KeyValuePair<int, ItemInstance> pair in source)
        {
            ItemInstance item = pair.Value;
            if (item == null)
                continue;
            if (!seen.Add(item.ObjectId))
            {
                rejectedDuplicate++;
                continue;
            }

            if (item.ItemData == null)
            {
                Debug.LogError(
                    "[ItemEnchantWnd] Eligible-item scan: missing ItemData for objectId=" + item.ObjectId +
                    " itemId=" + item.ItemId + ".");
                rejectedIneligible++;
                continue;
            }

            ItemGrade itemGrade = item.GetItemGrade();
            if (itemGrade == ItemGrade.none)
            {
                rejectedIneligible++;
                continue;
            }

            if (!ItemEnchantSessionState.IsScrollEligibleForItem(
                    scrollEtcType, scrollGrade, item.Category, itemGrade, scrollObjectId, item.ObjectId))
            {
                rejectedIneligible++;
                continue;
            }

            _listedItems.Add(item);
        }
    }

    private void SelectSlot(ItemEnchantListSlot slot)
    {
        if (slot == null || slot.IsEmpty || !_session.CanSelect)
            return;
        if (!_session.Select(slot.Position, slot.Item.ObjectId))
            return;

        _selectItem = slot.Item;
        for (int i = 0; i < _slots.Count; i++)
            _slots[i].SetHighlighted(i == slot.Position);

        SetStatusText(NetEnchant.WithLevel(_selectItem.GetName(), _selectItem.EnchantLevel));
    }

    private void OnSlotSelected(ItemEnchantListSlot slot)
    {
        SelectSlot(slot);
    }

    private void OnSlotDoubleClicked(ItemEnchantListSlot slot)
    {
        if (slot == null || slot.IsEmpty || !_session.CanSelect)
            return;
        SelectSlot(slot);
        OnOkClicked();
    }
}
