using System;
using UnityEngine;

/// <summary>
/// Maps an item's icon name to its Resources texture and reports every miss. The client item tables name icons
/// as <c>icon.&lt;file&gt;</c>; the PNG lives at <c>Assets/Resources/Data/SysTextures/Icon/&lt;file&gt;.png</c>.
/// A missing texture falls back to the placeholder, but never silently: the error names the item id, the icon
/// name and the expected asset path.
/// </summary>
public static class ItemIconResolver
{
    public const string IconFolder = "Data/SysTextures/Icon";

    public static string CleanName(string iconName) => iconName?.Replace("icon.", "") ?? "";

    /// <summary>Path passed to <c>Resources.Load</c> (no extension).</summary>
    public static string ResourcePath(string iconName) => IconFolder + "/" + CleanName(iconName);

    /// <summary>Asset path of the PNG the icon is expected at.</summary>
    public static string ExpectedAssetPath(string iconName) => "Assets/Resources/" + ResourcePath(iconName) + ".png";

    public static Texture2D Resolve(
        int itemId,
        string iconName,
        Func<string, Texture2D> load,
        Texture2D fallback,
        Action<string> logError)
    {
        Texture2D found = string.IsNullOrEmpty(iconName) ? null : load(iconName);
        if (found != null)
            return found;

        string expected = string.IsNullOrEmpty(iconName) ? "(item has no icon name)" : ExpectedAssetPath(iconName);
        logError("IconManager: item " + itemId + " icon '" + iconName + "' has no texture, expected " + expected);
        return fallback;
    }
}
