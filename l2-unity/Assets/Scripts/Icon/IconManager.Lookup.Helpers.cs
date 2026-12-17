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

        throw new InterludeDataMissingException(
            "itemicon",
            id.ToString(),
            "IconManager cache",
            "no cached icon (empty reference, enumerated Interlude gap, or not loaded at boot)");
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
