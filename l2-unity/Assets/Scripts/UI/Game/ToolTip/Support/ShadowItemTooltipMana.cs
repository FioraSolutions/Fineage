using UnityEngine.UIElements;

public static class ShadowItemTooltipMana
{
    public static void Bind(VisualElement container, ItemInstance item)
    {
        if (container == null)
            return;

        VisualElement group = container.Q<VisualElement>("shadowManaText");
        if (group == null)
            return;

        if (item == null || !ShadowItemWireMana.TryGetShadowManaMinutes(item.RemainingTime, out int minutes))
        {
            group.style.display = DisplayStyle.None;
            return;
        }

        group.style.display = DisplayStyle.Flex;
        Label value = container.Q<Label>("shadowManaLabel");
        if (value != null)
            value.text = minutes.ToString();
    }
}