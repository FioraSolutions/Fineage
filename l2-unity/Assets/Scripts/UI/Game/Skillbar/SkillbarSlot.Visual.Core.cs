using UnityEngine.UIElements;

public partial class SkillbarSlot
{
    private void UpdateInputInfo()
    {
        _slotElement.RemoveFromClassList("empty");
    }

    public override void ClearManipulators()
    {
        base.ClearManipulators();

        if (_buttonClickSoundManipulator != null)
        {
            _slotElement.RemoveManipulator(_buttonClickSoundManipulator);
            _buttonClickSoundManipulator = null;
        }
    }

    protected override void HandleLeftClick()
    {
        if (_shortcut == null)
            return;

        // Interlude / Mobius: left click (and the hotkey) uses the item once. Shot auto-use is
        // a right-click toggle that waits for the zone's AutoSoulShot before the shine appears.
        SkillbarPacketServices.Shortcuts.UseShortcut(_shortcut);
    }

    protected override void HandleRightClick()
    {
        // Official Interlude: right-clicking a soulshot / spiritshot / beast shot shortcut
        // sends RequestAutoSoulShot. Other shortcut types stay a no-op.
        TryToggleAutoShot();
    }
}
