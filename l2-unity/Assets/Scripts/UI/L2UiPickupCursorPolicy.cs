using UnityEngine.UIElements;

/// <summary>
/// UI areas that use the in-world pickup gauntlet (<c>nwindow.dll</c> GROUP_CURSOR 107 /
/// <see cref="GameCursor.PickupId"/>), not UWindow's blue <c>MouseHand</c>.
/// Interlude uses the metallic glove on the world-map viewport and minimap control (#2122).
/// </summary>
public static class L2UiPickupCursorPolicy
{
    static readonly string[] PickupPickedNames = { "viewport", "MinimapCtrl", "MapCtrl" };

    public static bool ResolvesToPickup(VisualElement picked)
    {
        if (picked == null)
            return false;

        for (VisualElement ve = picked; ve != null; ve = ve.parent)
        {
            string name = ve.name;
            if (!string.IsNullOrEmpty(name))
            {
                for (int i = 0; i < PickupPickedNames.Length; i++)
                {
                    if (name == PickupPickedNames[i])
                        return true;
                }
            }

            if (ve.ClassListContains("l2-pickup-cursor"))
                return true;
        }

        return false;
    }
}