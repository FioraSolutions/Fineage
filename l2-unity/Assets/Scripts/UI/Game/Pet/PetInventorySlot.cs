using System;
using Fineage.Net.Contract;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// One <c>PetInvenWnd</c> <see cref="InterludeItemGrid"/> cell (#3003): icon, equipped mark, bag tooltip, use/take.
/// </summary>
public sealed class PetInventorySlot : L2DraggableSlot
{
    const float DoubleClickThreshold = 0.3f;

    readonly Action<int> _onUseItem;
    PetItemNet _item;
    Label _countLabel;
    VisualElement _equippedOverlay;
    float _lastClickTime = -1f;
    int _count;
    int _objectId;

    public PetInventorySlot(int index, VisualElement cell, Action<int> onUseItem)
        : base(index, cell, SlotType.PetInventory, isDragged: true)
    {
        _onUseItem = onUseItem;
        if (_slotElement != null)
        {
            _slotElement.AddManipulator(new SlotClickSoundManipulator(_slotElement));
            _slotElement.RegisterCallback<PointerDownEvent>(OnPointerDown, TrickleDown.TrickleDown);
        }
    }

    public int ObjectId => _objectId;

    public bool IsEmpty => _item == null;

    public int StackCount => _item?.Count ?? 0;

    public void AssignEmpty()
    {
        _item = null;
        _objectId = 0;
        _id = 0;
        _name = "";
        _description = "";
        _icon = "";
        _count = 0;
        _enchantLevel = 0;

        if (_slotElement == null)
            return;

        L2SlotIconView.Clear(_slotElement);
        if (_countLabel != null)
            _countLabel.style.display = DisplayStyle.None;
        if (_equippedOverlay != null)
            _equippedOverlay.style.display = DisplayStyle.None;
        if (_tooltipManipulator != null)
            _tooltipManipulator.SetText("");
    }

    public void Assign(PetItemNet item, AbstractItem data)
    {
        if (item == null || data == null)
        {
            AssignEmpty();
            return;
        }

        _item = item;
        _objectId = item.ObjectId;
        _id = item.ItemId;
        _count = item.Count;
        _enchantLevel = item.EnchantLevel;

        if (data.ItemName == null)
        {
            Debug.LogError("[PetWnd] pet inventory item id " + item.ItemId + " is missing from ItemNameTable.");
            _name = "";
            _description = "";
        }
        else
        {
            _name = NetEnchant.WithLevel(data.ItemName.DisplayName, item.EnchantLevel);
            _description = data.ItemName.Description ?? "";
        }

        _icon = data.Icon;

        if (_slotElement == null)
            return;

        L2SlotIconView.SetItemIcon(_slotElement, _id);
        PaintCount(item.Count);
        PaintTooltip(data, item.Count);
        PaintEquipped(item.Equipped);
    }

    void PaintCount(int count)
    {
        if (count <= 1)
        {
            if (_countLabel != null)
                _countLabel.style.display = DisplayStyle.None;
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

        _countLabel.text = count.ToString();
        _countLabel.style.display = DisplayStyle.Flex;
    }

    void PaintTooltip(AbstractItem data, int count)
    {
        string text = L2ItemSlotTooltip.Format(_name, count, ItemCategoryFor(data));
        if (_tooltipManipulator == null)
        {
            _tooltipManipulator = new TooltipManipulator(_slotElement, text);
            _slotElement.AddManipulator(_tooltipManipulator);
            return;
        }

        _tooltipManipulator.SetText(text);
    }

    void PaintEquipped(bool equipped)
    {
        if (!equipped)
        {
            if (_equippedOverlay != null)
                _equippedOverlay.style.display = DisplayStyle.None;
            return;
        }

        if (_equippedOverlay == null)
        {
            Texture2D mark = Resources.Load<Texture2D>("Data/UI/Pet/Interlude/Pet_Interlude_PetitemClick");
            if (mark == null)
            {
                Debug.LogError("[PetWnd] missing texture Data/UI/Pet/Interlude/Pet_Interlude_PetitemClick");
                return;
            }

            _equippedOverlay = new VisualElement { name = "pet-equipped", pickingMode = PickingMode.Ignore };
            _equippedOverlay.style.position = UnityEngine.UIElements.Position.Absolute;
            _equippedOverlay.style.left = 0;
            _equippedOverlay.style.top = 0;
            _equippedOverlay.style.width = 32;
            _equippedOverlay.style.height = 32;
            _equippedOverlay.style.backgroundImage = new StyleBackground(mark);
            _slotElement.Add(_equippedOverlay);
        }

        _equippedOverlay.style.display = DisplayStyle.Flex;
    }

    static ItemCategory ItemCategoryFor(AbstractItem data)
    {
        if (data is Weapon)
            return ItemCategory.Weapon;
        if (data is Armor)
            return ItemCategory.ShieldArmor;
        return ItemCategory.Item;
    }

    void OnPointerDown(PointerDownEvent evt)
    {
        if (IsEmpty)
            return;

        if (evt.button == 1)
        {
            evt.StopPropagation();
            _onUseItem?.Invoke(_objectId);
            return;
        }

        if (evt.button != 0)
            return;

        float now = Time.unscaledTime;
        bool doubleClick = _lastClickTime >= 0f && now - _lastClickTime < DoubleClickThreshold;
        _lastClickTime = doubleClick ? -1f : now;
        if (doubleClick)
        {
            evt.StopPropagation();
            _onUseItem?.Invoke(_objectId);
        }
    }
}