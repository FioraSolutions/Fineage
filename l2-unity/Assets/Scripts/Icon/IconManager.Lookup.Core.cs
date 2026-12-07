using System;
using UnityEngine;
using System.Collections.Generic;

public partial class IconManager
{
    public Texture2D TryLoadTextureByName(string name, string iconFolder = null)
    {
        if (string.IsNullOrEmpty(name))
            return null;

        // The icon folder resolves through ItemIconIndex (case-insensitive name -> canonical
        // path). Any other folder is a plain Resources path and keeps the old slashes-only rule.
        string icon;
        if (iconFolder != null)
        {
            icon = iconFolder.Replace('\\', '/') + "/" + CleanIconName(name);
        }
        else if (!ItemIconIndex.TryGetResourcePath(name, out icon, out string reason))
        {
            // Missing icons are reported once by LoadItemIcon, with the item id.
            return null;
        }

        Texture2D texture = Resources.Load<Texture2D>(icon);
        ApplyUiSampling(texture);
        return texture;
    }

    public bool IsNoImage(Texture2D texture) =>
        texture != null && _noImageIcon != null && ReferenceEquals(texture, _noImageIcon);

    public Texture2D LoadTextureOtherSources(string href)
    {
        var result = Resources.Load<Texture2D>(href);

        //Debug.Log($"Loading icon {name}.");
        if (result != null)
        {
            ApplyUiSampling(result);
            return result;
        }

        FineageLog.Error(FineageLogCategory.World, "IconManager: missing texture href='" + href + "'");

        return _noImageIcon;
    }

    public Texture2D GetInvetoryDefaultBackground()
    {
        return LoadTextureByName(_defaultNameIconBackground);
    }

    public Texture2D GetCheckedCheckBoxTexture()
    {
        return Resources.Load<Texture2D>(_checkedCheckBoxTexture);

    }
}
