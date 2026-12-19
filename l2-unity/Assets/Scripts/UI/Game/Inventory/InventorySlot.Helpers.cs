using UnityEngine;
using UnityEngine.UIElements;

public partial class InventorySlot : L2DraggableSlot
{
    public void AssignItemAtIndexImage(ItemInstance item , int indexImage)
    {
        _slotElement.RemoveFromClassList("empty");

        AddDataItem(item);
        _itemInstance = item;
        _count = item.Count;
        _objectId = item.ObjectId;
        _id = item.ItemId;
        _remainingTime = item.RemainingTime;
        _enchantLevel = item.EnchantLevel;
        _empty = false;

        if (_slotElement != null)
        {
            AddImageAtIndex(this , indexImage);
            AddTooltip(item);
            _slotDragManipulator.enabled = true;
        }
        else
        {
            // Debug.Log("Не критическая ошибка не смогли найти InventorySlot>SlotElement");
        }
    }

    void RefreshEnchantMark()
    {
        if (_slotElement == null)
            return;
        Label mark = _slotElement.Q<Label>("EnchantMark");
        if (mark != null)
            mark.RemoveFromHierarchy();
    }
}
