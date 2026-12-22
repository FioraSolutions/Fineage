using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

public partial class EnchantWindow : L2PopupWindow
{
    public void AddEnchantItem(int objectId)
    {
        if (!_session.CanSelect)
            return;
        if (_zoneWire && (objectId <= 0 || objectId == _session.ScrollObjectId))
            return;

        PlayerInventory inventory = InventoryPacketServices.Inventory;
        if (inventory == null)
        {
            Debug.LogError("[ItemEnchantWnd] Enchant has no inventory model.");
            return;
        }

        ItemInstance itemInstance = inventory.GetItem(objectId);
        if (itemInstance == null)
        {
            Dictionary<int, ItemInstance> worn = inventory.GetPlayerEquipInventory();
            if (worn != null)
                worn.TryGetValue(objectId, out itemInstance);
        }

        if (itemInstance == null)
        {
            Debug.LogError("[ItemEnchantWnd] Enchant target objectId " + objectId + " is not in the inventory.");
            return;
        }

        for (int i = 0; i < _slots.Count; i++)
        {
            if (!_slots[i].IsEmpty && _slots[i].Item.ObjectId == objectId)
            {
                SelectSlot(_slots[i]);
                return;
            }
        }

        for (int i = 0; i < _slots.Count; i++)
        {
            if (_slots[i].IsEmpty)
            {
                _listedItems.Add(itemInstance);
                _slots[i].AssignItem(itemInstance);
                SelectSlot(_slots[i]);
                return;
            }
        }

        // Grid full: replace the first cell so drag-and-drop still selects the item.
        _slots[0].AssignItem(itemInstance);
        SelectSlot(_slots[0]);
    }

    private void OnOkClicked()
    {
        if (_session.IsAnimatingOrRolling)
            return;

        int targetObjectId;
        if (!_session.TryBeginRoll(out targetObjectId))
        {
            SetStatusText(GetChooseTargetPrompt());
            return;
        }

        UpdateControlsInteractivity(false);
        EnchantInventoryRevealPolicy.BeginRoll();
        if (_zoneWire)
        {
            ZoneCommands.Send(new ZoneEnchantConfirmCommand(targetObjectId));
            return;
        }

        RequestEnchantItem(targetObjectId);
    }

    private void OnCancelClicked()
    {
        if (_session.IsAnimatingOrRolling)
        {
            StopEnchantAnim();
            ItemEnchantPacketServices.ReleaseInventoryReveal();
        }

        if (_zoneWire)
        {
            HideWindow();
            return;
        }

        RequestEnchantItem(-1);
        HideWindow();
    }

    private void ApplyButtonLabels()
    {
        InterludeButtonLabel.Apply(_okButton, InterludeButtonLabel.SysStringOk, LayoutName);
        InterludeButtonLabel.Apply(_cancelButton, InterludeButtonLabel.SysStringCancel, LayoutName);
    }

    private void SetStatusText(string text)
    {
        if (_textLabel != null)
            _textLabel.text = text ?? "";
    }

    private string GetChooseTargetPrompt()
    {
        string sys = TablePacketServices.SysStrings != null
            ? TablePacketServices.SysStrings.GetInterlude(ItemEnchantSessionState.SysStringChooseTarget)
            : null;
        return !string.IsNullOrEmpty(sys) ? sys : "Choose Enchant Target";
    }

    private void UpdateControlsInteractivity(bool interactive)
    {
        if (_okButton != null)
            _okButton.SetEnabled(interactive);
        InterludeItemGrid.SetFaded(_itemWnd, !interactive);
    }
}
