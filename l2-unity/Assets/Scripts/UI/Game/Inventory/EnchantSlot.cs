using System;
using UnityEngine;
using UnityEngine.UIElements;

public class EnchantSlot : InventorySlot
{
    private static readonly Color SelectedBorderColor = new Color32(229, 193, 88, 255);
    private const float DoubleClickWindowSeconds = 0.35f;

    private readonly Action<EnchantSlot> _onSelected;
    private readonly Action<EnchantSlot> _onDoubleClicked;
    private float _lastClickTime = -10f;

    public EnchantSlot(int position, VisualElement slotElement, L2Tab tab, SlotType slotType, bool rightMouseup)
        : this(position, slotElement, tab, slotType, rightMouseup, null, null)
    {
    }

    public EnchantSlot(
        int position,
        VisualElement slotElement,
        L2Tab tab,
        SlotType slotType,
        bool rightMouseup,
        Action<EnchantSlot> onSelected,
        Action<EnchantSlot> onDoubleClicked)
        : base(position, slotElement, tab, slotType, rightMouseup)
    {
        _onSelected = onSelected;
        _onDoubleClicked = onDoubleClicked;
    }

    protected override void HandleLeftClick()
    {
        if (IsEmpty)
            return;

        SetSelectedVisual(true);
        _onSelected?.Invoke(this);

        float now = Time.unscaledTime;
        if (now - _lastClickTime <= DoubleClickWindowSeconds)
        {
            _lastClickTime = -10f;
            _onDoubleClicked?.Invoke(this);
        }
        else
        {
            _lastClickTime = now;
        }
    }

    protected override void HandleRightClick()
    {
        if (IsEmpty)
            return;

        SetSelectedVisual(true);
        _onSelected?.Invoke(this);
    }

    public void SetSelectedVisual(bool selected)
    {
        if (selected)
            SetSelected();
        else
            UnSelect();

        if (_slotElement == null)
            return;

        float width = selected ? 1f : 0f;
        Color color = selected ? SelectedBorderColor : Color.clear;
        _slotElement.style.borderTopWidth = width;
        _slotElement.style.borderBottomWidth = width;
        _slotElement.style.borderLeftWidth = width;
        _slotElement.style.borderRightWidth = width;
        _slotElement.style.borderTopColor = color;
        _slotElement.style.borderBottomColor = color;
        _slotElement.style.borderLeftColor = color;
        _slotElement.style.borderRightColor = color;
    }

    public void UnSelectSlot()
    {
        SetSelectedVisual(false);
    }
}
