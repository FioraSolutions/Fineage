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

    internal enum IconOnDemandResult
    {
        Loaded,
        NotReady,
        Missing,
    }

    public Texture2D GetIcon(int id)
    {
        if (_icons.TryGetValue(id, out Texture2D icon) && icon != null)
            return icon;
        if (_iconNegativeCache.Contains(id))
            throw MissingIconException(id);

        switch (ResolveIconOnDemand(id, out icon))
        {
            case IconOnDemandResult.Loaded:
                _icons[id] = icon;
                return icon;
            case IconOnDemandResult.NotReady:
                throw MissingIconException(id);
            case IconOnDemandResult.Missing:
            default:
                _iconNegativeCache.Add(id);
                throw MissingIconException(id);
        }
    }

    static InterludeDataMissingException MissingIconException(int id) =>
        new InterludeDataMissingException(
            "itemicon",
            id.ToString(),
            "IconManager cache",
            "no cached icon (empty reference, enumerated Interlude gap, or missing texture)");

    IconOnDemandResult ResolveIconOnDemand(int id, out Texture2D icon)
    {
        icon = null;
        ItemTable items = TablePacketServices.Items;
        if (items == null)
            return IconOnDemandResult.NotReady;

        AbstractItem item = items.GetItem(id);
        if (item == null)
            return IconOnDemandResult.Missing;

        string iconName = item.Icon;
        if (string.IsNullOrEmpty(iconName))
            return IconOnDemandResult.Missing;
        if (ItemIconExceptionTable.IsEnumeratedReference(iconName))
            return IconOnDemandResult.Missing;

        try
        {
            icon = ItemIconResolver.Resolve(
                id,
                iconName,
                path => Resources.Load<Texture2D>(path));
            if (icon != null)
                ApplyUiSampling(icon);
            return icon != null ? IconOnDemandResult.Loaded : IconOnDemandResult.Missing;
        }
        catch (InterludeDataMissingException)
        {
            return IconOnDemandResult.Missing;
        }
    }

    internal bool IsIconNegativelyCachedForTests(int id) => _iconNegativeCache.Contains(id);

    internal IconOnDemandResult ResolveIconOnDemandForTests(int id, out Texture2D icon) =>
        ResolveIconOnDemand(id, out icon);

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
        if (type != 0)
            return null;
        if (_otherIconsCooltime.TryGetValue(id, out Texture2D icon) && icon != null)
            return icon;
        icon = TryLoadCooltimeIcon(id);
        if (icon == null)
            return null;
        _otherIconsCooltime[id] = icon;
        return icon;
    }

    Texture2D TryLoadCooltimeIcon(int frameId)
    {
        if (frameId <= 0 || frameId > 356)
            return null;
        const string cooldownPath = "Data/UI/ShortCut/skill_time";
        string iconName = "cooltime" + frameId;
        return TryLoadTextureByName(iconName, cooldownPath);
    }

}
