using System;
using UnityEngine;

/// <summary>
/// Maps an item's icon reference to its Resources texture and reports every miss. The client item
/// tables name icons as <c>Package.Name</c> (<c>icon.item_normal52</c>,
/// <c>BranchIcon.Icon.x</c>), and UE2 object names are case-insensitive, while the PNG is one
/// canonical file from the original <c>Icon.utx</c>. Both sides of that comparison go through
/// <see cref="ItemIconIndex"/> so there is exactly one rule; a miss logs the item id, the original
/// reference and the reason (missing, or two files differing only by case) — never a silent
/// fallback, and never a second file with different casing.
/// </summary>
public static class ItemIconResolver
{
    public const string IconFolder = ItemIconIndex.Folder;

    /// <summary>The <c>Name</c> part of a <c>Package.Name</c> icon reference.</summary>
    public static string CleanName(string iconName) => ItemIconIndex.ObjectName(iconName);

    /// <summary>Path passed to <c>Resources.Load</c> (no extension), or null when unresolvable.</summary>
    public static string ResourcePath(string iconName) =>
        ItemIconIndex.TryGetResourcePath(iconName, out string path, out _) ? path : null;

    /// <summary>Asset path of the PNG the icon is expected at; the canonical file, not the reference.</summary>
    public static string ExpectedAssetPath(string iconName)
    {
        string path = ResourcePath(iconName);
        return path == null ? null : "Assets/Resources/" + path + ".png";
    }

    public static Texture2D Resolve(
        int itemId,
        string iconName,
        Func<string, Texture2D> load,
        Texture2D fallback,
        Action<string> logError)
    {
        Texture2D found = null;
        if (!string.IsNullOrEmpty(iconName)
            && ItemIconIndex.TryGetResourcePath(iconName, out string path, out string reason))
        {
            found = load(path);
        }
        if (found != null)
            return found;

        if (string.IsNullOrEmpty(iconName))
        {
            logError("IconManager: item " + itemId + " has no icon name");
            return fallback;
        }
        if (!ItemIconIndex.TryGetResourcePath(iconName, out _, out string why))
        {
            logError("IconManager: item " + itemId + " icon '" + iconName + "' has no texture: " + why);
            return fallback;
        }
        // The name is indexed, so the manifest points at a file the build did not import.
        logError("IconManager: item " + itemId + " icon '" + iconName + "' has no texture; expected "
            + ExpectedAssetPath(iconName) + " (indexed, but Resources.Load returned null)");
        return fallback;
    }
}
