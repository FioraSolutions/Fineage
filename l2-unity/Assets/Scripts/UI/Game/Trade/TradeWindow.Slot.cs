using System;
using UnityEngine;
using UnityEngine.UIElements;
using static L2Slot;

public partial class TradeWindow
{
    /// <summary>
    /// One cell of an Interlude <c>ItemWindow</c>. The cell geometry is authored by
    /// <see cref="InterludeItemGrid"/> (32×32 at the xdat pitch); this class paints the icon, the stack
    /// count and the tooltip into it, tracks the list selection (<c>UIAPI_ITEMWINDOW.GetSelectedNum</c>)
    /// and reports the double click the retail list sends as <c>OnDBClickItem</c>.
    /// </summary>
    public sealed class TradeListSlot : L2DraggableSlot
    {
        private readonly string _listName;
        private readonly Action<TradeListSlot> _onSelected;
        private readonly Action<int, string> _onDoubleClick;
        private ItemInstance _item;
        private Label _countLabel;
        private float _lastClickTime = -1f;
        private int _count;
        private int _objectId;

        public TradeListSlot(
            int index,
            VisualElement cell,
            string listName,
            Action<TradeListSlot> onSelected,
            Action<int, string> onDoubleClick)
            // TradeWnd.uc OnDropItem only accepts a row dragged *from* InventoryList: MyList rows are what
            // the zone has already acknowledged, and OtherList is the partner's. Only the bag rows drag.
            : base(index, cell, SlotType.Trade, listName == TradeWindow.InventoryListName)
        {
            _listName = listName;
            _onSelected = onSelected;
            _onDoubleClick = onDoubleClick;

            if (_slotElement != null)
            {
                _slotElement.AddManipulator(new SlotClickSoundManipulator(_slotElement));
                _slotElement.RegisterCallback<MouseDownEvent>(OnCellMouseDown, TrickleDown.TrickleDown);
            }
        }

        public ItemInstance Item => _item;

        public bool IsEmpty => _item == null;

        public string ListName => _listName;

        public void AssignEmpty()
        {
            _item = null;
            _id = 0;
            _name = "";
            _description = "";
            _icon = "";
            _count = 0;
            _objectId = 0;
            _enchantLevel = 0;

            if (_slotElement == null)
                return;

            _slotElement.AddToClassList("empty");
            _slotElement.RemoveFromClassList("item");
            L2SlotIconView.Clear(_slotElement);
            if (_countLabel != null)
                _countLabel.AddToClassList("hidden");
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
            _objectId = item.ObjectId;
            _count = item.Count;
            _enchantLevel = item.EnchantLevel;

            AbstractItem data = item.ItemData;
            if (data == null)
            {
                throw new InterludeDataMissingException(
                    "item template", "itemId " + item.ItemId, "ItemTable",
                    "objectId " + item.ObjectId + " has no ItemData, so its cell cannot show a name or icon.");
            }

            if (data.ItemName == null)
            {
                throw new InterludeDataMissingException(
                    "item name", "itemId " + item.ItemId, "ItemNameTable",
                    "objectId " + item.ObjectId + " has no ItemName, so its cell would be nameless.");
            }

            _name = NetEnchant.WithLevel(data.ItemName.DisplayName, item.EnchantLevel);
            _description = data.ItemName.Description;
            _icon = data.Icon;

            if (_slotElement == null)
                return;

            _slotElement.RemoveFromClassList("empty");
            _slotElement.AddToClassList("item");
            L2SlotIconView.SetItemIcon(_slotElement, _id);

            PaintCount(item);
            PaintTooltip(item);
        }

        /// <summary>
        /// Interlude lists print the stack count at the bottom-right of the icon, white with a dark edge;
        /// a one-piece stack shows no number (NCItemWindow).
        /// </summary>
        private void PaintCount(ItemInstance item)
        {
            if (item.Count <= 1)
            {
                if (_countLabel != null)
                    _countLabel.AddToClassList("hidden");
                return;
            }

            if (_countLabel == null)
            {
                _countLabel = new Label { name = "count", pickingMode = PickingMode.Ignore };
                _countLabel.style.position = UnityEngine.UIElements.Position.Absolute;
                _countLabel.style.right = 1f;
                _countLabel.style.bottom = -1f;
                _countLabel.style.fontSize = 9f;
                _countLabel.style.color = Color.white;
                _countLabel.style.unityTextOutlineWidth = 1f;
                _countLabel.style.unityTextOutlineColor = Color.black;
                _slotElement.Add(_countLabel);
            }

            _countLabel.text = item.Count.ToString();
            _countLabel.RemoveFromClassList("hidden");
        }

        private void PaintTooltip(ItemInstance item)
        {
            string text = L2ItemSlotTooltip.Format(_name, _count, item.Category);
            if (_tooltipManipulator == null)
            {
                _tooltipManipulator = new TooltipManipulator(_slotElement, text);
                _slotElement.AddManipulator(_tooltipManipulator);
                return;
            }

            _tooltipManipulator.SetText(text);
        }

        private void OnCellMouseDown(MouseDownEvent evt)
        {
            if (evt.button != 0 || IsEmpty)
                return;

            float now = Time.unscaledTime;
            bool doubleClick = _lastClickTime >= 0f && now - _lastClickTime < DoubleClickThreshold;
            _lastClickTime = doubleClick ? -1f : now;

            if (doubleClick)
            {
                // TradeWnd.OnDBClickItem only reacts to InventoryList; the offer lists are driven by the
                // packets the zone sends back, never by a client-side guess.
                evt.StopPropagation();
                _onDoubleClick?.Invoke(Position, _listName);
                return;
            }

            _onSelected?.Invoke(this);
        }

        private const float DoubleClickThreshold = 0.3f;
    }
}
