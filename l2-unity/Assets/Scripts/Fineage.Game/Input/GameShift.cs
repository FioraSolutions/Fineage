using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Interlude corpse targeting: Left or Right Shift held (#3285).
/// Plain click must pass through dead mobs, NPCs, and players to living targets, loot, or ground.
/// </summary>
public static class GameShift
{
    public static bool IsHeld
    {
        get
        {
            bool focused = GameCtrl.ApplicationFocusedForTests ?? Application.isFocused;
            if (!focused)
                return false;
            Keyboard kb = Keyboard.current;
            if (kb == null)
                return false;
            return kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
        }
    }
}