using System;
using UnityEngine;

/// <summary>
/// Maps an item's icon reference to its Resources texture and reports every miss. The client item
/// tables name icons as <c>Package.Name</c> (<c>icon.item_normal52</c>,
/// <c>BranchIcon.Icon.x</c>), and UE2 object names are case-insensitive, while the PNG is one
/// canonical file from the original <c>Icon.utx</c>. Both sides of that comparison go through
/// <see cref="ItemIconIndex"/> so there is exactly one rule; a miss throws
/// <see cref="InterludeDataMissingException"/> with the item id and expected asset path.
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

    public static Texture2D Resolve(int itemId, string iconName, Func<string, Texture2D> load)
    {
        if (string.IsNullOrEmpty(iconName))
            throw new InterludeDataMissingException(
                "itemicon",
                itemId.ToString(),
                "item tables",
                "no icon reference");

        if (ItemIconExceptionTable.IsEnumeratedReference(iconName))
            throw new InterludeDataMissingException(
                "itemicon",
                itemId.ToString(),
                ItemIconExceptionTable.RelativePathFromAssets,
                "icon '" + iconName + "' is enumerated as absent from the Interlude Icon.utx; expected "
                + (ExpectedAssetPath(iconName) ?? "<unindexed>"));

        if (!ItemIconIndex.TryGetResourcePath(iconName, out string path, out string why))
            throw new InterludeDataMissingException(
                "itemicon",
                itemId.ToString(),
                "Resources/" + ItemIconIndex.ManifestPath,
                "icon '" + iconName + "': " + why);

        Texture2D found = load(path);
        if (found != null)
            return found;

        throw new InterludeDataMissingException(
            "itemicon",
            itemId.ToString(),
            "Resources/" + path + ".png",
            "icon '" + iconName + "' indexed but Resources.Load returned null; expected "
            + ExpectedAssetPath(iconName));
    }
}