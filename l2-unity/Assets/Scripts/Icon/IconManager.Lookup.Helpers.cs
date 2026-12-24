using System;
using UnityEngine;
using System.Collections.Generic;

public partial class IconManager
{
    public Texture2D GetUncheckedCheckBoxTexture()
    {
        return Resources.Load<Texture2D>(_uncheckedCheckBoxTexture);
    }

    public Texture2D LoadCursorByName(string name)
    {
        // Same slash normalization as LoadTextureByName — Resources.Load on macOS
        // does not resolve Windows-style backslashes, so SetCursor got null (OS cursor).
        string icon = _cursorFolder.Replace('\\', '/') + "/" + name;
        Texture2D loaded = Resources.Load<Texture2D>(icon);
        return CursorTextureCache.Prepare(loaded);
    }

    public Texture2D GetIcon(int id)
    {
        if (_icons.TryGetValue(id, out Texture2D icon) && icon != null)
            return icon;
        if (_iconNegativeCache.Contains(id))
            throw MissingIconException(id);

        if (TryLoadIconOnDemand(id, out icon))
        {
            _icons[id] = icon;
            return icon;
        }

        _iconNegativeCache.Add(id);
        throw MissingIconException(id);
    }

    static InterludeDataMissingException MissingIconException(int id) =>
        new InterludeDataMissingException(
            "itemicon",
            id.ToString(),
            "IconManager cache",
            "no cached icon (empty reference, enumerated Interlude gap, or missing texture)");

    bool TryLoadIconOnDemand(int id, out Texture2D icon)
    {
        icon = null;
        ItemTable items = TablePacketServices.Items;
        if (items == null)
            return false;

        AbstractItem item = items.GetItem(id);
        if (item == null)
            return false;

        string iconName = item.Icon;
        if (string.IsNullOrEmpty(iconName))
            return false;
        if (ItemIconExceptionTable.IsEnumeratedReference(iconName))
            return false;

        try
        {
            icon = ItemIconResolver.Resolve(
                id,
                iconName,
                path => Resources.Load<Texture2D>(path));
            if (icon != null)
                ApplyUiSampling(icon);
            return icon != null;
        }
        catch (InterludeDataMissingException)
        {
            return false;
        }
    }

    public Texture2D GetOtherIcon(int id , int indexIcon)
    {
        if (!_otherIcons.TryGetValue(id, out Texture2D[] alIcon) || alIcon == null)
            throw new InterludeDataMissingException("itemicon", id.ToString(), "IconManager other-icons cache", "no alternate icon array");

        if(ArrayUtils.IsValidIndexArray(alIcon, indexIcon))
        {
            Texture2D icon = alIcon[indexIcon];
            if (icon == null)
                throw new InterludeDataMissingException("itemicon", id.ToString(), "IconManager other-icons cache", "alternate icon index " + indexIcon + " is null");
            return icon;
        }

        throw new InterludeDataMissingException("itemicon", id.ToString(), "IconManager other-icons cache", "alternate icon index " + indexIcon + " out of range");
    }

    public Texture2D GetOtherIconByType(int id , int type)
    {
        return type == 0 && _otherIconsCooltime.TryGetValue(id, out Texture2D icon) ? icon : null;
    }

}
