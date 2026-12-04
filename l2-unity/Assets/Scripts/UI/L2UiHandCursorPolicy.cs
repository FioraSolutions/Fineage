using UnityEngine.UIElements;

/// <summary>
/// Which picked UI element turns the pointer into L2's hand.
///
/// UWindow hands the cursor over per control: <c>UWindowRootWindow.uc</c> gives every window a
/// <c>HandCursor</c> (<c>UWindow.Icons.MouseHand</c>, hotspot 11/1), and the controls that mean "this does
/// something" assign it — buttons, the map viewport you pan, HTML <c>byref</c> links
/// (<c>UWindowHTMLTextArea.uc:232</c>, <c>UWindowURLTextArea.uc:51</c>), splitters and drag handles.
/// Frames, static labels and empty containers keep the arrow, so the hand always means a pending action.
///
/// This is the single answer both the cursor manager and the click intent can ask, instead of each
/// screen re-deciding.
/// </summary>
public static class L2UiHandCursorPolicy
{
    /// <summary>
    /// Element names the Interlude layout gives things you can act on: the world-map pan viewport
    /// (<c>MapWindow</c> creates it as <c>viewport</c>, 328x328 — the <c>MinimapCtrl</c> area of
    /// <c>MinimapWnd_Expand</c>) and HTML link areas.
    /// </summary>
    static readonly string[] HandPickedNames = { "viewport", "MinimapCtrl", "MapCtrl" };

    public static bool ResolvesToHand(VisualElement picked)
    {
        if (picked == null)
            return false;

        for (VisualElement ve = picked; ve != null; ve = ve.parent)
        {
            // Buttons are the bulk of "click me": every L2 window control is a Button or a sprite button.
            if (ve is Button || ve is BaseField<string> || ve is TextField)
                return true;

            string name = ve.name;
            if (!string.IsNullOrEmpty(name))
            {
                for (int i = 0; i < HandPickedNames.Length; i++)
                {
                    if (name == HandPickedNames[i])
                        return true;
                }

                // HTML links and the map/window drag zones keep their own names from the original layout.
                if (name.IndexOf("link", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || name.IndexOf("hyper", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }

            if (ve.ClassListContains("l2-hand"))
                return true;
        }

        return false;
    }
}
