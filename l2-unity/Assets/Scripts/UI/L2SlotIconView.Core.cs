using UnityEngine;
using UnityEngine.UIElements;

public static partial class L2SlotIconView
{
    public static void SetItemIcon(VisualElement target, int itemId)
    {
        if (target == null || IconPacketServices.Icons == null)
            return;

        target.style.backgroundImage = new StyleBackground(IconPacketServices.Icons.GetIcon(itemId));
    }

    public static void SetItemIconAtIndex(VisualElement target, int itemId, int iconIndex)
    {
        if (target == null || IconPacketServices.Icons == null)
            return;

        Texture2D icon;
        try
        {
            icon = IconPacketServices.Icons.GetOtherIcon(itemId, iconIndex);
        }
        catch (InterludeDataMissingException)
        {
            Debug.LogError("[Inventory] paperdoll alternate icon missing for itemId " + itemId
                + " at index " + iconIndex + "; using main icon.");
            icon = IconPacketServices.Icons.GetIcon(itemId);
        }
        target.style.backgroundImage = new StyleBackground(icon);
    }

    public static void SetNamedIcon(VisualElement target, string iconName)
    {
        TrySetNamedIcon(target, iconName);
    }

    public static void SetSkillIcon(VisualElement target, string iconName) =>
        SetNamedIcon(target, iconName);

    public static bool TrySetNamedIcon(VisualElement target, string iconName)
    {
        if (target == null || IconPacketServices.Icons == null || string.IsNullOrEmpty(iconName))
            return false;

        // Prefer the miss-aware loader so callers can skip Classic/unknown skill ids
        // instead of painting the NO IMAGE placeholder as a "successful" icon.
        Texture2D icon = IconPacketServices.Icons.TryLoadTextureByName(iconName);
        if (icon == null)
            return false;

        target.style.backgroundImage = icon;
        return true;
    }

    public static Texture2D LoadResourcesTexture(string resourcesPath)
    {
        if (string.IsNullOrEmpty(resourcesPath))
            return null;

        return IconPacketServices.Icons != null
            ? IconPacketServices.Icons.LoadTextureOtherSources(resourcesPath)
            : Resources.Load<Texture2D>(resourcesPath);
    }
}
