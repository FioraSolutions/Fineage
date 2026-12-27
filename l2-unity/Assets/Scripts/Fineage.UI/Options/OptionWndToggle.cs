using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Single-instance open/close for the native OptionWnd.</summary>
public static class OptionWndToggle
{
    static OptionWndController _open;
    static int _escapeClosedFrame = -1;

    public static bool EscapeClosedThisFrame => _escapeClosedFrame == UnityEngine.Time.frameCount;

    public static void MarkEscapeClosed()
    {
        _escapeClosedFrame = UnityEngine.Time.frameCount;
    }

    public static OptionWndController OpenWindow => _open != null && _open.parent != null ? _open : null;

    public static bool Toggle(VisualElement host, ref OptionWndController window, OptionsPanelOpenState state)
    {
        if (host == null)
            return false;

        bool show = state.Toggle();
        if (!show)
        {
            if (window != null && window.parent != null)
                window.Cancel();
            window = null;
            _open = null;
            return false;
        }

        if (window != null && window.parent != null)
            window.RemoveFromHierarchy();

        window = new OptionWndController(new LiveOptionWndStore());
        OptionWndController created = window;
        System.Action clear = () =>
        {
            state.MarkClosed();
            if (_open == created)
                _open = null;
        };
        created.Closed += clear;
        created.RegisterCallback<DetachFromPanelEvent>(_ => clear());
        host.Add(created);
        _open = created;
        created.Focus();
        return true;
    }

    public static bool TryCancelOpen()
    {
        OptionWndController open = OpenWindow;
        if (open == null)
            return false;
        OptionWndToggle.MarkEscapeClosed();
        open.Cancel();
        return true;
    }
}
