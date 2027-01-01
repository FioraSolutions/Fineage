using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Enables either macOS digit-row or Win/Linux F-key bindings for Shortcut1-* actions (#3286).</summary>
public static class SkillbarHotkeyBindingMask
{
    public static void ApplyToShortcutRowOne(InputActionAsset asset, RuntimePlatform platform)
    {
        if (asset == null)
            return;

        string group = SkillbarHotkeyPlatformDefaults.ResolveBindingGroup(platform);
        InputBinding mask = InputBinding.MaskByGroup(group);

        for (int slot = 1; slot <= SkillbarHotkeyPlatformDefaults.SlotCount; slot++)
        {
            InputAction action = asset.FindAction("Shortcut1-" + slot, false);
            if (action != null)
                action.bindingMask = mask;
        }
    }
}