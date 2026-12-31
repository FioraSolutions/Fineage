
using UnityEngine;
using UnityEngine.UIElements;

public partial class InventorySlot
{
    /// <summary>
    /// Interlude bag/equipment double-click and right-click use items; merchant, trade grids, skill bar, etc. do not.
    /// </summary>
    protected bool CanUseItemOnClick()
    {
        return _slotType == SlotType.Inventory
            || _slotType == SlotType.InventoryBis
            || _slotType == SlotType.Gear;
    }

    protected void ResetItemClickTiming()
    {
        _useClickAt = float.NegativeInfinity;
        ResetDoubleClickTiming();
    }

    protected override void HandleRightClick()
    {
        if (!CanUseItemOnClick())
            return;

        UseItem();
    }

    protected override void HandleMiddleClick()
    {
        if (!_empty)
        {
            InventoryPacketServices.Inventory.DestroyItem(_objectId, 1);
        }
    }

    public virtual void UseItem()
    {
        if (_empty || _objectId <= 0)
            return;
        PlayerInventory inventory = InventoryPacketServices.Inventory;
        if (inventory == null)
        {
            Debug.LogError("[Inventory] use objectId " + _objectId + " has no inventory");
            return;
        }
        inventory.UseItem(_objectId);
    }
}
