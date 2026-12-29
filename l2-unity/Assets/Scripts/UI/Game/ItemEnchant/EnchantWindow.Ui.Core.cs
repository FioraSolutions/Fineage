using System;
using System.Collections.Generic;
using System.Text;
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

    /// <summary>
    /// Interlude layout may rebuild ItemWnd cells after <see cref="BindItemGrid"/> ran; rebind when userData drifts.
    /// </summary>
    private void EnsureLiveItemGridSlots()
    {
        if (_itemWnd == null)
            return;
        if (_slots.Count == 0)
        {
            BindItemGrid(_itemWnd);
            return;
        }

        VisualElement liveCell0 = _itemWnd.Q<VisualElement>(InterludeItemGrid.CellName(0));
        if (liveCell0 != null && ReferenceEquals(liveCell0.userData, _slots[0]))
            return;

        BindItemGrid(_itemWnd);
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

    private void ClearGrid(string reason)
    {
        int hadListed = _listedItems.Count;
        int hadSelection = _session.SelectedObjectId;
        _listedItems.Clear();
        _selectItem = null;
        _session.ClearSelection();
        for (int i = 0; i < _slots.Count; i++)
            _slots[i].AssignEmpty();
        if (hadListed > 0 || hadSelection > 0)
        {
            Debug.Log(
                "[ItemEnchantWnd] ClearGrid reason=\"" + reason + "\" hadListed=" + hadListed +
                " hadSelectionObjectId=" + hadSelection + " build=" + FineageClientBuildInfo.DiagnosticLabel + ".");
        }
    }

    private void PopulateEligibleItems(ItemInstance scroll)
    {
        EnsureLiveItemGridSlots();
        ClearGrid("PopulateEligibleItems");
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

        CharacterInventory book = inventory.Book;
        var counters = new ItemEnchantEligibility.ScanCounters();
        var seen = new HashSet<int>();
        var weaponRejectSamples = new StringBuilder();
        int weaponRejectLogged = 0;
        CollectEligible(
            inventory.GetPlayerEquipInventory(),
            book,
            scrollEtcType,
            scrollGrade,
            scroll.ObjectId,
            seen,
            ref counters,
            weaponRejectSamples,
            ref weaponRejectLogged);
        CollectEligible(
            inventory.GetPlayerInventory(),
            book,
            scrollEtcType,
            scrollGrade,
            scroll.ObjectId,
            seen,
            ref counters,
            weaponRejectSamples,
            ref weaponRejectLogged);

        counters.Accepted = _listedItems.Count;
        int count = Mathf.Min(_listedItems.Count, _slots.Count);
        for (int i = 0; i < count; i++)
            _slots[i].AssignItem(_listedItems[i]);

        Debug.Log(
            "[ItemEnchantWnd] PopulateEligibleItems scrollObjectId=" + scroll.ObjectId +
            " scrollItemId=" + scroll.ItemId + " scrollGrade=" + scrollGrade + " etcType=" + scrollEtcType +
            " " + ItemEnchantEligibility.FormatPopulateDiagnostics(counters, weaponRejectSamples.ToString()) +
            " filledSlots=" + count + ".");
    }

    private void CollectEligible(
        Dictionary<int, ItemInstance> source,
        CharacterInventory book,
        string scrollEtcType,
        ItemGrade scrollGrade,
        int scrollObjectId,
        HashSet<int> seen,
        ref ItemEnchantEligibility.ScanCounters counters,
        StringBuilder weaponRejectSamples,
        ref int weaponRejectLogged)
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
                counters.Record(ItemEnchantEligibility.GridRejection.Duplicate);
                continue;
            }

            if (!book.TryGet(item.ObjectId, out CharacterInventory.Row row))
            {
                Debug.LogError(
                    "[ItemEnchantWnd] Eligible-item scan: missing CharacterInventory.Row for objectId=" +
                    item.ObjectId + " itemId=" + item.ItemId + ".");
                counters.Record(ItemEnchantEligibility.GridRejection.MissingItemData);
                continue;
            }

            if (!ItemEnchantEligibility.TryAcceptForEnchantGrid(
                    row,
                    item,
                    scrollEtcType,
                    scrollGrade,
                    scrollObjectId,
                    out ItemEnchantEligibility.GridRejection rejection,
                    out string rejectionDetail))
            {
                if (rejection == ItemEnchantEligibility.GridRejection.MissingItemData)
                {
                    Debug.LogError(
                        "[ItemEnchantWnd] Eligible-item scan: missing ItemData for objectId=" + item.ObjectId +
                        " itemId=" + item.ItemId + ".");
                }
                else if (rejection == ItemEnchantEligibility.GridRejection.BadKind)
                {
                    Debug.LogError(
                        "[ItemEnchantWnd] Eligible-item scan: invalid Kind for objectId=" + item.ObjectId +
                        " itemId=" + item.ItemId + " Kind=\"" + (row.Kind ?? "") + "\".");
                }

                counters.Record(rejection);

                NetGearSession.TryGetCategoryFromZone(row, out ItemCategory resolvedCategory);
                bool isWeaponRow = row.Kind == "weapon" || item.ItemData is Weapon;
                if (isWeaponRow && rejection != ItemEnchantEligibility.GridRejection.Duplicate)
                {
                    ItemEnchantEligibility.AppendRejectedWeaponSample(
                        weaponRejectSamples,
                        maxSamples: 3,
                        ref weaponRejectLogged,
                        row,
                        item,
                        resolvedCategory,
                        rejection,
                        rejectionDetail);
                }

                continue;
            }

            _listedItems.Add(item);
        }
    }

    /// <summary>Retail client repopulates ItemWnd from scroll + bag after a result when the window stays open.</summary>
    internal void RepopulateEnchantGridAfterResult()
    {
        if (!_session.IsOpen || _session.Phase != ItemEnchantPhase.Selecting || _scrollItem == null)
            return;
        PopulateEligibleItems(_scrollItem);
        SetStatusText(GetChooseTargetPrompt());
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
