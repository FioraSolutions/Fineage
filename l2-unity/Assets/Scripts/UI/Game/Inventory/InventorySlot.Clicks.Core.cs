
using UnityEngine;
using UnityEngine.UIElements;

public partial class InventorySlot
{
    public override void ClearManipulators()
    {
        base.ClearManipulators();

        if (_slotClickSoundManipulator != null)
        {
            _slotElement.RemoveManipulator(_slotClickSoundManipulator);
            _slotClickSoundManipulator = null;
        }
    }

    protected override void HandleLeftClick()
    {
        if (_currentTab != null)
        {
            _currentTab.SelectSlot(_position);
        }

        if (_empty)
            return;

        if (CanUseItemOnClick() && Time.time - _useClickAt < 0.3f)
            UseItem();
        _useClickAt = Time.time;
    }
}
