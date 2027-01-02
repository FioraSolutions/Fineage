using UnityEngine;
using UnityEngine.UIElements;

public partial class DialogBoxWindow : L2PopupWindow
{
    /// <summary>
    /// Keyboard answers while the modal is open, matching <c>DialogBox.uc</c>:
    /// <list type="bullet">
    /// <item><c>OnKeyUp(IK_Enter)</c> calls <c>DoDefaultAction()</c>. <c>Initialize</c> sets the default action to
    /// <c>EDefaultNone</c> (0), and <c>DoDefaultAction</c> runs <c>HandleCancel</c> for both 0 and
    /// <c>EDefaultCancel</c>; only <c>DialogSetDefaultOK</c> (private shop) makes Enter confirm. None of the
    /// current callers (trade request, party invitation, trade count) sets it, so Enter = Cancel.</item>
    /// <item>Escape is not handled by <c>DialogBox.uc</c> itself; here the open modal is pushed onto
    /// <c>L2GameUI._openedWindows</c>, so the Escape chain reaches <see cref="HideWindow"/>, which answers
    /// Cancel. Escape is deliberately not consumed here as well, otherwise one press would also run the
    /// next Escape step (close a window / drop the target).</item>
    /// </list>
    /// Style 6 keeps its count in the number pad buffer (no text field takes keyboard input), so Enter there
    /// also cancels, exactly as the original default action does, and never submits a half-typed count.
    /// Keys are caught on the HUD root in the trickle-down phase, so they work without focusing the panel.
    /// </summary>
    private void RegisterKeyboard()
    {
        if (_root == null)
            return;

        _root.UnregisterCallback<KeyDownEvent>(OnDialogKeyDown, TrickleDown.TrickleDown);
        _root.RegisterCallback<KeyDownEvent>(OnDialogKeyDown, TrickleDown.TrickleDown);
    }

    private void OnDialogKeyDown(KeyDownEvent evt)
    {
        if (!InUse)
            return;

        if (HandleDialogKey(evt.keyCode))
        {
            evt.StopPropagation();
        }
    }

    /// <summary>
    /// Applies a key press to the open dialog. Returns <c>true</c> when the key was consumed.
    /// Enter (main or keypad) answers Cancel through the same path as the Cancel button. Escape arrives
    /// through the opened-window stack (<see cref="HideWindow"/>) and is not consumed here.
    /// </summary>
    public bool HandleDialogKey(KeyCode key)
    {
        if (!InUse)
            return false;

        switch (key)
        {
            case KeyCode.Return:
            case KeyCode.KeypadEnter:
                if (_gate.Style == (int)DialogBoxStyle.Text && _defaultOkOnEnter)
                    HandleOk();
                else
                    HandleCancel();
                return true;
            default:
                return false;
        }
    }
}
