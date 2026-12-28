using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Interlude force-use / force-attack: Left or Right Control held.
/// </summary>
public static class GameCtrl
{
    /// <summary>EditMode: when false, <see cref="IsHeld"/> is forced off (window focus loss).</summary>
    internal static bool? ApplicationFocusedForTests;

    public static bool IsHeld
    {
        get
        {
            if (ApplicationFocusedForTests == false)
                return false;
            if (!Application.isFocused)
                return false;
            Keyboard kb = Keyboard.current;
            if (kb == null)
                return false;
            return kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
        }
    }

    public static int AsInt => IsHeld ? 1 : 0;
}
