using UnityEngine.UIElements;

/// <summary>Single-instance open/close for the native OptionWnd.</summary>
public static class OptionWndToggle
{
    static OptionWndController _open;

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
        created.Closed += () =>
        {
            state.MarkClosed();
            if (_open == created)
                _open = null;
        };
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
        open.Cancel();
        return true;
    }
}
