using System;
using UnityEngine;
using System.Collections.Generic;

public partial class IconManager
{
    public void Initialize()
    {
        _noImageIcon = GetNoImageIcon();
    }

    public void CacheIcons()
    {
        var weaponValues = TablePacketServices.Items.Weapons.Values;
        var armorValues = TablePacketServices.Items.Armors.Values;
        var etcalues = TablePacketServices.Items.EtcItems.Values;

        foreach (Weapon weapon in TablePacketServices.Items.Weapons.Values)
        {
            Texture2D icon = LoadItemIcon(weapon.Id, weapon.Icon);
            _icons.Add(weapon.Id, icon);
        }

        foreach (Armor armor in TablePacketServices.Items.Armors.Values)
        {
            if(armor.Id == 1146)
            {
                // Debug.Log("");
            }
            Texture2D icon = LoadItemIcon(armor.Id, armor.Icon);
            _icons.Add(armor.Id, icon);
        }

        foreach (EtcItem etcItem in TablePacketServices.Items.EtcItems.Values)
        {
            Texture2D icon = LoadItemIcon(etcItem.Id, etcItem.Icon);
            if (!_icons.ContainsKey(etcItem.Id))
            {
                _icons.Add(etcItem.Id, icon);
            }
            
        }
    }

    // An item without a texture still shows the NOIMAGE placeholder, but never silently:
    // the log names the item id and the exact Resources path the PNG is expected at.
    private Texture2D LoadItemIcon(int itemId, string iconName)
    {
        Texture2D found = TryLoadTextureByName(iconName);
        if (found != null)
            return found;

        string expected = string.IsNullOrEmpty(iconName)
            ? "(item has no icon name)"
            : "Assets/Resources/" + _iconFolder.Replace('\\', '/') + "/" + CleanIconName(iconName) + ".png";
        FineageLog.Error(FineageLogCategory.World,
            "IconManager: item " + itemId + " icon '" + iconName + "' has no texture, expected " + expected);
        return _noImageIcon;
    }

    public void CacheOtherIcons()
    {

        LoadAllOther();
        LoadAllCoolTime();
    }

    private void LoadAllOther()
    {
        foreach (Armor armor in TablePacketServices.Items.Armors.Values)
        {
            string[] otherIcon = armor.Itemgrp.OtherIcon;

            if (otherIcon != null)
            {
                Texture2D[] arrayIcon = new Texture2D[otherIcon.Length];

                if (otherIcon.Length > 1)
                {
                    for (int n = 0; n < otherIcon.Length; n++)
                    {
                        arrayIcon[n] = LoadTextureByName(otherIcon[n]);
                    }

                    _otherIcons.Add(armor.Id, arrayIcon);
                }
            }

        }
    }
}
