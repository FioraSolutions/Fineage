using UnityEngine.UIElements;

public static class OptionsPanelToggle
{
    public static bool Toggle(VisualElement host, ref OptionsPanel panel, OptionsPanelOpenState state)
    {
        if (host == null)
            return false;

        bool show = state.Toggle();
        if (!show)
        {
            if (panel != null && panel.parent != null)
                panel.RemoveFromHierarchy();
            panel = null;
            return false;
        }

        if (panel != null && panel.parent != null)
            panel.RemoveFromHierarchy();

        panel = new OptionsPanel();
        panel.RegisterCallback<DetachFromPanelEvent>(_ => state.MarkClosed());
        host.Add(panel);
        return true;
    }
}