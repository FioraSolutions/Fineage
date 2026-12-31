using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Hotkeys when <see cref="MoveTrace2972"/> is enabled: F9 marks flicker; Ctrl+Shift+F9 flushes the buffer to disk.
/// </summary>
public sealed class MoveTrace2972Driver : MonoBehaviour
{
    void Awake()
    {
        DontDestroyOnLoad(gameObject);
        hideFlags = HideFlags.HideAndDontSave;
    }

    void Update()
    {
        if (!MoveTrace2972.Enabled)
            return;

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        bool ctrl = keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed;
        bool shift = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;

        if (keyboard.f9Key.wasPressedThisFrame && ctrl && shift)
        {
            MoveTrace2972.Flush();
            return;
        }

        if (keyboard.f9Key.wasPressedThisFrame)
            MoveTrace2972Snapshot.Record("FLICKER_MARK");
    }

    void OnDestroy()
    {
        if (MoveTrace2972.Enabled)
            MoveTrace2972.Flush();
    }
}