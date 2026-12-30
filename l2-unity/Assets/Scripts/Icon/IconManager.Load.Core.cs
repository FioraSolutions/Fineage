using System;
using UnityEngine;
using System.Collections.Generic;

public partial class IconManager
{
    public void Initialize()
    {
        _iconNegativeCache.Clear();
    }

    public void CacheIcons()
    {
        CacheWeaponItemIcons();
        CacheArmorItemIcons();
        CacheEtcItemIcons();
    }

    public void CacheWeaponItemIcons()
    {
        foreach (Weapon weapon in TablePacketServices.Items.Weapons.Values)
            CacheOneItemIcon(weapon.Id, weapon.Icon);
    }

    public void CacheArmorItemIcons()
    {
        foreach (Armor armor in TablePacketServices.Items.Armors.Values)
            CacheOneItemIcon(armor.Id, armor.Icon);
    }

    public void CacheEtcItemIcons()
    {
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

    public void LoadOtherArmorIconArrays() => LoadAllOther();

    public void LoadCoolTimeIcons() => LoadAllCoolTime();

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
                        if (string.IsNullOrEmpty(otherIcon[n]))
                            continue;
                        arrayIcon[n] = LoadTextureByName(otherIcon[n]);
                    }

                    _otherIcons.Add(armor.Id, arrayIcon);
                }
            }

        }
    }
}
