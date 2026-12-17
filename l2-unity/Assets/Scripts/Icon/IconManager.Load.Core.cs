using System;
using UnityEngine;
using System.Collections.Generic;

public partial class IconManager
{
    public void Initialize()
    {
    }

    public void CacheIcons()
    {
        var weaponValues = TablePacketServices.Items.Weapons.Values;
        var armorValues = TablePacketServices.Items.Armors.Values;
        var etcalues = TablePacketServices.Items.EtcItems.Values;

        foreach (Weapon weapon in TablePacketServices.Items.Weapons.Values)
            CacheOneItemIcon(weapon.Id, weapon.Icon);

        foreach (Armor armor in TablePacketServices.Items.Armors.Values)
            CacheOneItemIcon(armor.Id, armor.Icon);

        foreach (EtcItem etcItem in TablePacketServices.Items.EtcItems.Values)
        {
            if (!_icons.ContainsKey(etcItem.Id))
                CacheOneItemIcon(etcItem.Id, etcItem.Icon);
        }
    }

    void CacheOneItemIcon(int itemId, string iconName)
    {
        if (string.IsNullOrEmpty(iconName))
            return;
        if (ItemIconExceptionTable.IsEnumeratedReference(iconName))
            return;
        Texture2D icon = ItemIconResolver.Resolve(
            itemId,
            iconName,
            path => Resources.Load<Texture2D>(path));
        _icons.Add(itemId, icon);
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
